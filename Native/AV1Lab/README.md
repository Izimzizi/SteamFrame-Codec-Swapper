# Experimental AV1 / Main10 encoder lab

This is an isolated NVIDIA NVENC 12.1 backend. It does not replace or load into the production SDK 11.1 H.264/HEVC helper, and it is not exposed as a regular tray-menu codec.

## What is implemented

- AV1 Main encoding using the NVENC 12.1 API.
- 8-bit BGRA and NV12 input.
- 10-bit AV1 output from 8-bit input where the GPU advertises the required conversion capability.
- Native 10-bit P010 input to 10-bit AV1 output.
- Runtime AV1 dimensions and 10-bit capability checks; unsupported configurations fail closed.
- Low-delay P2 ULL configuration, no B-frames/lookahead/padding, keyframe control and bitrate reconfiguration.
- A separate SDK 11.1-facing SteamVR function-table bridge for the experimental 8-bit paired AV1 trial.

The 10-bit path is implemented in the direct backend: it sets the AV1 output bit depth and, for P010 input, the input bit depth independently. It also selects the matching NVENC input buffer format rather than treating a P010 surface as ordinary NV12.

## Build

From the repository root in Windows PowerShell:

```powershell
.\Native\AV1Lab\build.ps1
```

Requires Windows x64, Visual Studio C++ Build Tools, a Windows SDK, and an NVIDIA driver with NVENC. Output is written to `artifacts\AV1Lab\backend\`.

For the standalone CMake project:

```powershell
cmake -S Native/AV1Lab -B Native/AV1Lab/build
cmake --build Native/AV1Lab/build --config Release
ctest --test-dir Native/AV1Lab/build -C Release --output-on-failure
```

## Test the GPU capabilities

```powershell
.\artifacts\AV1Lab\backend\codec_caps.exe
```

The capability utility queries H.264, HEVC and AV1, including maximum dimensions and 10-bit encode support. The value is read from the active encoder/driver, not guessed from the GPU name.

## Test Main10

`backend_test.exe` renders a moving BGRA8 test texture and requests a 10-bit AV1 output bitstream:

```powershell
.\artifacts\AV1Lab\backend\backend_test.exe 1920 1080 600 file 10 100
```

`surface_test.exe` exercises planar NV12 or P010 input surfaces:

```powershell
.\artifacts\AV1Lab\backend\surface_test.exe p010
```

The P010 test submits genuine 10-bit input pixels and requests 10-bit AV1 output. It writes `surface-p010.ivf` and prints completion/error counts. The unpaced surface test is an encoder/API check; it is not a real-time 120 Hz result. Decode the generated clip independently to check the bitstream on your playback stack.

## Experimental SteamVR bridge

The legacy bridge translates the audited SDK 11.1 caller structures to NVENC 12.1 and uses a separate encoder session. It is intentionally isolated because the production helper uses different structure sizes and QP-map offsets. Its current configuration remains 8-bit AV1 Main. The bridge and local GPU tests do not make AV1 Main10 a supported live Frame stream.

The Frame-side decoder/client work is not automatically installed by this backend. Do not replace Frame kernel modules or client files based only on a successful PC encode. A real headset trial needs a matching Frame build, explicit rollback, exact decoder/client negotiation, 10-bit capture/format tests, and sustained stream/presentation validation.

## Known constraints

- The backend's average/peak budget and AV1 level are validated independently; the configured target is not a guaranteed delivered bitrate.
- The packed Steam Frame trial profile currently remains limited to the experimentally validated 8-bit route.
- The existing SteamVR patch is hash-pinned and still capped at 500 Mbps. No 1 Gbps patch is included.
- AV1 quality-map translation from the legacy HEVC foveation map remains provisional; it is not a calibrated quality equivalence.
- The direct P010/10-bit encoder path is not the same as end-to-end 10-bit Frame capture, decode, display or transport.

See [the AV1 lab guide](../../docs/av1-lab.md) for the exact scope and test commands.
