"""Bake four evolving density fields for the real-time tyre aerosol material."""
from pathlib import Path
import numpy as np
from PIL import Image

SIZE = 128
FRAMES = 8
axis = np.linspace(-1, 1, SIZE, dtype=np.float32)
x, y = np.meshgrid(axis, axis[::-1])
atlas = np.zeros((4 * SIZE, FRAMES * SIZE, 3), dtype=np.uint8)
for variant in range(4):
    rng = np.random.default_rng(1469 + variant)
    # Correlated, advected noise across time. Integrate density through the volume
    # instead of generating independent images which would flicker when interpolated.
    noise = rng.random((32, 32, 32), dtype=np.float32)

    def field(px, py, pz):
        ix, iy, iz = (np.floor(v).astype(np.int32) for v in (px, py, pz))
        fx, fy, fz = px - ix, py - iy, pz - iz
        fx, fy, fz = (v * v * (3 - 2 * v) for v in (fx, fy, fz))
        value = np.zeros_like(x)
        for k, wz in enumerate((1 - fz, fz)):
            for j, wy in enumerate((1 - fy, fy)):
                for i, wx in enumerate((1 - fx, fx)):
                    value += noise[(iz+k)%32, (iy+j)%32, (ix+i)%32] * wx * wy * wz
        return value

    for frame in range(FRAMES):
        age = frame / (FRAMES - 1)
        column = np.zeros_like(x)
        for z in np.linspace(-.9, .9, 20):
            radius = x*x + y*y + z*z
            spin = (1.1 + variant*.15)*age*np.exp(-radius*2.5)
            u = x*np.cos(spin) - y*np.sin(spin)
            v = x*np.sin(spin) + y*np.cos(spin)
            a = field(5+2.7*u, 6+2.7*v-age*.5, 4+2.7*z+age*.3)
            b = field(9+6*u+.7*a, 4+6*v, 12+6*z+age*.45)
            c = field(8+12*u, 15+12*v, 9+12*z-age*.5)
            boundary = .70 - radius + .76*(a-.5) + .32*(b-.5)
            column += np.clip(boundary*3.3, 0, 1)**1.8 * (.23+.77*b) * (.64+.36*c)
        density = 1-np.exp(-column*.16)
        # Keep the tile perimeter empty at all ages to avoid a visible sprite boundary.
        density *= np.clip((1-np.maximum(np.abs(x), np.abs(y)))*12, 0, 1)
        dy, dx = np.gradient(density)
        relief = np.clip(.52 - 4*dy - 1.8*dx, 0, 1)
        tile = np.stack([density, relief, np.zeros_like(density)], axis=-1)
        top, left = (3-variant)*SIZE, frame*SIZE
        atlas[top:top+SIZE, left:left+SIZE] = np.rint(tile*255).astype(np.uint8)

root = Path(__file__).resolve().parents[2]
Image.fromarray(atlas).save(root/"Assets/_Project/Vehicles/Tyre aerosol density.png", optimize=True)
