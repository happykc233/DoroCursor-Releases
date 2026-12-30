"""Generate the two release meshes from the original, externally supplied GLBs."""

import argparse
import hashlib
import io
import json
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
INPUTS = {
    "doro": "c42852e3613e1fd0b6d099eecdc34d04bdc33d92bd928542089b36749f1e1b56",
    "orange": "8fbb46b583da766dbdecd45e322cea5fb992c7d100a284960718ad8f91d4fa19",
}
OUTPUTS = {
    "doro": "4231a8517c2d67ffd65e52a5c83034d9a272b3ef6ad05857eaf588f0e911e642",
    "orange": "fbc996412f48c5c19c23b02a3d48b7edc9f5b6ca865d9df180174539d87830a4",
}


def load(name, source):
    import numpy as np

    # Layout, cut lines, rig weights and texture orientation depend on these scans.
    raw = source.read_bytes()
    if hashlib.sha256(raw).hexdigest() != INPUTS[name]:
        raise ValueError(f"Unexpected {name} GLB. This converter requires the original mesh.")
    n = struct.unpack_from("<I", raw, 12)[0]
    gltf = json.loads(raw[20 : 20 + n])

    def view(i):
        b = gltf["bufferViews"][i]
        pos = b["byteOffset"] + 28 + n
        return memoryview(raw)[pos : pos + b["byteLength"]]

    t = np.frombuffer(view(0), "<u4")
    p = np.frombuffer(view(1), "<f4").reshape(-1, 3)
    uv = np.frombuffer(view(2), "<f4").reshape(-1, 2)
    norm = np.frombuffer(view(3), "<f4").reshape(-1, 3)
    return np.column_stack((p, norm, uv)), t, bytes(view(4))


def smooth(a, b, x):
    s = ((x - a) / (b - a)).clip(0, 1)
    return s * s * (3 - 2 * s)


def align(v):
    import numpy as np

    x, y, z = v[:, :3].copy().T
    a = np.deg2rad(23.5)
    # Body frame around the four feet
    bx = (x + 0.003) * np.cos(a) + (z + 0.110) * np.sin(a)
    bz = (z + 0.110) * np.cos(a) - (x + 0.003) * np.sin(a)
    headness = smooth(0.235, 0.50, y + 0.26 * (bz - 0.18)) * smooth(
        -0.39, -0.03, bz + 0.70 * (y - 0.65)
    )
    # Correct the scan's already twisted neck. Align mouth and paws towards +Z.
    b = np.deg2rad(-35) * headness
    dx = bx + 0.04
    dz = bz - 0.235
    v[:, 0] = dx * np.cos(b) + dz * np.sin(b) - 0.04 + 0.036 * headness
    v[:, 2] = dz * np.cos(b) - dx * np.sin(b) + 0.235
    nx, ny, nz = v[:, 3:6].copy().T
    v[:, 3] = nx * np.cos(a + b) + nz * np.sin(a + b)
    v[:, 5] = nz * np.cos(a + b) - nx * np.sin(a + b)
    return v


def encode(v, t, texture):
    return b"".join((
        struct.pack("<III", len(v), len(t), len(texture)),
        v.astype("<f4", copy=False).tobytes(),
        t.astype("<u4", copy=False).tobytes(),
        texture,
    ))


def process(name, source, faces, size, simplifier, tmp):
    import numpy as np
    from PIL import Image
    from round_back import shape
    from tail import remove_tail

    v, t, texture = load(name, source)
    if name == "doro":
        align(v)
        remove_tail(v, t)
    else:
        v[:, [0, 2]] -= (v[:, [0, 2]].min(axis=0) + v[:, [0, 2]].max(axis=0)) * 0.5
    full = tmp / f"{name}.bin"
    smaller = tmp / f"{name}-indices.bin"
    full.write_bytes(encode(v, t, b""))
    subprocess.run(
        ["node", ROOT / "reduce.mjs", simplifier, name, full, str(faces), smaller],
        check=True,
    )
    reduced = np.fromfile(smaller, "<u4")
    if len(reduced) != faces * 3 or reduced.max() >= len(v):
        raise ValueError("Unexpected reduced mesh topology")
    ids, new_t = np.unique(reduced, return_inverse=True)
    vertices = v[ids]
    if name == "doro":
        shape(vertices, new_t.reshape(-1, 3))
    with Image.open(io.BytesIO(texture)) as original:
        img = original.resize((size, size), Image.Resampling.LANCZOS)
    buffer = io.BytesIO()
    img.save(buffer, format="JPEG", quality=95, subsampling=0, optimize=True)
    data = encode(vertices, new_t, buffer.getvalue())
    digest = hashlib.sha256(data).hexdigest()
    print(f"{digest}  {name}.bin ({len(ids)} vertices, {faces} faces)")
    if digest != OUTPUTS[name]:
        raise ValueError(f"The {name} result differs from the checked release asset")
    return data


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--doro", type=Path, required=True, help="original Doro GLB")
    parser.add_argument("--orange", type=Path, required=True, help="original orange GLB")
    parser.add_argument("--output", type=Path, required=True, help="new directory")
    parser.add_argument("--deps", type=Path, default=ROOT / ".deps", help="prepared dependency directory")
    args = parser.parse_args()
    if args.output.exists():
        parser.error("The output directory must not exist")
    deps = args.deps.resolve()
    simplifier = deps / "meshoptimizer" / "package" / "meshopt_simplifier.js"
    if not simplifier.is_file():
        parser.error("Run prepare.py first or pass --deps")
    sys.path.insert(0, str(deps))
    with tempfile.TemporaryDirectory(dir=args.output.resolve().parent) as directory:
        tmp = Path(directory)
        doro = process("doro", args.doro, 39000, 1536, simplifier, tmp)
        orange = process("orange", args.orange, 8000, 768, simplifier, tmp)
    args.output.mkdir()
    for name, data in (("doro", doro), ("orange", orange)):
        with (args.output / f"{name}.bin").open("xb") as output:
            output.write(data)


if __name__ == "__main__":
    main()
