"""Package the corresponding GPL source and provenance for a built Frame AV1 candidate.

This script does not build, load, install, or transfer a kernel module.
"""
import argparse
import hashlib
import pathlib
import zipfile

EXPECTED = "c83ea764512488af7e9c3a357d78c21a4f32d4d193c39de01bb075226d440339"
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("candidate", type=pathlib.Path)
parser.add_argument("output", type=pathlib.Path)
parser.add_argument("--tools", type=pathlib.Path, default=pathlib.Path(__file__).resolve().parent)
args = parser.parse_args()
candidate = args.candidate.resolve(strict=True)
tools = args.tools.resolve(strict=True)
required = ("Makefile", "provenance.json", "frame-port.patch", "frame_av1_compat.h",
            "frame_firmware_no_tz.c", "frame_firmware_no_tz.h", "v4l2-mem2mem.c")
for name in required:
    if not (candidate / name).is_file():
        raise SystemExit("Decoder source is incomplete: " + name)
module = candidate / "steam-frame-av1-lab.ko"
if not module.is_file():
    raise SystemExit("Compiled candidate module is missing.")
digest = hashlib.sha256(module.read_bytes()).hexdigest()
if digest != EXPECTED:
    raise SystemExit("Candidate fingerprint is not the independently validated reference; no archive written.")
args.output.parent.mkdir(parents=True, exist_ok=True)
if args.output.exists():
    raise SystemExit("Refusing to overwrite an existing source archive.")
with zipfile.ZipFile(args.output, "x", compression=zipfile.ZIP_DEFLATED) as archive:
    for path in sorted(candidate.iterdir()):
        if path.is_file() and (path.suffix in (".c", ".h") or path.name in
                               ("Makefile", "Kbuild", "Kconfig", "provenance.json", "frame-port.patch")):
            archive.write(path, path.name)
    for source_name, archive_name in (("GPL-2.0-only.txt", "COPYING"),
                                      ("decoder-build.md", "BUILDING.md"),
                                      ("fetch_upstream_iris.py", "tools/fetch_upstream_iris.py"),
                                      ("prepare_iris_candidate.py", "tools/prepare_iris_candidate.py"),
                                      ("frame_av1_compat.h", "tools/frame_av1_compat.h"),
                                      ("frame_firmware_no_tz.c", "tools/frame_firmware_no_tz.c"),
                                      ("frame_firmware_no_tz.h", "tools/frame_firmware_no_tz.h")):
        path = tools / source_name
        if not path.is_file():
            raise SystemExit("Missing source/license file: " + str(path))
        archive.write(path, archive_name)
print("Source archive created:", args.output)
print("Module SHA256:", digest)
