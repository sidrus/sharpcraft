import urllib.request
import zipfile
from pathlib import Path

import numpy as np

from block_materials.designer import first_channel, load
from block_materials.labpbr import MaterialRenders

AMBIENTCG_URL = "https://ambientcg.com/get?file={package}.zip"
SOURCE_DIR = Path(__file__).resolve().parents[1] / "build" / "sources"
USER_AGENT = "block-materials"


def fetch_scan(asset: str, size_log2: int) -> Path:
    package = f"{asset}_{1 << (size_log2 - 10)}K-PNG"
    scan_dir = SOURCE_DIR / package
    if scan_dir.is_dir():
        return scan_dir
    archive = SOURCE_DIR / f"{package}.zip"
    if not archive.is_file():
        SOURCE_DIR.mkdir(parents=True, exist_ok=True)
        request = urllib.request.Request(AMBIENTCG_URL.format(package=package), headers={"User-Agent": USER_AGENT})
        with urllib.request.urlopen(request) as response:
            archive.write_bytes(response.read())
    with zipfile.ZipFile(archive) as contents:
        for member in contents.namelist():
            if member.startswith(f"{package}_") and member.endswith(".png"):
                contents.extract(member, scan_dir)
    return scan_dir


def load_scan(scan_dir: Path) -> MaterialRenders:
    def read(channel: str) -> np.ndarray:
        return load(next(scan_dir.glob(f"*_{channel}.png")))

    height = first_channel(read("Displacement"))
    height = (height - height.min()) / max(float(height.max() - height.min()), 1e-6)
    occlusion_files = list(scan_dir.glob("*_AmbientOcclusion.png"))
    occlusion = first_channel(load(occlusion_files[0])) if occlusion_files else np.ones_like(height)
    return MaterialRenders(
        base_color=read("Color")[..., :3],
        height=height,
        roughness=first_channel(read("Roughness")),
        ambient_occlusion=occlusion,
        normal=read("NormalDX")[..., :3],
    )
