"""Fit a smooth ellipsoid to the existing rear without changing topology or material."""

import numpy as np


def fade(start, end, value):
    t = np.clip((value - start) / (end - start), 0, 1)
    return t * t * (3 - 2 * t)


def round_back(v):
    pos = v[:, :3]
    x, y, z = pos.T
    # Blend only over the rear of the trunk. Feet stay articulated by the original rig.
    w = fade(-0.115, -0.245, z) * fade(0.122, 0.226, y)
    take = w > 0
    w = w[take, None]
    center = np.array([0.005, 0.336, -0.194])
    radii = np.array([0.270, 0.224, 0.2405713])
    ray = pos[take] - center
    cap = ray / np.linalg.norm(ray / radii, axis=1, keepdims=True)
    normal = cap / (radii * radii)
    normal /= np.linalg.norm(normal, axis=1, keepdims=True)
    pos[take] += w * (cap - ray)
    adjusted = v[take, 3:6] * (1 - w) + normal * w
    v[take, 3:6] = adjusted / np.linalg.norm(adjusted, axis=1, keepdims=True)
    return take


def shape(verts, tris):
    original = verts.copy()
    mask = round_back(verts)
    changed = tris[mask[tris].any(axis=1)]

    def norm(v):
        a, b, c = v[changed, :3].astype("float64").transpose(1, 0, 2)
        return np.cross(b - a, c - a)

    before, after = norm(original), norm(verts)
    flips = (before * after).sum(axis=1) <= 0
    print(
        "doro",
        "changed",
        mask.sum(),
        len(changed),
        "flips",
        flips.sum(),
        "bounds",
        verts[:, :3].min(axis=0),
        verts[:, :3].max(axis=0),
    )
    if flips.any():
        raise ValueError("A face reversed during shaping")
    # For the interior of the altered cap, weld UV seams by position and
    # verify that every undirected edge still has exactly two incident faces.
    cap = (verts[:, 2] < -0.22) & (verts[:, 1] > 0.157)
    touched = verts[tris[cap[tris].any(axis=1)], :3].reshape(-1, 3)
    pts, idx = np.unique(touched, axis=0, return_inverse=True)
    ids = idx.reshape(-1, 3)
    e = np.concatenate((ids[:, [0, 1]], ids[:, [1, 2]], ids[:, [2, 0]]))
    edges, c = np.unique(
        e.min(axis=1) * len(pts) + e.max(axis=1), return_counts=True
    )
    keep = (pts[:, 2] < -0.22) & (pts[:, 1] > 0.157)
    local = keep[edges // len(pts)] | keep[edges % len(pts)]
    if (c[local] != 2).any():
        raise ValueError("The cap has an open or non-manifold edge")
    print("interior edges with two incident faces", local.sum())
    if not np.isfinite(verts).all() or not np.array_equal(original[~mask], verts[~mask]):
        raise ValueError("Invalid vertices outside the revised area")
