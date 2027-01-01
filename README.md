# Edit Customizer

[![Release](https://img.shields.io/github/v/release/kreaton/EditCustomizer)](https://github.com/kreaton/EditCustomizer/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
![Windows](https://img.shields.io/badge/platform-Windows-lightgrey)
![.NET 10](https://img.shields.io/badge/.NET-10-lightgrey)
![WPF](https://img.shields.io/badge/UI-WPF-lightgrey)
[![GitHub stars](https://img.shields.io/github/stars/kreaton/EditCustomizer?style=flat&logo=github&color=yellow)](https://github.com/kreaton/EditCustomizer/stargazers)

⭐ If Edit Customizer earns a place on your machine, [star it on GitHub](https://github.com/kreaton/EditCustomizer). It's free, made by one developer, and stars are how other people find it. I'd also be grateful if you <a href="https://www.buymeacoffee.com/phejndorf"><img src="https://img.shields.io/badge/buy%20me%20a%20coffee-FFDD00?style=flat&logo=buymeacoffee&logoColor=black" alt="buy me a coffee ☕" align="top"></a> to show your appreciation.

⬇️ **[Download the installer](https://github.com/kreaton/EditCustomizer/releases/latest/download/EditCustomizer-win-Setup.exe)** · [How to install](#install)

![The Edit Customizer window with a default program and two programs for certain file types](images/screenshot.png)

**Opens your own programs instead of Windows Notepad: one default program, and others for the file types you choose.**

When something on the PC starts Notepad, Windows starts Edit Customizer's launcher instead. It looks at the file, picks the program and starts it.

## Install

**[Download the installer](https://github.com/kreaton/EditCustomizer/releases/latest/download/EditCustomizer-win-Setup.exe)** and run it. If your PC doesn't have the .NET 10 Desktop Runtime yet, the installer adds it.

The installer isn't code-signed and not many people have downloaded it yet, so expect warnings along the way.

The [illustrated install guide](https://kreaton.github.io/WindowsApps/#install) shows each step, and also covers [other blockers](https://kreaton.github.io/WindowsApps/#blocked) such as Smart App Control, antivirus and work PCs.

**You only need to install it once: the app updates itself.** It checks for a newer version each time it starts, downloads it in the background and installs it when you close the app.

## Use

1. Choose the default program, or keep Windows Notepad.
2. Add programs for certain file types, such as `md` or `json, csv`. Pick them from the list of installed programs, or use **Browse…** for one that isn't in the Start menu. The longest match wins: `d.ts` before `ts`.
3. Click **Turn on**. Windows asks for administrator rights.

Changes are saved at once and used from the next time Notepad is started. **Try it** shows which program a file name leads to.

- **Extra arguments** go before the file. Write `{file}` to put the file somewhere else; quotes are added for you.
- **If a program is gone**, the default program opens the file, and if that is gone too, Windows Notepad does.
- **Printing** (`notepad /p`) always goes to Windows Notepad.
- **Turn off** gives Notepad back to the program that replaced it before, or to Windows.

Only programs that start Notepad are affected. What opens when you double-click a file is still decided by Windows' default apps.

## Programs running as administrator

These use a copy of the rules in `C:\Program Files\Edit Customizer`, which ordinary programs can't change. After a change the app shows **Update** to renew that copy.

## Where things are

| What | Where |
|---|---|
| Your rules | `%APPDATA%\EditCustomizer\rules.json` |
| Launcher and the administrator's rules | `C:\Program Files\Edit Customizer` |
| The switch | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\notepad.exe`, value `Debugger` |
| What was there before | `HKLM\SOFTWARE\EditCustomizer` |

When you uninstall the app, Windows asks for administrator rights once more, to give Notepad back. If you say no, the launcher goes on working, and only the registry can turn it off.

## Credits

Made by Per Hejndorf, with Claude (Anthropic).

- [Velopack](https://velopack.io), for installs and updates

© 2027 Per Hejndorf

---

## For developers

The app is built with WPF on .NET 10.

| Project | What it is |
|---|---|
| `src/EditCustomizer.Core` | Rules, Notepad's command line, starting programs, the registry |
| `src/EditCustomizer.Launcher` | The small program Windows starts instead of Notepad |
| `src/EditCustomizer` | The settings window, updates and the elevated switch |
| `src/EditCustomizer.Tests` | xUnit tests; they use a registry key of their own |
| `tools/make_icon.py` | Draws the icon |

### Build and run

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and Visual Studio's "Desktop development with C++", which compiles the launcher to native code. Without the latter, add `-p:NativeLauncher=false`; the launcher then needs the .NET 10 runtime.

```powershell
dotnet run --project src/EditCustomizer
```

To try the app on settings of its own, add `-- --data <folder>`. The **Turn on** button still changes the real PC.

### Test

```powershell
dotnet test src/EditCustomizer.Tests
```

### Releases

Every push to `main` runs the tests and, if they pass, builds and publishes the next version as a GitHub release (`.github/workflows/release.yml`, which runs `src/EditCustomizer/BuildRelease.ps1` with [Velopack](https://velopack.io)). To push without releasing, add `[skip ci]` to the commit message. To build an installer locally without publishing, run `src\EditCustomizer\BuildRelease.ps1 -LocalOnly`. It needs the vpk tool at the same version as the Velopack package:

```powershell
dotnet tool install -g vpk --version 1.3.39-g8d2844f
```

The repository must stay public, because the update check reads its releases without logging in.

### Versioning

Major.Minor is set by hand in [`Directory.Build.props`](Directory.Build.props). `BuildRelease.ps1` continues the patch number from the latest GitHub release with that Major.Minor; local builds are x.y.0. The .NET SDK adds the git commit, and `Directory.Build.props` stamps the build time.

## Changelog

See [CHANGELOG.md](https://github.com/kreaton/EditCustomizer/blob/changelog/CHANGELOG.md) for what changed in each release. It is rebuilt from the commit history after every release (`.github/workflows/changelog.yml`).

## License & Authorship

This project is distributed under the terms of the [MIT License](LICENSE).

**AI authorship note:** Most of the source code in this repository was generated with AI coding agents (Claude Code), under my direction and review. Purely AI-generated material may not be eligible for copyright protection in some jurisdictions. To the extent any part of this project is protected by copyright, it is licensed under the MIT License, and the license's warranty and liability disclaimers apply to the project as a whole.

<!-- notices:start -->
### Independent development

Edit Customizer is an independent, personal project developed by Per Hejndorf. It is not affiliated with, endorsed by or sponsored by Microsoft, Binary Fortress Software or any other rights holder. Product names and logos are trademarks of their respective owners and are used only to identify the services and tools the project works with.

### Third-party notices and asset provenance

[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) lists every third-party library the project uses, with version, licence, source and whether it was modified. It also records where the icon and images came from and how they are licensed.
<!-- notices:end -->
