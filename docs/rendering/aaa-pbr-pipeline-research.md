# Building a AAA HDR PBR Rendering Pipeline — Research & Reference

> Status: **Research document.** This is a from-first-principles study of how modern,
> AAA-quality, HDR + physically-based rendering (PBR) pipelines are built. It deliberately
> ignores SharpCraft's current shaders/pipeline — the goal is to establish the *correct*
> target architecture before we scrap and rebuild.
>
> **API dimension:** the theory here is API-agnostic. How SharpCraft implements it on Direct3D 12
> and Vulkan is specified in [Rendering Architecture](rendering-architecture.md).
>
> **Units:** this document explains the architecture. [Physical Units
> Specification](physical-units-spec.md) is normative for what the numbers mean, and owns the
> light units of §4.1, the exposure chain of §5.2, and the conformance tests that verify both.

---

## 0. The one rule that makes it "physically based"

Everything below is downstream of two principles:

1. **Energy conservation** — a surface can never reflect more light than it receives.
   Diffuse + specular response together must integrate to ≤ 1.
2. **Linear light, everywhere** — all lighting math happens in *linear* color space with
   *physically meaningful* (HDR, unbounded) radiance values. sRGB/display encoding is a
   final output step, never an intermediate.

If a pipeline violates either, it is not PBR no matter how many texture maps it has. The
rest of this document is the machinery that upholds these two rules.

---

## 1. The end-to-end pipeline at a glance

A modern AAA frame is a chain of passes feeding HDR linear radiance into a final tonemap +
display-encode. A representative ordering:

```
1.  Depth pre-pass (Z-prepass)         → early-Z, avoids overdraw in main pass
2.  Shadow passes                       → cascaded shadow maps, per-light depth
3.  G-buffer pass (if deferred)         → albedo, normal, roughness, metallic, motion, depth
4.  Screen-space AO (GTAO/SSAO)         → from depth+normal
5.  Lighting / shading                  → analytic lights + IBL, evaluates the BRDF (HDR out)
6.  Screen-space reflections (SSR)      → from G-buffer + previous frame HDR color
7.  Transparent / forward pass          → blended geometry, evaluated forward
8.  Volumetrics                         → fog, light shafts (often froxel-based)
9.  Post: TAA → motion blur → DoF → bloom
10. Auto-exposure (luminance histogram) → adapts key of the scene
11. Tonemap (ACES / AgX / etc.)         → HDR linear → display range
12. Output transform / OETF             → encode to sRGB or HDR10/scRGB for the display
13. UI / FXAA / sharpen                 → composited in display space
```

Sections 2–9 cover each block.

**One gap worth flagging up front: depth-buffer layout.** A 24-bit (or even fp32) depth buffer
with a conventional `[0,1]` mapping wastes almost all its precision just past the near plane,
producing z-fighting at distance — fatal for a voxel game with a long view distance. The fix is
**reversed-Z**: map the near plane to 1.0 and the far plane to 0.0, which pairs the
floating-point depth buffer's dense exponent range near 0 with the perspective projection's
compressed far range, giving near-uniform precision across the whole frustum. This needs a
`GREATER` depth test and a far-plane clear of 0.0. It is essentially free and should be designed
in from day one (it interacts with the projection matrix, the depth pre-pass, and any
depth-reconstruction in screen-space passes).

---

## 2. Choosing the shading architecture

Three viable architectures; all are used in shipping AAA titles.

| Architecture | How lights reach surfaces | Strengths | Weaknesses |
|---|---|---|---|
| **Forward** | Loop all lights per pixel in the object shader | Simple; MSAA works; transparency native; low bandwidth | Light count per object limited; overdraw wastes shading |
| **Deferred** | Write material to G-buffer, shade in screen space | Decouples geometry from lighting; many lights cheaply; one shade per pixel | Heavy bandwidth; MSAA hard; transparency needs a separate forward pass; fixed material model |
| **Clustered / Tiled (Forward+ or Clustered Deferred)** | Bin lights into a 3D froxel grid, each pixel reads only its cluster's lights | Scales to thousands of lights; works for *both* forward and deferred; transparency-friendly | Needs compute shaders & structured buffers; cluster build cost |

**Modern default:** **Clustered shading.** Build a camera-frustum-aligned 3D grid of clusters
(e.g. 16×9×24 in screen-XY × view-Z, Z sliced *exponentially*). A compute pass assigns each
light to the clusters its bounding volume touches. Then either:

- **Clustered Forward+** — geometry shader reads its cluster's light list. Keeps MSAA and
  transparency easy; preferred when material variety is high (it is, for a voxel game with
  many block types) and bandwidth matters.
- **Clustered Deferred** — G-buffer first, then shade reading the same cluster lists.

The key insight from the literature: *the cluster light-list build is identical for forward
and deferred*, so a hybrid (opaque deferred, transparent forward, shared light grid) is a
common AAA choice. Pick **clustered forward+** as the baseline unless profiling demands
deferred; it keeps MSAA viable, avoids fat G-buffer bandwidth, and handles high material
variety better than classic deferred. (HDR and wide-gamut are orthogonal to this choice —
both architectures shade into the same fp16 linear targets.)

**The Z-slice equation** (exponential slicing) maps view-space depth to a cluster index so
slices are thin near the camera and grow with distance:
```
slice  = floor( log(−z_view) · (numSlices / log(far/near)) − log(near) · numSlices/log(far/near) )
z(k)   = near · (far/near)^(k / numSlices)            // inverse: slice boundary depths
```
Light assignment runs in a compute pass: each cluster's view-space AABB is tested against every
light's bounding sphere/cone, and surviving light indices are packed into a global index buffer
that the shading pass reads via a per-cluster `(offset,count)`. With reversed-Z the depth→slice
math must account for the flipped mapping (reconstruct linear view-Z first, don't index off the
raw depth value).

---

## 3. The PBR material model (metallic–roughness)

The industry-standard parameterization (glTF, UE, Unity HDRP, Filament, Frostbite). Per
surface point you need:

| Parameter | Space | Meaning |
|---|---|---|
| **Base Color** | linear RGB [0..1] | Diffuse albedo for dielectrics; specular F₀ tint for metals |
| **Metallic** | scalar [0..1] | Treat as binary; intermediate values only for transition pixels |
| **Roughness** (perceptual) | scalar [0..1] | Microfacet spread; remapped to `α = roughness²` |
| **Normal** | tangent-space RGB | Per-pixel surface normal |
| **Reflectance** (dielectric F₀) | scalar | Optional; defaults to 0.5 → 4% Fresnel |
| **Ambient Occlusion** | scalar | Baked/SS occlusion of *ambient* (IBL) only |
| **Emissive** | linear RGB (HDR) | Self-illumination, added after shading |

**Derived terms (the canonical remaps):**

```glsl
// Perceptual roughness → BRDF alpha. Clamp the *perceptual* roughness so α² doesn't
// underflow in fp16 (Filament clamps to 0.045, or 0.089 on half-float targets).
float perceptualRoughness = clamp(perceptualRoughnessIn, MIN_PERCEPTUAL_ROUGHNESS, 1.0);
float a   = perceptualRoughness * perceptualRoughness;   // GGX α  (NOT the perceptual value)
float a2  = a * a;                                       // α², as used by D and V in §3.1

// F0 (specular reflectance at normal incidence)
//   dielectrics: a fixed ~4% gray, optionally artist-controlled via 'reflectance'
//   metals:      tinted by baseColor
vec3 f0 = mix(vec3(0.16 * reflectance * reflectance), baseColor, metallic); // dielectric default 0.04
vec3 diffuseColor = (1.0 - metallic) * baseColor;                            // metals have no diffuse
```

Defaults worth memorizing: **dielectric F₀ = 0.04**, polyurethane/clear-coat IOR 1.5 → 0.04,
water ≈ 0.02, gems ≈ 0.05–0.08.

### 3.1 The specular BRDF — Cook-Torrance microfacet

Specular = `D · G · F / (4 · NoV · NoL)`. The modern, energy-correct choices:

**D — Normal Distribution Function: GGX / Trowbridge-Reitz**
```
D_GGX(NoH, a) = a² / ( π · ((NoH)² · (a² − 1) + 1)² )
```
GGX is the industry standard for its long, realistic specular tails.

**G / V — Geometric shadowing-masking: Smith height-correlated, folded into a *visibility* term**
The visibility term `V = G / (4·NoV·NoL)` folds the `4·NoV·NoL` denominator in:
```
V_SmithGGX(NoV, NoL, a) =
   0.5 / ( NoL·√((NoV)²(1−a²)+a²) + NoV·√((NoL)²(1−a²)+a²) )
```
Use the height-correlated Smith form (Heitz 2014) — it's more correct than the separable
Schlick-GGX approximation and barely more expensive.

**F — Fresnel: Schlick approximation**
```
F_Schlick(VoH, f0) = f0 + (1 − f0)·(1 − VoH)⁵
```
(Add an `f90` term for grazing-angle roughness falloff if desired.)

### 3.2 The diffuse BRDF

Lambert (`albedo / π`) is the default and is correct enough for most surfaces. Frostbite and
others offer a *Disney/Burley* diffuse that adds roughness-dependent retro-reflection at
grazing angles — better for cloth/skin but not energy-conserving without care. **Start with
Lambert.**

### 3.3 Multi-scattering energy compensation

Single-scatter Cook-Torrance *loses energy* at high roughness (rough metals look too dark).
Fix with a multiscatter compensation term derived from the DFG LUT (split-sum, §6):
```
energyCompensation = 1.0 + f0 * (1.0 / dfg.y − 1.0);
specular *= energyCompensation;
```
A correct PBR pipeline makes a fully reflective metal indistinguishable from its environment
*regardless of roughness* — that's the test that this term is right.

### 3.4 Optional extended lobes (add later)
- **Clear coat** — second specular lobe, fixed F₀=0.04, Kelemen visibility. Attenuates the
  base *diffuse* by `(1 − Fc)` and the base *specular* by `(1 − Fc)²` — Filament's form is
  `(Fd + Fr·(1 − Fc))·(1 − Fc) + Frc`. (Car paint, lacquer, wet surfaces.)
- **Anisotropy** — split α into `αt = α(1+aniso)`, `αb = α(1−aniso)` (brushed metal, hair).
- **Cloth / sheen** — Charlie NDF + inverted geometry term (fabric).
- **Subsurface** — wrapped diffuse or full SSS (skin, wax, foliage, snow).

### 3.5 Specular anti-aliasing (geometric / normal-map AA)

A gap most "PBR tutorials" skip and a *guaranteed* problem for blocky voxel geometry with sharp
normals and high-frequency detail textures: when a smooth (low-roughness) surface's normal varies
faster than one pixel, the thin specular highlight aliases into shimmering, crawling fireflies
that no MSAA/FXAA can fully fix (it's sub-pixel BRDF aliasing, not edge aliasing). The physically
grounded fix is to **widen roughness to cover the normal variance inside the pixel's footprint**:

```glsl
// Kaplanyan/Tokuyoshi-style geometric specular AA, evaluated per-pixel in the shading pass
vec3  dndx = dFdx(normalWS), dndy = dFdy(normalWS);
float variance   = SIGMA2 * (dot(dndx, dndx) + dot(dndy, dndy));   // SIGMA2 = 0.15915494 (1/2π, per the paper)
float kernelRough = min(2.0 * variance, KAPPA);                    // KAPPA = 0.18 clamp
float a2_aa = saturate(a2 + kernelRough);                          // widen GGX α² (the kernel adds to α², not α)
```

Combine with **mip-mapped normal maps + roughness baked from normal-map variance** (Toksvig or
LEAN/CLEAN mapping) so distant tiles converge to the right roughness instead of flickering. This
is cheaper and more robust than relying on TAA alone, and TAA + specular AA together are the
standard AAA combination.

---

## 4. Lighting: analytic lights + image-based lighting

A surface's final radiance = Σ(analytic lights) + ambient (IBL). Both run through the *same*
BRDF.

### 4.1 Analytic (punctual) lights — physical units
- Use **physical intensity units**: directional lights in lux (illuminance), punctual lights
  in lumens/candela. This makes a single exposure value work across a whole scene.
- **Reference values** (Frostbite) so the numbers mean something:

  | Source | Value |
  |---|---|
  | Full daylight (sun + sky) | ~100,000 lux |
  | Overcast midday | ~20,000 lux |
  | Sun just at horizon | ~400 lux |
  | Full moon, clear night | ~0.05–0.3 lux (≈1 lux only at the extreme) |
  | 40 W incandescent bulb | ~450 lumens |
  | 100 W incandescent bulb | ~1,600 lumens |

  Punctual intensity (candela) relates to luminous power: `I = Φ / (4π)` for an isotropic point
  light, `I = Φ / (2π(1−cosθ))` for a spotlight of half-angle θ.
- **Inverse-square falloff** with a smooth windowing function so the light reaches 0 at its
  radius without a hard clip:
  ```
  attenuation = (1 / max(d², 0.01²)) · saturate(1 − (d/radius)⁴)²
  ```
- Spot lights add an angular falloff (smoothstep between inner/outer cone).
- Each light evaluates `(diffuseBRDF + specularBRDF) · NoL · lightColor · intensity · attenuation · shadow`.

### 4.2 Image-Based Lighting (ambient/environment)
IBL provides the "everything else" lighting — the sky and environment reflected/absorbed. It
splits into two integrals:

**Diffuse irradiance** — precompute an *irradiance map* (small cubemap or SH L2 coefficients)
by convolving the environment with a cosine lobe. Spherical harmonics (9 RGB coeffs) is the
compact AAA choice.

**Specular radiance — the split-sum approximation (Karis/UE4):**
```
specularIBL ≈ prefilteredEnv(R, roughness) · (f0 · DFG.x + DFG.y)
```
- **Prefiltered environment map** — the env cubemap pre-convolved with GGX at several
  roughness levels, stored in mip chain (mip = roughness).
- **DFG / BRDF LUT** — a 2D lookup (`NoV` × `roughness`) of the environment BRDF integral,
  precomputed once, reused for all materials. Also feeds the energy-compensation term (§3.3).

For a game with a dynamic sky, the environment must be (cheaply) re-captured/re-convolved as
the sun moves — or use an *analytic* sky model (Hosek-Wilkie / Preetham) feeding a procedural
irradiance.

### 4.3 Occlusion of ambient
IBL is unshadowed by nature, so it must be attenuated by occlusion:
- **AO map** (baked) × **screen-space AO** (GTAO) for diffuse ambient. Combine multiple AO
  sources with `min()` or multiplicatively, not additively.
- **Specular occlusion** is *not* the same as diffuse AO — a fully occluded cavity can still
  catch a grazing reflection. Derive it from AO, roughness, and `NoV` rather than reusing the AO
  map directly (Lagarde's analytic form):
  ```glsl
  float specularOcclusion(float NoV, float ao, float roughness) {
      return saturate(pow(NoV + ao, exp2(-16.0*roughness - 1.0)) - 1.0 + ao);
  }
  ```
- **SSR** (§7) layers sharp local reflections on top of the (occluded) specular IBL, falling
  back to IBL where rays miss.
- A subtle but important correction: apply a **horizon-occlusion** factor so reflection rays that
  point *into* the surface (below the geometric horizon, common with strong normal maps) are
  faded out — otherwise normal-mapped surfaces leak light from behind them.

---

## 5. HDR, exposure, and tonemapping — the "HDR" in the title

This is what separates a flat renderer from a cinematic one.

### 5.1 Work in HDR linear
- All intermediate render targets are **floating point**: `R16G16B16A16_FLOAT` (or `R11G11B10`
  where alpha isn't needed) so radiance can exceed 1.0 — the sun, emissives, and bright
  speculars carry their true energy.
- Never clamp or sRGB-encode mid-pipeline. The first time values leave linear is the output
  transform (§5.4).

### 5.2 Auto-exposure (eye adaptation)
- Build a **luminance histogram** of the HDR frame in a compute pass.
- Compute average/log-average luminance, pick an exposure (key value) that maps the scene's
  mid-tone to a target, and **adapt over time** (exponential smoothing) so transitions from
  dark→bright feel like an eye/camera.
- Apply exposure as a single multiply *before* tonemapping. Optionally drive it from a
  physical camera model (EV100 from aperture/shutter/ISO) — Frostbite's approach.

### 5.3 Tonemapping operator
Maps unbounded HDR linear → [0,1] display range while preserving contrast and taming
highlights. Options, roughly in order of modern preference:
- **ACES** (Hill's fit / the RRT+ODT approximation) — the long-standing AAA filmic default;
  rich contrast, slightly saturated highlight shift.
- **AgX** — newer, gentler highlight desaturation (no neon clipping); increasingly preferred
  (Blender's default, used in recent titles).
- **Khronos PBR Neutral** — preserves albedo/hue, good for asset-accurate viewers.
- Older: Reinhard (washed out), Uncharted2/Hable (still fine).
  Avoid a bare Reinhard for a AAA look — pick ACES or AgX.

### 5.4 Output transform (OETF / display encode)
- **SDR:** encode linear → sRGB (the ~2.2 gamma OETF) as the very last step. If using an
  sRGB framebuffer the GPU does this for you — don't double-encode.
- **HDR displays:** skip the tonemap-to-SDR; instead map to the display via **PQ (HDR10)** or
  **scRGB**, in **Rec.2020** primaries, scaled to the display's nit range. This is where
  wide-gamut color management lives.

### 5.5 Dithering — the last step before 8-bit

After tonemapping, a smooth HDR gradient quantized to an 8-bit sRGB framebuffer shows visible
**banding** (sky gradients, dark fog, vignettes are the usual offenders). Add a tiny
**triangular-PDF (TPDF) dither** of ±1 LSB, ideally from a blue-noise texture, *after* the OETF
and immediately before quantization:
```glsl
// outColor is already display-encoded (sRGB) in [0,1]
outColor += (blueNoise(gl_FragCoord.xy) - blueNoise(gl_FragCoord.xy + offset)) / 255.0;
```
This trades imperceptible noise for the elimination of contouring and is mandatory for a clean
look at 8-bit. (A true 10-bit/HDR output path mostly removes the need.)

### 5.6 Bloom (HDR energy bleed)

Bloom runs on **HDR linear color before tonemapping** (it represents the camera/eye scattering
energy from bright sources), not on the post-tonemap image. The modern recipe is the
**Call of Duty / Jimenez progressive dual-filter**, not a fixed-radius Gaussian:
- **Downsample** the HDR buffer through a mip pyramid with a 13-tap filter. On the *first*
  downsample apply a **Karis average** (weight each tap by `1/(1+luma)`) to stop single bright
  pixels from becoming firefly bloom flares.
- **Upsample** back up the pyramid with a 3×3 tent filter, *additively* accumulating each level.
- **Composite** by lerping the original HDR scene toward the bloom pyramid by a small factor
  (e.g. 0.04) — energy-preserving, resolution-independent, and naturally wide.

Avoid a hard "bright-pass threshold then blur": it clips energy, is resolution-dependent, and
flickers. A soft knee threshold (or none, relying on the lerp factor) is the AAA choice.

---

## 6. Precomputation / lookup tables (do these offline or at load)
- **BRDF/DFG LUT** — 2D, `NoV × roughness`, independent of the scene; bake once, ship it.
- **Irradiance SH or map** — per environment; recompute when the sky changes.
- **Prefiltered specular env mip chain** — per environment; recompute when the sky changes.
- **Blue-noise textures** — for dithering, TAA jitter, and SSAO/SSR sampling.

---

## 7. Screen-space effects (the polish layer)

| Effect | Inputs | Notes |
|---|---|---|
| **GTAO** (Ground-Truth AO) | depth + normal | Best modern SSAO; horizon-search, physically grounded; multiply into ambient diffuse |
| **SSR** (screen-space reflections) | depth + normal + roughness + prev HDR color | Ray-march depth buffer; fall back to IBL where rays miss/leave screen; roughness-aware blur |
| **Contact shadows** | depth | Short screen-space ray from each pixel toward the light; fills the gap CSMs miss at contact points |
| **SSGI** (optional) | depth + normal + prev color | One-bounce diffuse GI in screen space |

All of these are *approximations that fail off-screen* — they augment, never replace, IBL and
shadow maps.

---

## 8. Shadows

- **Directional (sun): Cascaded Shadow Maps (CSM).** Split the view frustum into 3–4 cascades
  along Z; render a depth map per cascade from the light. Near cascades get high effective
  resolution, far ones cover more area. Stabilize cascades (texel-snapping) to kill shimmer.
- **Filtering:** PCF (multi-tap) for soft edges; **PCSS / contact-hardening** for
  distance-varying penumbra (sharp at contact, soft far away).
- **Punctual lights:** cube/dual-paraboloid shadow maps; cull aggressively via the cluster grid.
- **Contact shadows** (§7) patch the small-scale leak CSMs can't resolve.
- **State of the art:** UE5 **Virtual Shadow Maps** (one huge virtual page-cached map) and
  distance-field/ray-traced shadows — aspirational, not a starting requirement.

---

## 9. Anti-aliasing

- **TAA is the AAA default.** Jitter the projection matrix sub-pixel each frame; reproject the
  previous frame using a **motion-vector buffer**; blend with neighborhood **variance
  clipping** (in YCoCg) to reject ghosting; bicubic history sampling; apply a **negative mip
  bias** so textures aren't over-blurred, then a light sharpen pass.
  TAA *requires* motion vectors and sub-pixel jitter to be designed in from the start — it is
  not a bolt-on. This is the single most architecture-invasive AA choice.
- **MSAA** — clean but expensive and awkward with deferred; viable with forward+.
- **FXAA / SMAA** — cheap spatial fallback, often applied to UI or as a TAA complement.
- **Upscalers** (DLSS/FSR/XeSS/TSR) are temporal-AA supersets and the current frontier; they
  reuse the same motion-vector + jitter infrastructure.

---

## 10. Color management throughout
- Author **albedo/base-color and emissive textures as sRGB** (decode to linear on sample).
- Author **data textures (normal, roughness, metallic, AO) as linear** — never sRGB-decode them.
- Do all math in linear, ideally tracking working-space primaries (sRGB/Rec.709 linear for
  SDR; Rec.2020 for HDR output).
- Only the final OETF/output transform converts to display encoding.

---

## 11. Minimum viable AAA pipeline — recommended build order

A pragmatic sequence to stand this up without boiling the ocean:

0. **Device & depth foundation** — fp16 render targets, **reversed-Z with a `[0,1]` depth range**,
   the sRGB encode policy decided, and a validation-layer callback wired up. These are cheap to
   set up first and *very* expensive to retrofit.
1. **Linear HDR core** — sRGB texture sampling, a tonemap (ACES/AgX) + sRGB output, dither
   before quantization (§5.5). *Get linear-light correctness before anything else.*
2. **Core metallic-roughness BRDF** — GGX D + Smith-correlated V + Schlick F + Lambert diffuse,
   one directional (sun) light in physical-ish units.
3. **IBL** — DFG LUT + irradiance (SH) + prefiltered specular env; split-sum; energy
   compensation. This is the biggest single jump in visual quality.
4. **Shadows** — CSM for the sun, PCF filtering, stabilized cascades.
5. **Clustered light culling** — froxel grid + compute light assignment; add punctual lights.
6. **Auto-exposure** — luminance histogram + temporal adaptation.
7. **TAA** — jitter + motion vectors + reprojection (design motion vectors in from step 1).
8. **Screen-space polish** — GTAO, then SSR, then contact shadows.
9. **Post stack** — bloom (threshold-free dual-filter down/upsample with Karis average, §5.6),
   then DoF/motion blur.
10. **Volumetrics & extended material lobes** — as needed.

Each step is independently shippable and visually validates the one before it.

---

## Sources

- [Physically Based Rendering in Filament (google.github.io)](https://google.github.io/filament/Filament.md.html) — BRDF formulas, remaps, energy compensation, clear coat/aniso/cloth, defaults
- [Filament — Physically Based Rendering Theory](https://www.mintlify.com/google/filament/concepts/pbr-theory)
- [LearnOpenGL — PBR Theory](https://learnopengl.com/PBR/Theory) and [Deferred Shading](https://learnopengl.com/Advanced-Lighting/Deferred-Shading)
- [Moving Frostbite to Physically Based Rendering v3 (Lagarde & de Rousiers, SIGGRAPH 2014)](https://seblagarde.files.wordpress.com/2015/07/course_notes_moving_frostbite_to_pbr_v32.pdf) — physical light units, energy conservation, camera/exposure
- [Crash Course in BRDF Implementation — Jakub Boksansky](https://boksajak.github.io/files/CrashCourseBRDF.pdf)
- [Designing a Linear HDR Rendering Pipeline — kosmonaut's blog](https://kosmonautblog.wordpress.com/2017/03/26/designing-a-linear-hdr-pipeline/)
- [Unity URP — G-buffer layout (Deferred / Deferred+)](https://docs.unity3d.com/6000.4/Documentation/Manual/urp/rendering/g-buffer-layout.html)
- [Forward vs Deferred Shading — Unreal Art Optimization](https://unrealartoptimization.github.io/book/pipelines/forward-vs-deferred/)
- [Temporal AA and the Quest for the Holy Trail — The Code Corsair](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/) and [Intel GameTechDev TAA](https://github.com/GameTechDev/TAA)
- [LearnOpenGL — Cascaded Shadow Maps](https://learnopengl.com/Guest-Articles/2021/CSM) and [MJP — A Sampling of Shadow Techniques](https://therealmjp.github.io/posts/shadow-maps/)
- [Cascaded Shadow Maps with Soft Shadows — Alex Tardif](https://alextardif.com/shadowmapping.html)
- [Virtual Shadow Maps in Unreal Engine 5](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine)

**Gap-fills:**
- [Reverse Z (and why it's so awesome) — Tom Hulton-Harrop](https://tomhultonharrop.com/posts/reverse-z/) — reversed-Z depth precision
- [How to render to HDR displays on Windows 10 — pyromuffin](https://www.pyromuffin.com/2018/07/how-to-render-to-hdr-displays-on.html) and [Programming HDR monitor support in Direct3D — asawicki](https://www.asawicki.info/news_1703_programming_hdr_monitor_support_in_direct3d) — scRGB/HDR10 swapchains in DXGI
- [Improved Geometric Specular Antialiasing — Tokuyoshi & Kaplanyan (2019)](https://www.activision.com/cdn/research/Improved_Geometric_Specular_AA_2019.pdf) and [Filament §4.10 specular AA](https://google.github.io/filament/Filament.md.html#materialsystem/specularantialiasing)
- [Next Generation Post Processing in Call of Duty: Advanced Warfare — Jorge Jimenez, SIGGRAPH 2014](https://www.iryoku.com/next-generation-post-processing-in-call-of-duty-advanced-warfare/) — dual-filter bloom + Karis average firefly suppression
- [Moving Frostbite to PBR (Lagarde) — specular occlusion & physical light unit reference values](https://seblagarde.files.wordpress.com/2015/07/course_notes_moving_frostbite_to_pbr_v32.pdf)
- [Clustered Shading — Olsson, Billeter & Assarsson (2012)](https://efficientshading.com/wp-content/uploads/clustered_shading_preprint.pdf) and [A Primer on Clustered Forward/Deferred — Angel Ortiz](https://www.aortiz.me/2018/12/21/CG.html) — exponential Z-slice equation, compute light assignment
