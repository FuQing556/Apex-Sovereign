"""Shape the high cirque ridges without moving the road, valley floor or near slopes."""
import numpy as np


def _slope(xs, h):
    secant = np.diff(h, axis=0) / np.diff(xs)[:, None]
    slope = np.empty_like(h)
    slope[0], slope[-1] = secant[0], secant[-1]
    # A local extremum has a horizontal tangent. A harmonic slope between
    # neighbours retains saddles without an overshoot at a sharp crest.
    a, b = secant[:-1], secant[1:]
    slope[1:-1] = np.divide(2*a*b, a+b, out=np.zeros_like(a), where=a*b > 0)
    return slope


def _sample(xs, h, targets, slopes=None):
    i = np.clip(np.searchsorted(xs, targets, side="right")-1, 0, len(xs)-2)
    dx = (xs[i+1]-xs[i])[:, None]
    t = np.clip((targets-xs[i])[:, None]/dx, 0, 1)
    if slopes is None:
        return (1-t)*h[i]+t*h[i+1]
    return ((1+2*t)*(1-t)**2*h[i] + t*(1-t)**2*dx*slopes[i] +
            t*t*(3-2*t)*h[i+1] + t*t*(t-1)*dx*slopes[i+1])


def _finer(xs):
    coarse = np.diff(xs) >= 18.9
    return np.sort(np.r_[xs, (xs[:-1][coarse]+xs[1:][coarse])*.5])


def _smooth(low, high, values):
    t = np.clip((values-low)/(high-low), 0, 1)
    return t*t*(3-2*t)


def refine_crests(xs, ys, h):
    # Erosion softens the protruding edges of individual spurs. Sample at a
    # fixed distance in metres; the source grid changes spacing four times.
    rounded = h.copy()
    for knots, axis in ((xs, 0), (ys, 1)):
        a = rounded if axis == 0 else rounded.T
        a = .50*a + .25*(_sample(knots, a, knots-23) + _sample(knots, a, knots+23))
        rounded = a if axis == 0 else a.T
    xx, yy = _finer(xs), _finer(ys)
    dense = _sample(xs, rounded, xx, _slope(xs, rounded))
    dense = _sample(ys, dense.T, yy, _slope(ys, dense.T)).T
    # Keep exactly the original piecewise-triangular surface outside the
    # high-relief region, including diagonal edges in a refined tile.
    i = (np.searchsorted(xs, xx, side="right")-1).clip(0, len(xs)-2)[:, None]
    j = (np.searchsorted(ys, yy, side="right")-1).clip(0, len(ys)-2)[None, :]
    u = (xx[:, None]-xs[i])/(xs[i+1]-xs[i])
    v = (yy[None, :]-ys[j])/(ys[j+1]-ys[j])
    base = ((1-np.maximum(u,v))*h[i,j] + np.maximum(0,u-v)*h[i+1,j] +
            np.maximum(0,v-u)*h[i,j+1] + np.minimum(u,v)*h[i+1,j+1])
    dx = np.maximum(0, np.maximum(-152-xx, xx-304))[:, None]
    dy = np.maximum(0, np.abs(yy)-304)[None, :]
    weight = _smooth(58, 170, np.hypot(dx,dy)) * _smooth(105, 195, base)
    # Keep the crest and its lesser shoulders distinct. Interpolate the
    # measured peaks first, then take out only part of the exposure-profile
    # change; unconstrained smoothing merges the SE double summit from turn 193.
    crest = _sample(xs, h, xx, _slope(xs, h))
    crest = _sample(ys, crest.T, yy, _slope(ys, crest.T)).T
    weathered = crest + 0.44*(dense-crest)
    return xx, yy, base + weight*(weathered-base)
