"""Reconstruct the rump surface from the ring of skin around the tail.

The tail is not a separate GLB node. Redistribute the surface triangles over
a smooth fitted patch rather than hiding vertices or cutting a hole.
"""

import numpy as np
from scipy.sparse import coo_matrix, diags
from scipy.sparse.linalg import spsolve


def remove_tail(v, indices):
    inv = 2**-0.5
    x, y, z = v[:, :3].T
    u = (y + z) * inv
    d = (y - z) * inv
    radius = np.hypot(x, u - 0.09)
    affected = (radius < 0.085) & (d > 0.485)
    ring = (radius > 0.075) & (radius < 0.116) & (d > 0.485)
    # Parameterize the patch in a tangent plane by harmonic interpolation.
    # Weld duplicate UV seam points for the solve only.
    triangles = indices.reshape(-1, 3)
    local = triangles[affected[triangles].any(axis=1)]
    keys, remap = np.unique(local, return_inverse=True)
    pts, inv_ids = np.unique(v[keys, :3], axis=0, return_inverse=True)
    cells = inv_ids[remap]
    edges = np.concatenate([cells[:, [0, 1]], cells[:, [1, 2]], cells[:, [2, 0]]])
    graph = coo_matrix(
        (np.ones(len(edges)), (edges[:, 0], edges[:, 1])), shape=(len(pts), len(pts))
    ).tocsr()
    graph = graph + graph.T
    laplace = diags(np.asarray(graph.sum(1)).ravel()) - graph
    uv = np.column_stack((pts[:, 0], (pts[:, 1] + pts[:, 2]) * inv))
    interior = (np.hypot(uv[:, 0], uv[:, 1] - 0.09) < 0.085) & (
        (pts[:, 1] - pts[:, 2]) * inv > 0.485
    )
    uv[interior] = spsolve(
        laplace[interior][:, interior].tocsc(),
        -laplace[interior][:, ~interior] @ uv[~interior],
    )
    pa, pb, pc = uv[cells[:, 0]], uv[cells[:, 1]], uv[cells[:, 2]]
    signed = (pb[:, 0] - pa[:, 0]) * (pc[:, 1] - pa[:, 1]) - (pb[:, 1] - pa[:, 1]) * (
        pc[:, 0] - pa[:, 0]
    )
    print(
        "faces",
        len(cells),
        "area range",
        signed.min(),
        signed.max(),
        "flips",
        (signed > 0).sum(),
    )
    if (signed >= 0).any():
        raise ValueError("修补面存在翻折")

    # Fit height on the measured ring of the rump. Heights, folds and tips
    # inside the patch are discarded completely.
    def basis(x, u):
        return np.column_stack(
            [
                np.ones_like(x),
                x,
                u,
                x * x,
                x * u,
                u * u,
                x**3,
                x * x * u,
                x * u * u,
                u**3,
            ]
        )

    coeff = np.linalg.lstsq(basis(x[ring], u[ring] - 0.09), d[ring], rcond=None)[0]

    tx, tu = uv[inv_ids].T
    h = basis(tx, tu - 0.09) @ coeff
    print("depth", d[affected].max(), h.max())
    eps = 1e-5
    dx = (basis(tx + eps, tu - 0.09) - basis(tx - eps, tu - 0.09)) @ coeff / (2 * eps)
    du = (basis(tx, tu - 0.09 + eps) - basis(tx, tu - 0.09 - eps)) @ coeff / (2 * eps)
    n = np.column_stack((-dx, (1 - du) * inv, (-1 - du) * inv))
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    a = np.clip((0.085 - np.hypot(tx, tu - 0.09)) / 0.017, 0, 1)
    a = a * a * (3 - 2 * a)
    h = h * a + d[keys] * (1 - a)
    v[keys, :3] = np.column_stack((tx, (tu + h) * inv, (tu - h) * inv))
    blended = n * a[:, None] + v[keys, 3:6] * (1 - a[:, None])
    v[keys, 3:6] = blended / np.linalg.norm(blended, axis=1, keepdims=True)
    return v
