"""Prepare model conversion dependencies in this folder. Not used by the product."""

import base64
import hashlib
import io
import subprocess
import sys
import tarfile
import tempfile
from pathlib import Path
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parent
DEPS = ROOT / ".deps"
VERSION = "1.3.0"
DIGEST = "2oZqMAcEEiCtXWUjIGtZ71oPx1B0ZxYGTqIKsXB1wzWFhleNsCFxQuUJzgCV706bRcwPWtMGf1odmQvAcqKkIw=="


def install(folder):
    subprocess.run(
        [
            sys.executable,
            "-m",
            "pip",
            "install",
            "--disable-pip-version-check",
            "--no-cache-dir",
            "--only-binary=:all:",
            "--target",
            str(folder),
            "numpy==2.6.0",
            "scipy==1.18.1",
            "Pillow==13.0.0",
        ],
        check=True,
    )
    url = f"https://registry.npmjs.org/meshoptimizer/-/meshoptimizer-{VERSION}.tgz"
    with urlopen(url, timeout=45) as stream:
        bundle = stream.read()
    if hashlib.sha512(bundle).digest() != base64.b64decode(DIGEST):
        raise RuntimeError("meshoptimizer package checksum mismatch")
    with tarfile.open(fileobj=io.BytesIO(bundle), mode="r:gz") as archive:
        for name in ("package.json", "LICENSE.md", "meshopt_simplifier.js"):
            archive.extract("package/" + name, folder / "meshoptimizer", filter="data")


if __name__ == "__main__":
    if DEPS.exists():
        raise SystemExit("The .deps directory already exists. Reuse it with convert.py.")
    with tempfile.TemporaryDirectory(dir=ROOT) as tmp:
        folder = Path(tmp) / "deps"
        install(folder)
        folder.rename(DEPS)
