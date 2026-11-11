import sys
from pathlib import Path

import numpy as np
from PIL import Image

from block_materials.designer import load


def compose_sheet(render_dir: Path) -> Path:
    tiles = []
    for path in sorted(render_dir.glob("*.png")):
        if path.stem == "sheet":
            continue
        pixels = load(path)
        rgb = pixels[..., :3] if pixels.ndim == 3 else np.repeat(pixels[..., None], 3, axis=2)
        tiles.append(np.round(np.clip(rgb, 0, 1) * 255).astype(np.uint8))
    sheet = render_dir / "sheet.png"
    Image.fromarray(np.hstack(tiles)).save(sheet)
    return sheet


if __name__ == "__main__":
    print(compose_sheet(Path(sys.argv[1])))
