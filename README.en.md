# MonKey

[Italiano](README.md) · **English**

A virtual keyboard for touch screens, designed for people with motor impairments: very large keys,
typing on release with correction by sliding the finger, a magnifier, word prediction,
a touchpad for the pointer, and a voice (Piper) with ready-made phrases for people who cannot speak.

Reference setup: a 16" touch screen dedicated to the keyboard, with the applications on a second screen.
MonKey sends keys, key combinations and pointer movements to the application that has the focus, without ever taking it.

The user interface is in Italian for now; word prediction and the voices are Italian too.

**Status:** prototype for Windows (`src/MonKey.Spike`); macOS later.

<img width="1914" height="1080" alt="image" src="https://github.com/user-attachments/assets/efa2b5f0-63a5-4002-bbf7-7b6b2c11912d" />

## Installing on Windows

You need 64-bit Windows 10 or 11. Nothing else needs to be installed: the setup contains everything, voice included.

1. From the [Releases](https://github.com/Gea-Informatica-S-r-l/MonKey/releases/latest) page, download
   `MonKey-Setup-<version>.exe` (about 140 MB).
2. Open the file. For now the setup is **not signed**: Windows SmartScreen shows "Windows protected your PC".
   Choose **More info**, then **Run anyway**. Windows then asks for administrator permission
   ("unknown publisher"): answer **Yes**.
3. Follow the setup wizard (in Italian):
   - accept the GPL-3.0 license;
   - choose the voices: Serena is included; Riccardo (male voice, 28 MB) is downloaded if you tick its box;
   - choose the options: desktop icon, start MonKey when you sign in to Windows, check for updates.
4. At the end, leave **Avvia MonKey adesso** (start MonKey now) ticked.

MonKey is installed in `C:\Program Files\MonKey`, for all users of the computer.

### First start

On the first start, a large-key wizard helps you:

1. **choose the keyboard screen**: a number appears on every screen; touch (or click) ✓ on the one where
   you want the keyboard;
2. **test touch**: touch the circle on the keyboard screen. If Windows sends the touch to the other screen,
   **Abbina il tocco** (pair touch) opens the Windows tool (it asks for administrator permission): touch the
   touch screen when asked, and press Enter on the other screens;
3. **choose the voice**, its volume and speed, with ▶ to try it.

You can change these choices later from the options (⚙ at the top right); the wizard can be run again from
**Sistema → Rifai la configurazione** (System → set up again).

### Updates

If update checking is on, MonKey looks for a new version at start-up and once a day.
When one is available, an orange circle with two arrows appears on ⚙: open the options, **Sistema** (System) tab, and touch
**Aggiorna** (update). MonKey downloads the setup, checks its fingerprint, asks for administrator permission and
restarts updated. Update checking can be turned off in the same tab.

### Uninstalling

From **Settings → Apps → Installed apps → MonKey → Uninstall**. At the end you are asked whether to delete
ready-made phrases, learned words and options too (in `%LOCALAPPDATA%\MonKey`): answer No if you plan to
reinstall it.

## Building and running

You need the .NET 10 SDK.

```powershell
dotnet run --project src/MonKey.Spike          # first-start wizard the first time, then the screen chosen there
dotnet run --project src/MonKey.Spike -- 1     # explicit screen index, no first-start wizard
```

The voice needs files that are not in the repository, in `third_party/`; without them MonKey works silently:

```powershell
pwsh tools/Get-PiperVoices.ps1    # Serena and Riccardo voices (~140 MB)
pwsh tools/Build-EspeakNg.ps1     # builds espeak-ng (needs Visual Studio with C++ and CMake)
```

The setup is built with `pwsh installer/Build-Setup.ps1` (needs Inno Setup 6.7) and published as a release with
`pwsh installer/Publish-Release.ps1` (needs GitHub CLI): details in `CLAUDE.md` (in Italian), section "Setup per Windows".

## License

MonKey is free software: GNU GPL-3.0 (`LICENSE`). © Gea Informatica S.r.l.
Licenses of components, data and voices: `src/MonKey.Spike/Licenses/README.md`.
