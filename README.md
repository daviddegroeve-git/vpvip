# VPVIP

A lightweight, customizable Windows video player built with WPF and LibVLC — created to be owned, tailored, and improved by the people who use it.

> **Current Version:** `1.2.2` · **Platform:** Windows (WPF / .NET) · **License:** [MIT](LICENSE)

---

## Why VPVIP?

VPVIP started as a personal project for anyone who wants a clean, fast video player that stays out of the way and can be updated or customized directly by its users. Instead of waiting for someone else to add or remove a feature, the full source code is open here — fork it, tweak it, and make it yours.

## Features

- **Powered by LibVLC** — plays virtually any video or audio format out of the box via `LibVLCSharp.WPF` and `VideoLAN.LibVLC.Windows`.
- **Playlist management** — built-in playlist panel with visibility state support.
- **Fullscreen overlay** — clean playback controls while in fullscreen mode.
- **Resume playback** — remembers where you left off and prompts to resume.
- **Subtitle search** — integrated subtitle search window.
- **Customizable keyboard shortcuts** — flexible keyboard mapping for fast navigation.
- **First-run wizard & settings** — straightforward setup and configuration windows.

## Download & Install

Grab the latest Windows installer (`.exe`) from the [Releases](https://github.com/daviddegroeve-git/vpvip/releases) page.

> **Note:** Because the installer is currently unsigned, Windows SmartScreen may show an "Unknown publisher" warning. Click **More info → Run anyway** if you trust the download, and verify the SHA-256 checksum listed in the release notes.

More details and project notes will also be available at `software.davidgroeve.com`.

## Build from Source

### Prerequisites
- Windows
- [.NET SDK](https://dotnet.microsoft.com/download) compatible with `net11.0-windows`
- (Optional) [Inno Setup](https://jrsoftware.org/isinfo.php) to build the installer from `installer/VPVIP.iss`

### Commands

```powershell
# Restore and build
dotnet build VPVIP.slnx -c Release

# Run the app
dotnet run --project src/VPVIP/VPVIP.csproj

# Run tests
dotnet test VPVIP.slnx
```

## Contributing

Anyone who wants to customize, fix bugs, or improve VPVIP is very welcome!

1. Fork the repository
2. Create a feature branch (`git checkout -b feature/my-change`)
3. Commit your changes (`git commit -m "Add my change"`)
4. Push to your branch and open a Pull Request

Bug reports and feature ideas are also welcome via [GitHub Issues](https://github.com/daviddegroeve-git/vpvip/issues).

## License

This project is licensed under the [MIT License](LICENSE) — © 2026 David De Groeve.
