# Experimental AV1 / Main10 lab

## Scope

The regular Codec Swapper path remains the conservative H.264 / stock HEVC implementation. The AV1 code lives in a separate native project under `Native/AV1Lab` and uses the NVIDIA Video Codec SDK 12.1 header. It is deliberately isolated from the production SDK 11.1 hook: do not merge AV1 codec GUIDs or newer encoder structures into that older hook by simply changing a codec check.

The lab provides two different AV1 paths:

- **Direct NVENC backend:** a D3D11 texture-in / AV1 bitstream-out API. It supports 8-bit and 10-bit AV1 Main encoding, 8-bit BGRA/NV12 input, and 10-bit P010 input. It queries the GPU's AV1 and 10-bit capabilities before initializing. This is the path to use when validating AV1 Main10 on the PC.
- **Legacy SteamVR bridge:** an experimental SDK 11.1-facing function-table adapter over NVENC 12.1. Its current paired-trial profile is AV1 Main 8-bit. It is not an enabled codec option in the tray app and does not establish end-to-end AV1 Main10 support on the Frame.

The direct backend's Main10 support is real encoder implementation, not just a profile label: the output AV1 configuration sets `pixelBitDepthMinus8=2`; for P010 input it also sets `inputPixelBitDepthMinus8=2` and registers the D3D11 texture as `NV_ENC_BUFFER_FORMAT_YUV420_10BIT`. The SDK's AV1 Main profile covers 8/10-bit output. The GPU is still queried at runtime; unsupported hardware fails closed.

## Build

Build on Windows x64 with Visual Studio C++ Build Tools, a Windows SDK, CMake (optional), and an NVIDIA driver exposing NVENC:

```powershell
.\Native\AV1Lab\build.ps1
```

The script writes binaries to `artifacts\AV1Lab\backend\`. It builds the AV1 capability query, direct backend, AV1 test programs, legacy bridge, legacy picture-layout test, and SDK ABI probes. It does not install a hook, modify SteamVR, or change headset files.

## Capability and Main10 checks

First query the actual GPU:

```powershell
.\artifacts\AV1Lab\backend\codec_caps.exe
```

The output reports AV1 maximum dimensions and the NVENC `10bit` capability result. A successful 10-bit capability query is required before the backend will initialize a 10-bit session.

The direct backend test renders a moving BGRA8 D3D11 texture and requests a 10-bit AV1 output bitstream:

```powershell
.\artifacts\AV1Lab\backend\backend_test.exe 1920 1080 600 file 10 100
```

The planar surface test separately exercises a real P010 input texture and 10-bit AV1 output:

```powershell
.\artifacts\AV1Lab\backend\surface_test.exe p010
```

The P010 test is intentionally a short unpaced encode test. It proves that the host can submit P010 surfaces to NVENC and receive AV1 packets; it does **not** prove Frame decoder compatibility, transport throughput, real-time 120 Hz pacing, or VR presentation. Inspect the emitted IVF sequence header and decode the output independently when validating a GPU/driver combination. The NV12 variant is `surface_test.exe nv12`.

`legacy_gpu_test.exe` checks the SDK 11.1-to-12.1 bridge's structure translation, resources, completion events, reconfiguration, and output on PC. It currently exercises the 8-bit paired-trial configuration; do not treat it as a Main10 headset test.

## Frame and live-stream status

A successful PC AV1 encode is only one piece of a live Steam Frame stream. SteamVR's VRLink caller, NVENC, the bitstream profile/level, the Frame client, the Frame's V4L2 decoder, capture format, and compositor must all agree. The current paired legacy bridge remains 8-bit, and this fork does not yet package the upstream experimental Frame kernel/client trial. Therefore:

- AV1 is **not** presented as a normal tray codec choice.
- Main10 encoding is available in the isolated PC backend, including P010 input/output tests.
- Live AV1 Main10 decode/capture/display on the Steam Frame is **not verified**.
- Do not install a custom Frame kernel module or patch a client binary based only on these PC tests. Any paired headset work needs exact-build checks, temporary rollback, and independent decoder/display validation.

## Bitrate ceiling

The existing SteamVR bitrate patch is hash-pinned to specific driver builds and raises its verified ceiling to 500 Mbps. The AV1 lab also validates codec level, dimensions, and peak/average budgets; those are separate from the Wi-Fi link's delivered throughput. This branch does not change the SteamVR patch to 1 Gbps or claim that the Frame can sustain 1 Gbps. Raising a numeric slider without a corresponding validated driver patch, AV1 level/tier, headset decoder budget, and real transport/presentation tests would only create a misleading setting.

## Safety and recovery

The AV1 backend can encode local D3D11 textures and write a local test bitstream without modifying SteamVR or the headset. The legacy bridge is experimental and should be tested on a disposable session. Do not run unknown prebuilt binaries as administrator. Keep the stock HEVC recovery path available and close SteamVR before any operation that changes the driver files.
