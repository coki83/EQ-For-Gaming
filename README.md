# EQ For Gaming (FPS EQ)

A Windows app that applies a system-wide equalizer tuned to make **footsteps and enemy cues easier to hear** in shooters, plus presets for music, movies and voice. It also flattens your own headset's sound using real measurements from [squig.link](https://squig.link).

![FPS EQ main window](docs/screenshot.png)

FPS EQ is a front-end for [Equalizer APO](https://sourceforge.net/projects/equalizerapo/), the free open-source audio engine for Windows. You don't need to install Equalizer APO yourself: the app's first-run setup downloads and installs it for you.

## Features

- **17 shooter presets**: Universal Footsteps, Counter-Strike 2, Valorant, Apex Legends, Call of Duty / Warzone, Fortnite, Rainbow Six Siege, PUBG, Battlefield, Overwatch 2, Escape from Tarkov, Hunt: Showdown, The Finals, Delta Force, Arena Breakout: Infinite, Marvel Rivals, and Generic Arena Shooter.
- **Music, Movies & TV and other presets**: Bass Boost, Rock, Pop, EDM, Hip-Hop, Jazz, Classical, Movie, Night Mode, Dialogue Boost, Voice Chat, Podcast, Loudness, and more.
- **Headset balancing**: pick your headset and a target (Harman, KEMAR DF, or a game target), and the app fits a correction EQ from squig.link measurements. You can paste any squig.link page or share link.
- **Live curve graph**, intensity slider, A/B "EQ off" button, and an editable band table.
- **Anti-clip preamp** worked out for every curve, plus a **volume boost** slider with optional distortion protection.
- **One-click setup**: installs the app with Start menu and desktop shortcuts, downloads and silently installs Equalizer APO, and adds an uninstaller under Settings > Apps.
- **Tray icon** for switching presets quickly, **start with Windows**, start minimized, and close to tray.

## Install

1. Download `FPS-EQ.zip` from the [latest release](../../releases/latest), or the `FPS-EQ` artifact from the latest [Build run](../../actions/workflows/build.yml).
2. Run `FPS-EQ.exe` and accept the admin prompt. The app isn't code-signed, so if Windows SmartScreen appears, click **More info > Run anyway**.
3. Click **Install everything**, tick your headset in the Equalizer APO window, and restart when asked.
4. Open FPS EQ from the desktop and pick a preset.

Requires Windows 10 or 11 (64-bit, x86 or ARM64). It uses .NET Framework 4.8, which is built into Windows.

## Headset balancing

Tick **Balance my headset**, type your headset name, and choose a target. The dashed line on the graph is your headset's raw measured response. The correction sits under whichever preset you pick. **Source...** switches to another squig.link database. Measurements are cached in `%APPDATA%\FPS-EQ\cache`, so the correction keeps working offline.

## Build from source

```
dotnet build src/FpsEq/FpsEq.csproj -c Release
```

The project targets .NET Framework 4.8 and builds on Windows or Linux with the .NET 8 SDK, using the `Microsoft.NETFramework.ReferenceAssemblies` package. The output is `src/FpsEq/bin/Release/net48/FPS-EQ.exe`, a single file of about 100 KB.

Every push to `main` builds the app, and the [Build workflow](.github/workflows/build.yml) publishes a GitHub release for the `<Version>` in `FpsEq.csproj` if that release doesn't exist yet. To ship a new version, bump `<Version>` and merge.

### Project layout

| File | What it does |
| --- | --- |
| `Presets.cs` | Preset library and the biquad math (response curve, anti-clip preamp, Equalizer APO config text). |
| `ApoConfig.cs` | Finds Equalizer APO and writes `config\FPS-EQ\active.txt`. Your original `config.txt` is backed up. |
| `Squig.cs` | squig.link reader (config.js, phone_book.json, measurements, targets) and the auto-EQ fitter. |
| `MainForm.cs` | Main window. |
| `SetupForm.cs`, `Installer.cs` | First-run setup, Equalizer APO download and install, uninstall. |
| `SettingsForm.cs`, `Startup.cs` | Settings window and the start-with-Windows logon task. |

## Uninstall

Go to **Settings > Apps > FPS EQ > Uninstall**. This restores your original Equalizer APO config. Equalizer APO is a separate app, so uninstall it there too if you want it gone.

---

Game names are used only to label which preset is meant for which game. This project is not affiliated with any game publisher, squig.link, or Equalizer APO.
