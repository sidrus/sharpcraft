from dataclasses import dataclass

import numpy as np

LABPBR_FULL_DEPTH = 0.25
DIELECTRIC_F0_CODE = 10
NO_EMISSION_CODE = 255


@dataclass(frozen=True)
class MaterialRenders:
    base_color: np.ndarray
    height: np.ndarray
    roughness: np.ndarray
    ambient_occlusion: np.ndarray
    normal: np.ndarray | None = None


@dataclass(frozen=True)
class PackedMaterial:
    albedo: np.ndarray
    normal: np.ndarray
    specular: np.ndarray


def pack_material(renders: MaterialRenders, relief_depth: float) -> PackedMaterial:
    size = renders.height.shape[0]
    height = renders.height.astype(np.float64)
    depth = (1.0 - height) * relief_depth / LABPBR_FULL_DEPTH
    normal_x, normal_y = (
        calculate_normal(height * relief_depth * size) if renders.normal is None else decode_normal(renders.normal)
    )

    normal = np.empty((size, size, 4), dtype=np.uint8)
    normal[..., 0] = to_byte(normal_x * 0.5 + 0.5)
    normal[..., 1] = to_byte(normal_y * 0.5 + 0.5)
    normal[..., 2] = to_byte(renders.ambient_occlusion)
    normal[..., 3] = np.maximum(np.round(255 - 254 * depth), 1).astype(np.uint8)

    specular = np.empty((size, size, 4), dtype=np.uint8)
    specular[..., 0] = to_byte(1.0 - renders.roughness)
    specular[..., 1] = DIELECTRIC_F0_CODE
    specular[..., 2] = 0
    specular[..., 3] = NO_EMISSION_CODE

    albedo = np.empty((size, size, 4), dtype=np.uint8)
    albedo[..., :3] = to_byte(renders.base_color)
    albedo[..., 3] = 255

    return PackedMaterial(albedo, normal, specular)


def calculate_normal(height_in_texels: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    slope_x = (np.roll(height_in_texels, -1, axis=1) - np.roll(height_in_texels, 1, axis=1)) * 0.5
    slope_y = (np.roll(height_in_texels, -1, axis=0) - np.roll(height_in_texels, 1, axis=0)) * 0.5
    length = np.sqrt(slope_x * slope_x + slope_y * slope_y + 1.0)
    return -slope_x / length, -slope_y / length


def decode_normal(encoded: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    vector = encoded[..., :3].astype(np.float64) * 2.0 - 1.0
    vector /= np.linalg.norm(vector, axis=2, keepdims=True)
    return vector[..., 0], vector[..., 1]


def to_byte(values: np.ndarray) -> np.ndarray:
    return np.round(np.clip(values, 0.0, 1.0) * 255).astype(np.uint8)
