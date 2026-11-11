import sys
from collections.abc import Callable
from dataclasses import dataclass
from pathlib import Path

from PIL import Image

from block_materials.designer import cook, render
from block_materials.labpbr import pack_material
from block_materials.sbs import Graph
from block_materials.stone import RELIEF_DEPTH as STONE_RELIEF_DEPTH
from block_materials.stone import build_stone

TOOL_DIR = Path(__file__).resolve().parents[1]
BUILD_DIR = TOOL_DIR / "build"
BLOCK_TEXTURE_DIR = TOOL_DIR.parents[1] / "src" / "SharpCraft.CoreMods" / "Assets" / "Textures" / "Blocks"
SIZE_LOG2 = 10


@dataclass(frozen=True)
class BlockMaterial:
    build: Callable[[], Graph]
    relief_depth: float


MATERIALS = {
    "stone": BlockMaterial(build_stone, STONE_RELIEF_DEPTH),
}


def main() -> None:
    for name in sys.argv[1:] or MATERIALS:
        build_material(name)


def build_material(name: str) -> None:
    material = MATERIALS[name]
    package = BUILD_DIR / f"{name}.sbs"
    material.build().write(package)
    packed = pack_material(render(cook(package), SIZE_LOG2), material.relief_depth)
    Image.fromarray(packed.albedo, "RGBA").save(BLOCK_TEXTURE_DIR / f"{name}.png")
    Image.fromarray(packed.normal, "RGBA").save(BLOCK_TEXTURE_DIR / f"{name}_n.png")
    Image.fromarray(packed.specular, "RGBA").save(BLOCK_TEXTURE_DIR / f"{name}_s.png")
    print(f"Built {name}")


if __name__ == "__main__":
    main()
