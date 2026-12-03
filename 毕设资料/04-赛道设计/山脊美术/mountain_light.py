"""Bake the sun-facing horizon and diffuse sky visibility on the final terrain grid."""
import numpy as np


def bake_horizon(xs, ys, heights):
    # Nonuniform metre spacing: survey neighbouring slopes at real distances, not
    # a fixed count of mesh vertices. Keep out-of-bounds samples out of the horizon.
    def horizon(azimuth):
        slope = np.zeros_like(heights, dtype=np.float32)
        angle = np.deg2rad(azimuth)
        for length in (8, 14, 23, 36, 55, 81, 116, 162, 224, 310, 425,
                       570, 730, 900, 1110, 1350, 1620, 1900):
            x = xs + np.sin(angle) * length
            y = ys + np.cos(angle) * length
            ix = np.clip(np.searchsorted(xs, x)-1, 0, len(xs)-2)
            iy = np.clip(np.searchsorted(ys, y)-1, 0, len(ys)-2)
            u = np.clip((x-xs[ix])/(xs[ix+1]-xs[ix]), 0, 1)[:, None]
            v = np.clip((y-ys[iy])/(ys[iy+1]-ys[iy]), 0, 1)[None, :]
            a, b = ix[:, None], iy[None, :]
            floor = ((1-u)*(1-v)*heights[a,b] + u*(1-v)*heights[a+1,b]
                     + (1-u)*v*heights[a,b+1] + u*v*heights[a+1,b+1])
            inside = ((x >= xs[0]) & (x <= xs[-1]))[:, None] & ((y >= ys[0]) & (y <= ys[-1]))[None, :]
            np.maximum(slope, np.where(inside, (floor-heights-.6)/length, 0), out=slope)
        return slope / np.sqrt(1 + slope*slope)

    east = horizon(64)
    # Diffuse irradiance of a horizontal receiver above the local skyline for
    # each azimuth is cos(elevation)^2. Integrate eight sectors of the hemisphere.
    sky = np.ones_like(east)
    for direction in range(64, 424, 45):
        blocked = east if direction == 64 else horizon(direction)
        sky -= blocked*blocked/8
    return np.stack((east, np.clip(sky, 0, 1)), axis=-1)
