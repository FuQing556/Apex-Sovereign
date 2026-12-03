"""Stone and soil around the saddle pavilion. Plan coordinates (x,z) in Unity are (x,y) here.

rock_footprint(x,y,padding=0) is the occupied stone plan; use it to exclude roots.
pavilion_clearance(habitat,x,y,padding=0) is true on the inner bank clear of road,
pavilion and approach. shelf_surface(habitat,x,y) returns the exposed soil elevation.
All terrain elevations come from the triangulated surface used by the FBX bake.
"""

from math import ceil, cos, hypot, pi, sin
from random import Random

import numpy as np


ROCK_COLOURS = {
    "Pavilion folded schist": (0.28, 0.29, 0.28),
    "Pavilion fractured face": (0.16, 0.19, 0.20),
    "Pavilion weathered mica": (0.32, 0.24, 0.16),
    "Pavilion milky quartz": (0.54, 0.54, 0.49),
    "Pavilion humus": (0.16, 0.12, 0.080),
    "Pavilion gravel loam": (0.23, 0.20, 0.16),
}
SCHIST, SPLIT, MICA, QUARTZ, HUMUS, GRAVEL = ROCK_COLOURS

# Existing structure pivot and uphill direction, from SummitPlaces.hut. Use its
# real octagonal deck and stair extents instead of reserving a circle of empty turf.
HUT = (70.614145, -172.858482)
UP = (-0.23879715, -0.97106947)
TRAIL = (
    (72.65, -164.58),
    (72.80, -163.96),
    (72.95, -163.34),
    (72.83, -162.93),
    (72.28, -162.71),
    (71.35, -162.80),
    (69.57, -163.11),
    (68.46, -162.94),
    (67.35, -162.32),
    (66.66, -161.49),
    (65.96, -160.77),
    (65.53, -159.79),
    (65.03, -158.80),
)


def _trail_distance(x, y):
    if not (62 < x < 76 and -168 < y < -155):
        return float("inf")
    best = float("inf")
    for (ax, ay), (bx, by) in zip(TRAIL, TRAIL[1:]):
        dx, dy = bx - ax, by - ay
        t = max(0.0, min(1.0, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy)))
        best = min(best, hypot(x - ax - dx * t, y - ay - dy * t))
    return best


def pavilion_clearance(habitat, x, y, padding=0):
    if habitat.signed_distance(x, y) < 15.25 + padding:
        return False
    dx, dy = x - HUT[0], y - HUT[1]
    u, v = UP[1] * dx - UP[0] * dy, UP[0] * dx + UP[1] * dy
    if abs(u) < 4.8 + padding and abs(v) < 3.9 + padding:
        return False
    # The steps open to a curving approach which can also be seen from the car.
    if -9.20 - padding < v < -2.45 + padding:
        centre = 0.95 * sin(max(0.0, -v - 6.5) * 0.12)
        if abs(u - centre) < 1.95 + padding:
            return False
    return _trail_distance(x, y) > 0.37 + padding


def shelf_surface(habitat, x, y):
    return habitat.ground(x, y)


# Traces of dipping schist beds. Each plan point records the surveyed strike,
# half-width and the exposed lip to build on its downhill side. Terminations
# are buried. Negative heights mark a weathered gap between surviving ledges.
BEDS = (
    (
        (53.9, -112.8, 0.65, -0.30),
        (55.1, -118.8, 1.08, 0.46),
        (54.4, -123.3, 1.25, 0.63),
        (53.6, -127.1, 1.23, 0.24),
        (53.5, -128.1, 0.68, -0.27),
        (53.1, -129.0, 0.91, 0.27),
        (50.8, -133.3, 1.11, 0.68),
        (50.0, -137.4, 0.72, 0.38),
        (48.3, -140.7, 0.62, -0.37),
    ),
    (
        (57.4, -120.1, 0.48, -0.25),
        (57.2, -122.7, 0.68, 0.22),
        (56.6, -125.5, 0.78, 0.31),
        (57.0, -127.4, 0.72, 0.25),
        (55.7, -130.3, 0.42, -0.35),
    ),
    (
        (48.4, -139.4, 0.80, -0.32),
        (50.6, -143.8, 1.52, 0.55),
        (52.9, -146.2, 1.68, 0.86),
        (53.4, -147.2, 1.05, 0.24),
        (53.5, -147.9, 0.62, -0.23),
        (54.8, -149.5, 1.09, 0.28),
        (55.6, -151.8, 1.35, 0.58),
        (56.0, -154.4, 0.98, 0.35),
        (56.6, -158.7, 0.66, -0.45),
    ),
    (
        (56.7, -145.1, 0.26, -0.26),
        (57.9, -148.5, 0.73, 0.33),
        (59.0, -151.2, 0.79, 0.42),
        (59.4, -153.2, 0.67, 0.18),
        (59.0, -155.3, 0.33, -0.30),
    ),
    (
        (58.8, -168.4, 0.45, -0.25),
        (57.1, -172.4, 0.87, 0.42),
        (57.5, -174.9, 0.96, 0.49),
        (56.8, -177.6, 0.85, 0.40),
        (55.1, -181.4, 0.49, -0.32),
    ),
    (
        (76.0, -183.8, 0.43, -0.27),
        (79.4, -187.1, 0.92, 0.41),
        (82.1, -188.5, 0.83, 0.27),
        (83.7, -189.6, 0.55, -0.29),
    ),
)


# Small angular chips settle into only the two relatively flat run-outs.
def _talus():
    rng = Random(7819)
    for cx, cy, n, bearing in ((61.7, -134.5, 28, 1.34), (64.2, -146.6, 17, 0.96)):
        for i in range(n):
            u = rng.gauss(0.0, 1.5)
            v = rng.gauss(0.0, 0.57)
            x = cx + cos(bearing) * u - sin(bearing) * v
            y = cy + sin(bearing) * u + cos(bearing) * v
            length = 0.10 + 0.42 * rng.random() ** 2
            yield x, y, length, length * rng.uniform(0.30, 0.64), length * rng.uniform(
                0.14, 0.36
            ), bearing + rng.uniform(-0.57, 0.63), rng.randrange(65536)


def rock_footprint(x, y, padding=0):
    if not (44 - padding < x < 88 + padding and -194 - padding < y < -109 + padding):
        return False
    for trace in BEDS:
        for a, b in zip(trace, trace[1:]):
            dx, dy = b[0] - a[0], b[1] - a[1]
            t = max(0.0, min(1.0, ((x - a[0]) * dx + (y - a[1]) * dy) / (dx * dx + dy * dy)))
            if a[3] + t * (b[3] - a[3]) < 0.06:
                continue
            width = (a[2] + (b[2] - a[2]) * t) * 1.1 + padding
            if (x - a[0] - dx * t) ** 2 + (y - a[1] - dy * t) ** 2 < width * width:
                return True
    return False


def _emit(habitat, node, material, poly):
    if len(poly) < 3:
        return
    vertices = np.asarray(poly)
    normal = np.cross(vertices[1] - vertices[0], vertices[2] - vertices[0])
    if np.dot(normal, normal) < 1.0e-11:
        return
    habitat.add(node, material, vertices, [tuple(range(len(vertices)))])
    ax = np.abs(normal).argmax()
    projection = vertices[:, (1, 2) if ax == 0 else (0, 2) if ax == 1 else (0, 1)]
    habitat.uv.setdefault((node, material), []).extend(projection * 0.38)


def schist_bed(habitat, trace, group, node):
    rng = Random(19455 + group)
    sections = []
    controls = np.asarray(trace)
    for a, b in zip(controls, controls[1:]):
        length = np.linalg.norm(b[:2] - a[:2])
        count = max(1, round(length / rng.uniform(1.4, 2.05)))
        for i in range(count):
            t = i / count
            local = a + (b - a) * t
            if i:
                local[:2] += rng.uniform(-0.085, 0.085)
                local[2] *= rng.uniform(0.87, 1.11)
                local[3] *= rng.uniform(0.85, 1.07)
            sections.append(local)
    sections.append(controls[-1])
    ribs = []
    for i, (x, y, width, rise) in enumerate(sections):
        prev = sections[max(0, i - 1)]
        nxt = sections[min(len(sections) - 1, i + 1)]
        axis = nxt[:2] - prev[:2]
        axis /= np.linalg.norm(axis)
        cross = np.array((-axis[1], axis[0]))
        centre = np.array((x, y))

        def point(off):
            return centre + off * width * cross

        if habitat.ground(*point(0.7)) > habitat.ground(*point(-0.7)):
            cross = -cross
        # Every section goes from the buried uphill bed, over its dipping
        # upper surface, around its chipped lip and through the undercut.
        # Both ends and weathered gaps pass wholly under the actual triangles.
        g = habitat.ground(x, y)
        exposure = min(1.0, max(0.0, rise / 0.24))
        plane_rise = rise + rng.uniform(-0.036, 0.034)
        dip = rng.uniform(0.31, 0.43)
        profile = []
        setbacks = (-1.02, -0.27, 0.47, 0.70, 0.63, 0.87)
        for k, off in enumerate(setbacks):
            ox, oy = point(off)
            native = habitat.ground(ox, oy)
            if k == 0 or k == 5:
                height = native - 0.22
            else:
                face = (0.0, 0.0, 0.03, -0.12, -0.61, 0.0)[k]
                cap = g + plane_rise - dip * off * width + face * width
                height = min(native - 0.16 + exposure * (max(0.0, cap - native) + 0.17), cap)
            profile.append(np.array((ox, oy, height)))
        ribs.append(profile)
    for i, (a, b) in enumerate(zip(ribs, ribs[1:])):
        # The top winding must remain upward when the downhill side turns.
        left = np.cross(b[2] - a[2], a[3] - a[2])[2] < 0

        def triangle(mat, p0, p1, p2):
            _emit(habitat, node, mat, [p0, p2, p1] if left else [p0, p1, p2])

        for j in range(5):
            p, q, r, s = a[j], b[j], b[j + 1], a[j + 1]
            mat = SPLIT if j == 4 else SCHIST
            if j == 3 and group == 2 and i in (4, 5):
                # One interrupted, tapered inclusion on the exposed cleavage
                # face. The surrounding beds have no pale rings.
                lo = 0.51
                hi = 0.545
                l0 = p + (s - p) * lo
                l1 = q + (r - q) * lo
                h0 = p + (s - p) * (hi if i == 5 else lo)
                h1 = q + (r - q) * (hi if i == 4 else lo)
                triangle(mat, p, q, l1)
                triangle(mat, p, l1, l0)
                triangle(QUARTZ, l0, l1, h1)
                triangle(QUARTZ, l0, h1, h0)
                triangle(mat, h0, h1, r)
                triangle(mat, h0, r, s)
            else:
                triangle(mat, p, q, r)
                triangle(mat, p, r, s)


def talus_chip(habitat, node, x, y, length, width, height, angle, seed):
    slope = hypot(
        (habitat.ground(x + 0.5, y) - habitat.ground(x - 0.5, y)),
        (habitat.ground(x, y + 0.5) - habitat.ground(x, y - 0.5)),
    )
    if slope > 0.92:
        return False
    rng = Random(seed)
    axis = np.array((cos(angle), sin(angle)))
    side = np.array((-axis[1], axis[0]))
    centre = np.array((x, y))
    corners = (
        (-1.0, -0.10),
        (-0.67, -0.79),
        (0.56, -0.66),
        (1.0, 0.16),
        (0.38, 0.83),
        (-0.58, 0.61),
    )
    top = []
    bottom = []
    for u, v in corners:
        xy = centre + axis * (u * length) + side * (v * width)
        g = habitat.ground(*xy)
        profile = height * (0.25 + 0.58 * v + 0.26 * u + rng.uniform(-0.07, 0.07))
        top.append(np.array((*xy, g + profile)))
        bottom.append(np.array((*xy, g - 0.06)))
    ridge = centre - 0.22 * length * axis
    peak = np.array((*ridge, habitat.ground(*ridge) + height))
    for i in range(len(top)):
        j = (i + 1) % len(top)
        _emit(habitat, node, SCHIST, [top[i], top[j], peak])
        _emit(habitat, node, SPLIT, [bottom[j], top[j], top[i], bottom[i]])
    return True


def _trail(habitat):
    from summit_places import SummitPlaces

    site = SummitPlaces(habitat.road[:, (0, 2, 1)]).hut
    toe = -8.72
    tread = site.h + 0.43 - 11 * 0.16
    target = site.xyz(0, toe - 1.34, 0)
    landing = habitat.ground(*target[:2]) + 0.026
    count = max(1, round((tread - landing) / 0.17) - 1)
    # The last built step is above the triangulated bank. These irregular
    # stones seat into the bank and split the drop into walking-scale risers.
    node = "Pavilion slope - weathered footpath"
    step_length = 1.34 / count
    for i in range(count):
        rear = toe - i * step_length + 0.026
        front = rear - step_length - 0.05
        z = tread + (landing - tread) * (i + 1) / (count + 1)
        w = 1.03 - 0.11 * i / count
        rim = (
            (-w * 0.90, front),
            (-w, front + 0.08),
            (-w * 0.99, rear - 0.06),
            (-w * 0.85, rear),
            (0.88 * w, rear),
            (0.98 * w, rear - 0.07),
            (w, front + 0.09),
            (0.83 * w, front - 0.018),
        )
        top = []
        bottom = []
        for u, v in rim:
            x, y, _ = site.xyz(u, v, 0)
            top.append((x, y, z + 0.014 * u))
            bottom.append((x, y, min(habitat.ground(x, y) - 0.09, z - 0.17)))
        # Local site XY has positive winding, so reverse this clockwise loop.
        _emit(habitat, node, SCHIST, list(reversed(top)))
        for j in range(len(rim)):
            k = (j + 1) % len(rim)
            _emit(habitat, node, SPLIT, [top[j], top[k], bottom[k], bottom[j]])

    # The walked tread follows a contour around the rock head. Most of its
    # surface sits only 2–4 cm above original ground; edges feather below it.
    controls = np.asarray(TRAIL)
    sections = []
    for i, (a, b) in enumerate(zip(controls, controls[1:])):
        prev = controls[max(0, i - 1)]
        following = controls[min(i + 2, len(controls) - 1)]
        steps = max(2, ceil(np.linalg.norm(b - a) / 0.22))
        for j in range(steps):
            t = j / steps
            pt = 0.5 * (
                (2 * a)
                + (b - prev) * t
                + (2 * prev - 5 * a + 4 * b - following) * t * t
                + (-prev + 3 * a - 3 * b + following) * t**3
            )
            sections.append(pt)
    sections.append(controls[-1])
    walked = 0.0
    rows = []
    normalised = (-1.0, -0.73, -0.47, -0.16, 0.14, 0.42, 0.71, 1.0)
    for i, p in enumerate(sections):
        if i:
            walked += np.linalg.norm(p - sections[i - 1])
        tangent = sections[min(i + 1, len(sections) - 1)] - sections[max(0, i - 1)]
        cross = np.array((-tangent[1], tangent[0])) / np.linalg.norm(tangent)
        # A broad disturbed margin near the final step narrows into several
        # interrupted patches amongst living turf. A little of the actual
        # native relief shows through both edges and into the centre.
        taper = min(1.0, max(0.0, (len(sections) - 1 - i) / 17.0))
        centre = 0.085 * sin(1.74 * walked) - 0.034 * cos(5.73 * walked)
        row = []
        for k, q in enumerate(normalised):
            jitter = 0.052 * sin(walked * 6.41 + 2.11 * k) + 0.036 * cos(7.34 * walked - 1.43 * k)
            offset = centre + 0.73 * q + jitter
            xy = p + cross * offset
            coverage = (
                0.63
                - 0.74 * abs(q) ** 1.22
                + 0.17 * sin(2.94 * walked + 5.53 * q)
                + 0.11 * cos(4.6 * walked - 6.14 * q)
                + 0.09 * sin(7.3 * walked + 7.4 * q)
            )
            coverage -= 0.58 * max(0.0, 1.0 - abs(walked - 3.1) / 0.39)
            coverage -= 0.55 * max(0.0, 1.0 - abs(walked - 6.8) / 0.52)
            coverage -= 0.47 * max(0.0, 1.0 - abs(walked - 9.2) / 0.53)
            coverage = coverage * taper - (1.0 - taper) * 0.66
            # Generous negative margin fully buries unwalked patches. Exposed
            # soil peaks only two centimetres above the triangle being worn.
            lift = max(-0.066, min(0.023, coverage * 0.104 - 0.018))
            row.append(np.array((*xy, habitat.ground(*xy) + lift)))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for k in range(len(a) - 1):
            for triangle in ([a[k], b[k], b[k + 1]], [a[k], b[k + 1], a[k + 1]]):
                if all(p[2] - habitat.ground(*p[:2]) < -0.008 for p in triangle):
                    continue
                _emit(habitat, node, GRAVEL, triangle)
    return walked, count


def build_pavilion_rocks(habitat):
    """Append the foreground mesh batches and per-vertex UVs to RidgeEcology."""
    for group, trace in enumerate(BEDS):
        schist_bed(habitat, trace, group, "Pavilion slope - schist exposures")
    chips = sum(talus_chip(habitat, "Pavilion slope - talus foot", *chip) for chip in _talus()
                if pavilion_clearance(habitat, chip[0], chip[1], chip[2]*.70))
    counts = {"schist beds": len(BEDS), "talus chips": chips}
    walked, treads = _trail(habitat)
    counts["footpath metres"] = round(float(walked), 2)
    counts["approach treads"] = treads
    return counts
