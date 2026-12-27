# SteamFrame Codec Swapper tray app

The regular tray app provides live H.264 / Default (HEVC) switching, bitrate control up to 500 Mbps, encoder options, stream monitoring and an in-VR HUD.

The separate AV1 and Main10 development backend is in [`Native/AV1Lab`](../Native/AV1Lab/README.md). It uses NVENC SDK 12.1 and is intentionally not loaded into the production SDK 11.1 H.264/HEVC helper. AV1 Main10 is available for direct PC-side NVENC tests, including P010 input, but a live AV1 Main10 Steam Frame path is not yet verified and AV1 is not a regular tray-menu option.

Full documentation — setup, the menu, the HUD, build and package steps, known limitations and credits — is in the [project README](../README.md). The [AV1 lab guide](../docs/av1-lab.md) covers the isolated AV1/Main10 test backend.

Quick reference:

- Build: `dotnet build CodecSwapper -c Release`
- Package (with `CodecLab`): `.\Package-CodecSwapper.ps1 -CodecLabSource <a CodecLab folder with runtime\\, Assets\\ and Backend\\>`
- Data folder: `%LOCALAPPDATA%\CodecSwapper`
