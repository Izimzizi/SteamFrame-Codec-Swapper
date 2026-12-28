"""Build the isolated Frame AV1 candidate against extracted matching kernel headers.

Run this script ON THE FRAME. It compiles only; it never inserts, unloads,
installs, or changes boot configuration. The runtime root helper accepts only
the independently validated reference module fingerprint.
"""
import argparse
import hashlib
import json
import os
import pathlib
import subprocess
import sys
import time

RELEASE = "6.18.0-ge66bc2ca6f8c"
EXPECTED_SHA256 = "c83ea764512488af7e9c3a357d78c21a4f32d4d193c39de01bb075226d440339"

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("candidate", type=pathlib.Path, help="prepared out-of-tree module source directory")
parser.add_argument("--headers", type=pathlib.Path, required=True, help="extracted matching kernel build/headers directory")
parser.add_argument("--results", type=pathlib.Path, default=pathlib.Path("av1-build-results"))
parser.add_argument("--jobs", type=int, choices=range(1, 9), default=2)
args = parser.parse_args()

if os.uname().release != RELEASE:
    raise SystemExit("Refusing to build: Frame kernel release does not match the audited trial.")
candidate = args.candidate.resolve(strict=True)
headers = args.headers.resolve(strict=True)
if candidate == headers or not (candidate / "Makefile").is_file():
    raise SystemExit("Candidate source directory is invalid.")
if not (headers / "Makefile").is_file() or not (headers / "Module.symvers").is_file():
    raise SystemExit("Matching extracted kernel headers/Module.symvers are required.")
args.results.mkdir(parents=True, exist_ok=True)
module = candidate / "steam-frame-av1-lab.ko"
if module.exists():
    module.unlink()  # Never accept stale output after a failed build.
started = time.monotonic()
command = ["make", "-C", str(headers), "M=" + str(candidate), "-j" + str(args.jobs),
           "CONFIG_DEBUG_INFO_BTF_MODULES=", "modules"]
result = subprocess.run(command, capture_output=True, text=True, timeout=180)
log = result.stdout + result.stderr
(args.results / "build.log").write_text(log, encoding="utf-8")
record = {
    "kernel_release": os.uname().release,
    "headers": str(headers),
    "exit_code": result.returncode,
    "wall_seconds": round(time.monotonic() - started, 3),
    "loaded": False,
    "installed": False,
}
if result.returncode != 0 or not module.is_file():
    (args.results / "build.json").write_text(json.dumps(record, indent=2), encoding="utf-8")
    print(json.dumps(record, indent=2))
    raise SystemExit("Build failed. No old module output was accepted.")
digest = hashlib.sha256(module.read_bytes()).hexdigest()
info = subprocess.run(["modinfo", "-F", "vermagic", str(module)], capture_output=True, text=True, timeout=10)
record["module_sha256"] = digest
record["module_vermagic"] = info.stdout.strip()
record["expected_reference_sha256"] = EXPECTED_SHA256
record["reference_fingerprint_match"] = digest == EXPECTED_SHA256
record["vermagic_match"] = info.returncode == 0 and info.stdout.split()[0] == RELEASE
(args.results / "build.json").write_text(json.dumps(record, indent=2), encoding="utf-8")
print(json.dumps(record, indent=2))
if not record["vermagic_match"]:
    raise SystemExit("Module vermagic does not match the exact Frame kernel.")
if not record["reference_fingerprint_match"]:
    raise SystemExit("Module differs from the separately validated reference; do not load it or change the pin.");
print("Compile-only build verified. The module has NOT been loaded or installed.")
