# Physical Units Specification

Normative unit system for SharpCraft's renderer. Every radiometric and photometric quantity in the
pipeline has exactly one unit defined here, and every constant is either a measured real-world value
or derived from one. A value that cannot be traced to this document is a bug.

`aaa-pbr-pipeline-research.md` explains why the pipeline is shaped the way it is. This document
defines what the numbers mean and how to prove they are right.

---

## 1. Invariants

These four statements hold everywhere. A change that breaks one is wrong regardless of how it looks
on screen.

1. **One unit system.** All light entering the shading math is photometric. Illuminance is lux,
   luminous intensity is candela, luminance is cd/m². No pass applies a scale factor that another
   pass does not see.
2. **Linear until the output transform.** Radiance stays linear and unbounded until §7.
3. **Exposure happens once.** Exactly one multiply converts scene luminance to display-referred
   values, and it is derived from EV100.
4. **No unit-carrying tuning knobs.** A slider may change a physical parameter (aperture, sun
   turbidity, time of day). A slider may not scale one pass relative to another.

Invariant 1 is the one this pipeline currently violates, and §9 shows where.

---

## 2. Quantities and units

| Quantity | Unit | Symbol | Where it lives |
|---|---|---|---|
| Directional light strength | lux (lm/m²) | E⊥ | Sun, sky |
| Punctual light power | lumen (lm) | Φ | Torches, lamps |
| Punctual light intensity | candela (lm/sr) | I | Derived from Φ |
| Surface luminance | cd/m² (nit) | L | Every shaded fragment |
| Scene average luminance | cd/m² | L_avg | Auto-exposure input |
| Exposure value at ISO 100 | stops | EV100 | Auto and manual exposure |
| Exposure multiplier | 1/(cd/m²) | n/a | Applied once, §6 |
| Solid angle | steradian | Ω | Sun disk, area lights |

Luminance from a Lambertian surface under illuminance E at incidence angle θ is

```
L = E · cos(θ) · ρ / π
```

where ρ is albedo. The division by π is not optional and is the most common place for a factor to go
missing. Test T9 checks it directly.

---

## 3. Light sources

### 3.1 Reference illuminance

Measured values for a clear day, reproduced from the Frostbite course notes and Filament's
documentation. Authored lights must land in these ranges.

| Condition | Illuminance |
|---|---|
| Sun at perpendicular incidence | 81,000 to 105,000 lx |
| Sky at perpendicular incidence | 9,000 to 25,000 lx |
| Sun plus sky, clear midday | 90,000 to 130,000 lx |
| Overcast midday | ~20,000 lx |
| Sun at the horizon | ~400 lx |
| Full moon, clear night | ~1 lx |
| Starlight only | ~0.001 lx |

The working value for clear midday sun is **100,000 lux** normal to the rays.

### 3.2 Sun geometry

| Property | Value |
|---|---|
| Angular diameter | 0.5334° |
| Angular radius | 4.6542 × 10⁻³ rad |
| Solid angle Ω = 2π(1 − cos θ) | 6.805 × 10⁻⁵ sr |
| Disk luminance at 100,000 lx | 1.47 × 10⁹ cd/m² |

The angular radius is the single source for both the sun disk size and the shadow penumbra width
(§8). It is a measured constant, not a tuning value.

Sun illuminance as a function of solar elevation follows atmospheric extinction rather than the
piecewise ramp the engine uses today. The elevation angle already drives the sky model, so the same
angle drives illuminance.

### 3.3 Sky

The sky is an extended source, so it is authored as radiance and its contribution to a surface is the
integral over the hemisphere. The IBL capture must be fed the same radiance the skybox draws, in the
same units, with no scale factor between them. Sky illuminance on a horizontal surface is the
verifiable output, and §3.1 gives the range it must fall in.

### 3.4 Punctual lights

Authored in lumens. Intensity follows from the emission geometry.

```
Isotropic point:  I = Φ / (4π)
Spot, half-angle θ:  I = Φ / (2π(1 − cos θ))
```

Falloff is inverse-square with a smooth window so the light reaches zero at its cull radius.

```
attenuation = (1 / max(d², 0.01²)) · saturate(1 − (d/radius)⁴)²
```

Reference values: a 40 W incandescent bulb is about 450 lm, a 100 W bulb about 1,600 lm. A torch
flame is roughly 50 to 150 lm.

---

## 4. Dynamic range and pre-exposure

The scene spans about twelve orders of magnitude, from 10⁻³ cd/m² for a night sky to 1.47 × 10⁹
cd/m² for the sun disk. An fp16 render target saturates at 65,504, so **physical luminance cannot be
stored directly in the scene buffer.**

Pre-exposure is therefore mandatory. Shading multiplies outgoing luminance by the previous frame's
exposure multiplier before writing to the scene target, and the output pass skips the multiply it
would otherwise apply. Any pass needing absolute luminance divides the pre-exposure back out.

Worked example at 100,000 lux with the exposure of §6:

| Surface | Luminance | Pre-exposed |
|---|---|---|
| 18% gray, normal incidence | 5,730 cd/m² | 0.104 |
| 30% albedo grass | 9,549 cd/m² | 0.174 |
| 80% albedo snow | 25,465 cd/m² | 0.463 |
| Sun disk | 1.47 × 10⁹ cd/m² | 26,700 |

Every value now fits fp16 with usable precision, including the sun disk.

---

## 5. Materials

| Property | Constraint |
|---|---|
| Dielectric F0 | 0.04, corresponding to IOR 1.5 |
| Metal F0 | The base color, no separate specular value |
| Dielectric albedo | 0.02 to 0.9. Charcoal is 0.04, fresh snow is 0.81 |
| Roughness | Perceptual, squared to alpha before the BRDF |

Albedo outside that range is not a material, it is an authoring error, and the furnace tests in §9
will fail on it.

---

## 6. Camera and exposure

### 6.1 Derivation

Photometric exposure at the sensor, where t is shutter time, N is aperture, and q is lens and
vignetting attenuation with a standard value of 0.65:

```
H = (q · t / N²) · L
```

Saturation-based sensitivity defines the sensitivity S that just saturates the sensor:

```
S_sat = 78 / H_sat
```

The 78 is chosen so that a meter reading of an 18% reflective surface lands below saturation with
headroom. Solving for the luminance that saturates the sensor gives

```
L_max = (78 / (q · S)) · 2^EV100
```

At S = 100 and q = 0.65 the leading factor is 78 / 65 = 1.2, so

```
L_max     = 1.2 · 2^EV100
exposure  = 1 / (1.2 · 2^EV100)
```

That single multiplier is the whole of invariant 3.

### 6.2 Manual camera

```
EV100 = log2( (N² / t) · (100 / S) )
```

Sunny 16 as a sanity check. At N = 16, t = 1/125 s, S = 100 this gives EV100 = log2(32,000) = 14.97,
which is the exposure a photographer uses in direct midday sun. Test T3 asserts it.

### 6.3 Auto exposure

The scene average drives EV100 through the reflected-light meter relation, with calibration constant
K = 12.5 as used by Canon, Nikon, and Sekonic:

```
EV100 = log2( L_avg · S / K )
```

At S = 100 this is `log2(8 · L_avg)`. Substituting into §6.1 collapses the whole chain to

```
exposure = 1 / (9.6 · L_avg)
```

A fully converged frame therefore renders its own average luminance to **0.1042**, and it does so at
any light level. That invariance is the strongest test in this document, because it fails the moment
any pass carries a private scale factor.

Adaptation smooths L_avg over time and must not clamp the multiplier. Clamping belongs in EV100
space, where a range of −6 to +17 covers starlight through direct sun.

The histogram bins the pre-exposed frame rather than absolute luminance, because §4 leaves the scene
target in pre-exposed units. Pre-exposure holds a metered scene near 0.1042 whatever the light
level, so a fixed log-luminance window of 2⁻⁸ to 2⁴ sits 4.7 stops below the metered gray and 7.3
stops above it. That spans coal at 4% reflectance through fresh snow at 81% with headroom at both
ends, at every solar elevation.

---

## 7. Output transform

Order is fixed. Bloom composites in HDR before exposure. Exposure applies once. The tonemap maps
exposed luminance to display-referred values. The OETF encodes for the display. Dithering is last,
immediately before the 8-bit write.

The current ACES fit is acceptable. AgX is the alternative worth evaluating later, since ACES shifts
hue on bright saturated colors, turning reds toward orange and blues toward purple. Both are display
transforms and neither changes anything above this line, so the choice is reversible and is not a
units question.

---

## 8. Shadows in physical terms

The sun is an area light of angular radius 4.6542 × 10⁻³ rad, which fixes the penumbra. For an
occluder at distance d from the receiver, the full penumbra width is

```
w = 2 · d · tan(4.6542e-3) = 9.31e-3 · d
```

A blocker 4 m away casts a 3.7 cm penumbra. A blocker 100 m away casts 93 cm. This replaces the
PCSS light size constant with a measured one, and it makes contact hardening fall out of the geometry
instead of being dialed in.

Depth bias and normal offset stay empirical, because they are artifacts of shadow map resolution
rather than physical quantities. They are bounded by texel size, so they are expressed as a multiple
of the cascade's world-space texel size and nothing else.

---

## 9. Conformance tests

The point of the spec. Each test states a number that must come out, so correctness stops being a
matter of opinion about a screenshot.

T1, T2, T3, T7, T8, T9, and T10 are arithmetic over the lighting model and run as plain unit tests.
T4, T5, T6, and the GPU halves of T1 and T7 run against a hidden-window OpenGL context through
`ShaderProbe`, which compiles the shipped GLSL and reads back a floating-point pixel.

| ID | Test | Expected |
|---|---|---|
| T1 | Full-frame Lambertian, albedo 0.18, lit head on. Sweep illuminance from 10² to 10⁵ lux. Converged auto-exposure. | 0.1042 linear at **every** light level |
| T2 | `exposureFromEV100(ev100FromLuminance(L))` for L across 10⁻³ to 10⁹ | Equals 1/(9.6·L) within 1e-6 relative |
| T3 | Manual camera N=16, t=1/125, S=100 | EV100 = 14.97, rendering an 0.18 surface to 0.1042 under 69,800 lux and to 0.149 under 100,000 lux |
| T4 | White furnace. Uniform environment of radiance L, no analytic lights, albedo 1.0, metallic 0, roughness swept 0 to 1 | Output equals L within 1% at every roughness |
| T5 | Metal furnace. As T4 with metallic 1, F0 = 1 | Output equals L within 1% |
| T6 | Sun disk luminance, exposure and pre-exposure divided out | 1.47 × 10⁹ cd/m² within 5% |
| T7 | Sun illuminance versus sky illuminance on a horizontal surface, sun at zenith | Ratio between 3:1 and 11:1 |
| T8 | Penumbra width under a 1 m post on flat ground | 9.31 mm within 20% |
| T9 | Lambertian luminance under known illuminance | L = E·ρ/π within 1% |
| T10 | Full moon scene, 1 lux | EV100 ≈ −1.13, image dark but not black |

T1 and T7 together are sufficient to catch every class of unit incoherence this pipeline has
suffered. Run them first.

---

## 10. Divergences

Where the implementation stands against this spec, with evidence.

| ID | Divergence | Location |
|---|---|---|
| D1 | PCSS light size is the constant 0.01 and the penumbra widens by a hand-picked factor with no blocker search. The physical width is the sun's angular radius over the blocker distance, which `ShadowCascades.PenumbraScale` already supplies per cascade. | `terrain.frag:162`, `water.frag:176`, `shadows.glsl:86` |
| D2 | The bloom threshold is a constant 1.0 in pre-exposed luminance. Pre-exposure normalizes the frame, so this is close to a threshold in stops, but it still drifts by the residual display gain whenever metering disagrees with the daylight model. | `PostProcessingRenderer.cs:42`, `bloom_down.frag:13` |

---

## 11. Build order

Each step ends with a test from §9 that passes, so progress is verifiable rather than asserted.

1. **Bloom threshold in EV space.** Express the threshold as an offset in stops from the metered
   exposure rather than a constant in pre-exposed luminance, so the same sources bloom whatever the
   residual display gain is. Closes D2.
2. **Physical shadows.** Drive PCSS from the sun's angular radius, with a blocker search against a
   non-comparison view of the shadow array so the penumbra widens with blocker distance rather than
   with depth. Closes D1.

---

## Sources

- Lagarde and de Rousiers, *Moving Frostbite to Physically Based Rendering*, SIGGRAPH 2014. Light
  units, reference illuminance tables, physically based camera.
- Google, *Physically Based Rendering in Filament*. Light unit definitions, sun and sky illuminance
  measurements, exposure formulation.
- Opsenica, *Automatic Exposure Using a Luminance Histogram*. EV100 derivation, K = 12.5, the 9.6
  factor, histogram binning.
- Microsoft, *Cascaded Shadow Maps*, and Holbert, *Normal Offset Shadows*, GDC 2011. Shadow bias.
