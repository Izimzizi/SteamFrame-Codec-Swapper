# Experimental paired AV1 trial (8-bit only)

This is a separate, temporary SteamVR/Frame trial. It does not replace the production H.264 hook and does not turn AV1 Main10 into a supported Frame codec.

## What the trial does

The paired controller stops the current SteamVR stream, confirms the exact Frame/kernel/client fingerprints, temporarily loads an isolated AV1-capable Iris decoder module, bind-mounts a separately generated AV1 FourCC client copy, starts SteamVR with the NVENC 12.1 AV1 adapter inside vrserver.exe, starts the direct Frame stream over the dedicated dongle, and verifies fresh encoder output plus an open AV1 decoder.

On close, error, service exit, or the bounded session limit, the root helper restores the stock Iris module, stock VRLink client, and saved SteamVR stream settings. The experimental module is never installed in /lib/modules; boot configuration and firmware files are not modified. The Frame root helper is fixed-action and receives the administrator password only through the SSH stdin pipe.

**The only live paired format here is 8-bit AV1 Main.** The direct PC encoder lab separately supports 10-bit output/P010 input, but the paired SDK 11.1 compatibility bridge remains 8-bit and the Frame decoder output path is not validated for Main10. Do not change the bridge to Main10 by merely changing its codec GUID.

## Hard compatibility gate

The current temporary decoder/client implementation is pinned to one audited Frame build:

- Kernel release: 6.18.0-ge66bc2ca6f8c
- Stock Iris module SHA256: 7a5647a009d60068965a476a887c2c73a51bedcec22727d71f010e9165d64a86
- Existing Frame VPU firmware SHA256: 7b829fc1c8ce7cca836d10e898b99c5bcbd86e22073b690147168c9d0a5de378
- Validated AV1 candidate module SHA256: c83ea764512488af7e9c3a357d78c21a4f32d4d193c39de01bb075226d440339
- Stock VRLink client SHA256: 31addef0c9553d3770b5570487699e96d70271d4073cd6c03b080fdee6ae2153

If any value differs, the trial refuses to proceed. Do not edit the pins to make a different Frame build pass. A new kernel, firmware, driver or client build needs a separate compatibility review, decoder validation and rollback test first.

## Prepare the Frame decoder candidate

Preparation/build tools are compile-only; they do not load or install the module.

1. From the repository root on the PC, fetch and record public upstream Iris sources:

    python Frame/AV1/fetch_upstream_iris.py --ref v7.0 --directory artifacts/AV1Lab/iris-upstream-pinned
    python Frame/AV1/prepare_iris_candidate.py artifacts/AV1Lab/iris-upstream-pinned artifacts/AV1Lab/iris-7.0-frame-candidate

2. Obtain the exact matching Frame kernel headers package from the Frame's configured Valve package repository. The tested package is linux-618-deckard-headers-6.18.0+ge66bc2ca6f8c-1-aarch64.pkg.tar.zst (SHA256 1be8af9b51c6d8ca33d03228d3c1045a423e2f8cd81989edc1641b38441f8810). Extract it on the Frame into a separate working directory. Keep its .config, Module.symvers, generated headers and build scripts together. Do not overwrite installed files.

3. Transfer the prepared source directory to the Frame using the trusted SteamOS Devkit SSH connection. Run the build script on the Frame against the extracted headers:

    python3 Frame/AV1/build_candidate.py /path/to/iris-7.0-frame-candidate --headers /path/to/extracted-headers/usr/lib/modules/6.18.0-ge66bc2ca6f8c/build

   The script checks the running kernel, deletes stale .ko output before building, records the log and SHA, and does not insert the module. It accepts only the validated reference fingerprint. If it reports a mismatch, stop; do not load it or edit root_session.py.

4. Copy the resulting steam-frame-av1-lab.ko back to artifacts/AV1Lab/Frame/. On the PC, package the corresponding source and provenance archive:

    python Frame/AV1/stage_decoder_source.py artifacts/AV1Lab/iris-7.0-frame-candidate artifacts/AV1Lab/Frame/decoder-source.zip

The generated candidate must be independently compared against the pinned reference before it is eligible for a live trial. A successful compile alone is not evidence the module can safely bind or decode.

## Build and package the PC companion

Run the normal Python runtime preparation, then package the opt-in AV1 companion:

    .\Tools\Prepare-CodecLab.ps1
    .\Package-CodecSwapper.ps1 -BuildBackend -IncludeExperimentalAV1

IncludeExperimentalAV1 requires both the pinned .ko file and decoder-source.zip in artifacts/AV1Lab/Frame/. The package builds the isolated PC AV1 DLL/controller and places all AV1 files under CodecLab/AV1; the legacy H.264 package and SteamVR driver remain separate.

## Run from the tray

The tray menu exposes Experimental AV1 (8-bit) only when the complete paired package is present. It starts with a conservative 100 Mbps budget at 120 Hz. The Frame connection must be the trusted dedicated dongle at 10.35.78.1; this companion does not use the 6 GHz router path. Keep Frame Wi-Fi enabled for the direct Steam Link stream.

Starting the trial closes/restarts SteamVR and reconnects the Frame. It temporarily changes the SteamVR stream settings (including the experimental single-link/direct-dongle settings) and restores the originals on exit. Enter the Frame administrator/sudo password when prompted; it is piped to the helper and is not stored. Use Restore HEVC now to end the trial early.

The trial is isolated from the old H.264 keep service. Do not start H.264 or the bitrate patch while the AV1 trial is active. If the service status becomes stale or the owner exits without a confirmed closed state, the tray refuses a second trial; inspect the Frame and confirm stock HEVC has returned before trying again.

## Limits

- The paired SteamVR bridge is AV1 Main 8-bit, not Main10.
- The trial ceiling is 200 Mbps; the reference target is 100 Mbps. It is not a 1 Gbps implementation.
- The live experiment requires the dedicated dongle and exact tested client/kernel/firmware combination.
- This is a temporary research mode, not general Steam Link codec negotiation. Other Frame clients, server/client builds and firmware paths are not covered.
- The PC encoder's NVENC performance test does not establish Frame decoder performance or end-to-end presentation quality.

The upstream research run documented a paired 120 Hz AV1 stream with no encoder errors and zero new compositor dropped frames during its recorded 615.86-second run, but also reported 73 timed-out compositor presentation events. That result is useful prior evidence, not a guarantee for this fork, your Frame build or your wireless environment.

See decoder-build.md, the upstream implementation notes at https://github.com/elliotttate/SteamFrame-Advanced-Options/blob/main/docs/av1-implementation-status.md, and the isolated PC backend documentation in Native/AV1Lab/README.md.
