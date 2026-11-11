import sys
from collections.abc import Callable
from dataclasses import dataclass, replace
from pathlib import Path

from PIL import Image

from block_materials.designer import cook, render
from block_materials.filtering import blur_tiling, normalized
from block_materials.grass_side import compose_grass_side
from block_materials.labpbr import MaterialRenders, pack_material
from block_materials.sbs import Graph
from block_materials.scans import fetch_scan, load_scan
from block_materials.stone import RELIEF_DEPTH as STONE_RELIEF_DEPTH
from block_materials.stone import build_stone
from block_materials.water import RELIEF_DEPTH as WATER_RELIEF_DEPTH
from block_materials.water import build_water

TOOL_DIR = Path(__file__).resolve().parents[1]
BUILD_DIR = TOOL_DIR / "build"
BLOCK_TEXTURE_DIR = TOOL_DIR.parents[1] / "src" / "SharpCraft.CoreMods" / "Assets" / "Textures" / "Blocks"
SIZE_LOG2 = 10
DIRT_SCAN = "Ground106"
GRASS_SCAN = "Grass004"
SAND_SCAN = "Ground080"
BEDROCK_SCAN = "Rock031"
GRASS_ROUGHNESS_FLOOR = 0.5
GRASS_CLUMP_SIZE = 0.02
GRASS_RELIEF_DEPTH = 0.03


@dataclass(frozen=True)
class BlockMaterial:
    render: Callable[[int], MaterialRenders]
    relief_depth: float


def designed(build: Callable[[], Graph]) -> Callable[[int], MaterialRenders]:
    def render_graph(size_log2: int) -> MaterialRenders:
        graph = build()
        package = BUILD_DIR / f"{graph.identifier}.sbs"
        graph.write(package)
        return render(cook(package), size_log2)

    return render_graph


def scanned(asset: str) -> Callable[[int], MaterialRenders]:
    return lambda size_log2: load_scan(fetch_scan(asset, size_log2))


def grass_top(size_log2: int) -> MaterialRenders:
    blades = scanned(GRASS_SCAN)(size_log2)
    roughness = GRASS_ROUGHNESS_FLOOR + (1.0 - GRASS_ROUGHNESS_FLOOR) * blades.roughness
    clumps = normalized(blur_tiling(blades.height, GRASS_CLUMP_SIZE * (1 << size_log2)))
    return replace(blades, height=clumps, roughness=roughness)


def grass_side(size_log2: int) -> MaterialRenders:
    return compose_grass_side((scanned(DIRT_SCAN)(size_log2), grass_top(size_log2)))


MATERIALS = {
    "stone": BlockMaterial(designed(build_stone), STONE_RELIEF_DEPTH),
    "dirt": BlockMaterial(scanned(DIRT_SCAN), 0.06),
    "grass_top": BlockMaterial(grass_top, GRASS_RELIEF_DEPTH),
    "grass_side": BlockMaterial(grass_side, 0.06),
    "sand": BlockMaterial(scanned(SAND_SCAN), 0.03),
    "bedrock": BlockMaterial(scanned(BEDROCK_SCAN), 0.08),
    "water": BlockMaterial(designed(build_water), WATER_RELIEF_DEPTH),
}


def main() -> None:
    for name in sys.argv[1:] or MATERIALS:
        build_material(name)


def build_material(name: str) -> None:
    material = MATERIALS[name]
    packed = pack_material(material.render(SIZE_LOG2), material.relief_depth)
    Image.fromarray(packed.albedo, "RGBA").save(BLOCK_TEXTURE_DIR / f"{name}.png")
    Image.fromarray(packed.normal, "RGBA").save(BLOCK_TEXTURE_DIR / f"{name}_n.png")
    Image.fromarray(packed.specular, "RGBA").save(BLOCK_TEXTURE_DIR / f"{name}_s.png")
    print(f"Built {name}")


if __name__ == "__main__":
    main()
