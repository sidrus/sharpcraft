import os
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image

from block_materials.labpbr import MaterialRenders

DEFAULT_DESIGNER_DIR = Path("D:/SteamLibrary/steamapps/common/Substance 3D Designer 2023")


def resolve_designer_dir() -> Path:
    return Path(os.environ.get("SUBSTANCE_DESIGNER_DIR", DEFAULT_DESIGNER_DIR))


def cook(package: Path) -> Path:
    subprocess.run(
        [resolve_designer_dir() / "sbscooker.exe", "--inputs", package, "--output-path", package.parent, "--quiet"],
        check=True,
    )
    return package.with_suffix(".sbsar")


def render(archive: Path, size_log2: int) -> MaterialRenders:
    output_dir = archive.parent / archive.stem
    output_dir.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        [
            resolve_designer_dir() / "sbsrender.exe",
            "render",
            "--input",
            archive,
            "--set-value",
            f"$outputsize@{size_log2},{size_log2}",
            "--output-path",
            output_dir,
            "--output-name",
            "{outputNodeName}",
            "--output-bit-depth",
            "16",
        ],
        check=True,
    )
    return MaterialRenders(
        base_color=load(output_dir / "basecolor.png")[..., :3],
        height=first_channel(load(output_dir / "height.png")),
        roughness=first_channel(load(output_dir / "roughness.png")),
        ambient_occlusion=first_channel(load(output_dir / "ambientocclusion.png")),
    )


def first_channel(pixels: np.ndarray) -> np.ndarray:
    return pixels if pixels.ndim == 2 else pixels[..., 0]


def load(path: Path) -> np.ndarray:
    with Image.open(path) as image:
        pixels = np.asarray(image)
    scale = 65535.0 if pixels.dtype == np.uint16 or pixels.max() > 255 else 255.0
    return pixels.astype(np.float32) / scale
