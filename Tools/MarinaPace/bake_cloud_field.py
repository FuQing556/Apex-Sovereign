"""Bake the repeatable optical density and relief map used by the Marina night sky."""
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates


def cloud_field(size=1024):
    rng = np.random.default_rng(20607)
    y, x = np.mgrid[:size, :size]

    def octave(count):
        knots = rng.standard_normal((count, count))
        field = map_coordinates(knots, [y * count / size, x * count / size],
                                order=3, mode="grid-wrap")
        return field / field.std()

    def displace(field, dx, dy):
        return map_coordinates(field, [y + dy, x + dx], order=1, mode="grid-wrap")

    # Broad connected decks with turbulent, scalloped edges. All sampling wraps
    # so the horizon can rotate across the texture seam without a visible cut.
    dx = octave(5) * 12 + octave(15) * 4
    dy = octave(6) * 11 + octave(17) * 4
    banks = .46 * octave(4) + .39 * octave(9) + .19 * octave(20)
    billows = np.abs(octave(24) + .32 * octave(49))
    banks = displace(banks, dx, dy) - .14 * billows + .065 * octave(62) + .025 * octave(128)
    density = np.clip(.53 + .33 * banks, 0, 1)

    # Column thickness toward moonlight. The blue channel is a second weather
    # layer whose elongated plumes can drift independently at higher altitude.
    shadow = gaussian_filter(np.roll(density, (-11, 8), axis=(0, 1)), 8, mode="wrap")
    cirrus = gaussian_filter(octave(60), (3, 23), mode="wrap")
    cirrus = displace(cirrus, octave(6) * 24, octave(7) * 10)
    cirrus = np.clip(.47 + .18 * cirrus / cirrus.std() + .13 * octave(6), 0, 1)
    return np.uint8(np.stack((density, shadow, cirrus), axis=-1) * 255 + .5)


if __name__ == "__main__":
    target = Path(__file__).resolve().parents[2] / "Assets/_Project/Tracks/MarinaBay/Harbour cloud decks.png"
    Image.fromarray(cloud_field()).save(target, optimize=True)
