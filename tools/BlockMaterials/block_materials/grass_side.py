import numpy as np

from block_materials.filtering import normalized
from block_materials.labpbr import MaterialRenders

BAND_DEPTH = 0.14
BAND_WAVE = 0.08
BLADE_FRINGE = 0.07
EDGE_SMOOTHING = 31
SOIL_HEIGHT = 0.55
OVERHANG_SHADOW = 0.5
OVERHANG_FALLOFF = 0.04
LUMINANCE_WEIGHTS = np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)


def compose_grass_side(layers: tuple[MaterialRenders, MaterialRenders]) -> MaterialRenders:
    dirt, grass = layers
    size = dirt.height.shape[0]
    row = np.linspace(0.0, 1.0, size, endpoint=False)[:, None]
    wave = smooth_columns(grass.height.mean(axis=0))
    blades = normalized(grass.base_color @ LUMINANCE_WEIGHTS)
    edge = BAND_DEPTH + BAND_WAVE * wave[None, :] + BLADE_FRINGE * blades
    band = (row < edge).astype(np.float32)
    below = np.clip(row - edge, 0.0, None)
    shadow = 1.0 - OVERHANG_SHADOW * np.exp(-below / OVERHANG_FALLOFF) * (1.0 - band)

    def mix(soil: np.ndarray, blades: np.ndarray) -> np.ndarray:
        weight = band if soil.ndim == 2 else band[..., None]
        return soil * (1.0 - weight) + blades * weight

    return MaterialRenders(
        base_color=mix(dirt.base_color, grass.base_color) * shadow[..., None],
        height=mix(dirt.height * SOIL_HEIGHT, SOIL_HEIGHT + grass.height * (1.0 - SOIL_HEIGHT)),
        roughness=mix(dirt.roughness, grass.roughness),
        ambient_occlusion=mix(dirt.ambient_occlusion, grass.ambient_occlusion) * shadow,
        normal=mix(dirt.normal, grass.normal) if dirt.normal is not None and grass.normal is not None else None,
    )


def smooth_columns(profile: np.ndarray) -> np.ndarray:
    kernel = np.ones(EDGE_SMOOTHING) / EDGE_SMOOTHING
    padded = np.concatenate([profile[-EDGE_SMOOTHING:], profile, profile[:EDGE_SMOOTHING]])
    smoothed = np.convolve(padded, kernel, mode="same")[EDGE_SMOOTHING:-EDGE_SMOOTHING]
    return normalized(smoothed)
