"""Build the Marina asphalt slope and exposed-aggregate map from its colour tile."""
from pathlib import Path

import numpy as np
from PIL import Image


def main():
    directory = Path(__file__).resolve().parents[2] / "Assets/_Project/Tracks/MarinaBay"
    image = Image.open(directory / "Street aggregate.png").convert("L")
    luminance = np.asarray(image.resize((512, 512), Image.Resampling.LANCZOS), dtype=np.float32)

    # Remove illumination gradients. Circular convolution keeps the mip chain tileable.
    spectrum = np.fft.rfft2(luminance)
    frequency_sq = np.fft.fftfreq(512)[:, None] ** 2 + np.fft.rfftfreq(512)[None, :] ** 2

    def low_pass(radius):
        kernel = np.exp(-2 * np.pi**2 * radius**2 * frequency_sq)
        return np.fft.irfft2(spectrum * kernel, s=luminance.shape, axes=(0, 1))

    chip = low_pass(.7) - low_pass(5)
    cluster = low_pass(2.5) - low_pass(12)
    height = .66 * np.tanh(chip / 13) + .34 * np.tanh(cluster / 6)
    # A pale chip suggests an exposed face, not a surveyed elevation. This is a
    # material estimate; it is never used for road collision or tyre friction.
    slope_u = (np.roll(height, 1, 1) - np.roll(height, -1, 1)) * .52
    slope_v = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * .52
    face = .5 + .35 * np.tanh(cluster / 6) + .15 * np.tanh(chip / 13)
    data = np.stack((.5 + slope_u, .5 + slope_v, face), axis=-1)
    Image.fromarray((np.clip(data, 0, 1) * 255).round().astype(np.uint8)).save(
        directory / "Street aggregate relief.png", optimize=True
    )


if __name__ == "__main__":
    main()
