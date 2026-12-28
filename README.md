## DISCLAIMER:
This forked repository uses AI generated code. I don't like using AI for coding purposes. Unfortunately, the original repository uses AI generated code as well, and it's like trying to read a story in hieroglyphics written by a 3 year old. One wrong move and all of a sudden everything breaks, because AI ain't exactly known for having the best structure when it comes to programming. So yes, I used Codex. I'm new to "vibe-coding", as I just do traditional programming, so don't expect anything fantastic. I'll try and keep things up-to-date, and hopefully I won't need to use Codex for future updates, but we'll see.

# SteamFrame Codec Swapper (Plus!!)

<img width="80%" height="80%" alt="20261104192742_1" src="https://github.com/user-attachments/assets/e05d2c64-16c6-4170-ac62-db10f414b47b" />


**Live H.264/HEVC switching up to 500 Mbps, NVENC tuning, stream monitor and in-VR HUD — with a separate experimental AV1/Main10 encoder lab.**

The normal tray-app path remains the conservative H.264 / stock HEVC switch. It provides:

- **Up to 500 Mbps** with the verified SteamVR bitrate patch (the unpatched driver's observed cap is 232 Mbps).
- **Live H.264 switching** and a return to stock HEVC without restarting SteamVR itself; the Frame stream reconnects.
- **Stream telemetry and an in-VR HUD** to inspect encoder and stream behaviour.

It sits in your Windows system tray. Exiting it restores the stock HEVC path.

> **Heads up:** this is an unofficial hobby tool, not made or supported by Valve. A SteamVR or Steam Link update can break it. That's why switching back to normal is always one click away.

## What you need

- Windows built-in **OpenSSH Client** (the app uses it to talk to your Frame)
- An NVIDIA graphics card
- SteamVR, set up to stream to your Steam Frame
- Your Steam Frame in **Developer Mode** with a user password set

## Install

1. **On the Frame:** turn on Developer Mode and set a user password (Developer → Set User Password).
2. **Download** `CodecSwapper.zip` from the [releases page](https://github.com/C0deMasterYT/SteamFrame-Codec-Swapper-Plus/releases) and unzip the **whole** zip somewhere. `CodecSwapper.exe` needs the `CodecLab` and `Native` folders beside it.
3. **Run `CodecSwapper.exe`.** The app is not signed, so Windows may warn: click *More info → Run anyway*.
4. **Follow the setup window.** The app shows the Frame's fingerprint to trust once, creates its own SSH key and asks for the Frame password once. The password goes to Windows Credential Manager only after the Frame accepts it; it is never written to a file.
5. **Right-click the tray icon → SteamVR driver → Install.** Required for H.264 and Encoder settings. (If you pick H.264 first, the app offers to install it. SteamVR is never restarted by the app.)
6. **Pick H.264** or stay on Default (HEVC) from the tray menu. Start SteamVR and put your headset on. The app never starts SteamVR itself; with SteamVR closed, your choice is remembered and applied when it starts.

To go back to normal, choose **Default (HEVC)** or exit the app.

## Going above 232 Mbps

SteamVR's own driver streams at most 232 Mbps by default, and its slider stops at 350. This app's slider goes up to 500, but anything above 232 only takes effect with the verified bitrate patch.

1. Close SteamVR.
2. Tray menu → **Bitrate limit patch → Install**. If access is denied for patching a driver in a protected folder, choose *Restart as administrator* once.
3. Set the bitrate you want. The app asks for the patch when you go above 350.

The patch keeps a verified backup of the original file. A SteamVR update overwrites the patch, so inspect and reinstall it after each update. The patch is hash-pinned to supported driver builds; it does not patch arbitrary versions.

## Experimental AV1 and 10-bit (Main10)

A separate native AV1 lab now lives in [`Native/AV1Lab`](Native/AV1Lab/README.md). It uses the NVIDIA Video Codec SDK 12.1 in an isolated backend, so the older SDK 11.1 H.264/HEVC hook remains untouched.

The direct NVENC backend supports **AV1 Main 8-bit and 10-bit encoding**, including P010 10-bit input surfaces. It includes a GPU capability query and local encode tests for both 8-bit and 10-bit paths. See the [AV1 lab guide](docs/av1-lab.md) for build and test commands.

**Important limitation:** the optional tray entry is a temporary **8-bit AV1 paired trial**, enabled only in packages built with `-IncludeExperimentalAV1` and the exact, fingerprint-validated Frame decoder module. It restarts SteamVR and uses a temporary Frame client/decoder override over the dedicated dongle. It is not general codec negotiation, it does not enable AV1 Main10 on the Frame, and it is not enabled in ordinary release packages by default. A successful NVENC encode on the PC does not prove the headset decoder, Frame client, Wi-Fi link or compositor can handle that stream. See [the paired-trial guide](Frame/AV1/README.md) before building or using it.

The existing verified SteamVR bitrate patch remains capped at **500 Mbps**. This branch does not raise it to 1 Gbps: the patch offsets are pinned to exact driver builds, and a 1 Gbps ceiling would need a separate driver patch plus AV1 level/tier, decoder, packet-throughput and sustained presentation validation. A higher slider value by itself would not increase actual delivered bitrate.

## Troubleshooting

| What you see | What to do |
|---|---|
| Windows warns about the app | It is unsigned. *More info → Run anyway*. |
| The app can't reach the Frame | Check the address (`frame` on Wi-Fi, `10.35.78.1` with the dongle), that Developer Mode is on and the password is set. Your codec choice is applied when the Frame comes back. |
| H.264 is refused | The Frame's client changed in a way the app does not recognise. Default (HEVC) keeps working; look for a new version on the Releases page. |
| After a SteamVR update H.264 or the high bitrate stops working | Install the SteamVR driver and the bitrate patch again, or choose Default (HEVC). |
| The streaming width does not affect H.264 | Expected: H.264 is limited to 1024 px width. HEVC can be set up to 2048 px. |
| AV1 capability query reports 10-bit unsupported | The installed NVIDIA driver/GPU does not advertise the required NVENC AV1 capability; the Main10 test will fail closed. |
| PC-side AV1 encodes but Frame playback fails | The PC backend test does not validate the Frame's AV1 decoder or client. Keep the stock HEVC path and do not install unverified headset binaries. |

Logs are in `%LOCALAPPDATA%\CodecSwapper` (tray menu → **Open logs folder**). Attach `tray.log` when you report an issue.

## Learn more

How it works, every setting, the benchmark, the VR panel and the build instructions are in the [technical guide](docs/technical-guide.md) and the [docs folder](docs/). The [AV1 lab guide](docs/av1-lab.md) documents the separate AV1/Main10 backend and its current boundaries.

## Credits

This project was **forked** from **[SteamFrame-Advanced-Options](https://github.com/elliotttate/SteamFrame-Advanced-Options)** by **[elliotttate](https://github.com/elliotttate)**, released under the MIT license. The original project provided the foundation this work started from: the SteamVR/Steam Link settings access, the bitrate patcher, the NVENC encoder probe, the streaming-health readers and the research notes under `docs/`.

After forking it was **heavily modified**: the tray app, the H.264 hook and Frame client patcher, the supervisor, the SteamVR driver, live H.264 ↔ HEVC switching with a kept session, the shared Frame debugger channel, dongle / Wi-Fi / multilink support, the encoder-option plumbing (including the HEVC overrides), the stream monitor changes and the in-VR HUD were built on top of it. The experimental AV1 lab is isolated from the original production hook. Bugs in this fork are not the original author's.

Third-party components keep their own licenses: MinHook/HDE and the NVIDIA Video Codec SDK headers under `Native/vendor`, and OpenVR's headers/API. The MIT license in [LICENSE](LICENSE) carries the original copyright notice.

## Contributing

Changes go through pull requests with user-facing release notes: see [CONTRIBUTING.md](CONTRIBUTING.md).
