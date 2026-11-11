import numpy as np


def blur_tiling(pixels: np.ndarray, sigma: float) -> np.ndarray:
    size = pixels.shape[0]
    frequency = np.fft.fftfreq(size)
    radial = frequency[:, None] ** 2 + frequency[None, :] ** 2
    response = np.exp(-2.0 * (np.pi * sigma) ** 2 * radial)
    return np.real(np.fft.ifft2(np.fft.fft2(pixels) * response)).astype(np.float32)


def normalized(pixels: np.ndarray) -> np.ndarray:
    return (pixels - pixels.min()) / max(float(pixels.max() - pixels.min()), 1e-6)
