# Focus 39

A Pomodoro timer for Windows, iOS and Android. Start a 25-minute focus session, fill a row of four soda cans and earn a longer break.

![Midnight Soda timer](docs/approved-3.png)

**[Download the portable Windows x64 app (v1.1.0)](https://github.com/Tera-Evergreen/evergreen-toolbox/releases/download/focus-39-v1.1.0/Focus39-1.1.0-win-x64.zip)** · [Release notes and checksum](https://github.com/Tera-Evergreen/evergreen-toolbox/releases/tag/focus-39-v1.1.0)

## Windows v1.2.0

[Build the latest player](#build-the-windows-app-from-source) for a centered start banner, a floating countdown and smoother movement. The download above is v1.1.0.

<p align="center">
  <img src="docs/start-cue.png" alt="Focus started banner with 25 minutes on the clock" width="57%">
  <img src="docs/countdown.png" alt="Small floating focus countdown" width="27%">
</p>

Press **Start** or **Resume** to see the banner. A small countdown then stays above your other windows, even when the player is minimized. It lets clicks pass through and hides when you pause or end the interval. Turn **Start banner** and **Floating countdown** on or off independently in **Settings → Effects**. Both start enabled.

Resetting, skipping or changing an unfinished interval opens a confirmation. **Keep going** preserves the interval. **Discard** leaves completed sessions intact.

## On your phone

[Run Focus 39 with Expo](MOBILE.md) on iOS, Android or the web. Swipe the portrait to change scenes, pin a favorite or let the timer choose. Mobile reminders are optional. This edition is available as source.

<p align="center">
  <a href="MOBILE.md"><img src="docs/mobile-focus.png" alt="Midnight Soda on a phone" width="30%"></a>
  <a href="MOBILE.md"><img src="docs/mobile-scenes.png" alt="Five scenes and the automatic selector" width="30%"></a>
  <a href="MOBILE.md"><img src="docs/mobile-finish.png" alt="A finished session with Miku and mint confetti" width="30%"></a>
</p>

## First session on Windows

1. Install the [Windows x64 .NET 9 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/9.0) if you need it.
2. Extract the ZIP and keep its six files together. Run `Focus39.exe`. This is an unsigned personal build.
3. Click **Start**. Short breaks last five minutes and every fourth focus earns a 15-minute break. Each new interval waits for you to start it.
4. Drag the picture or countdown to move the player. Use the pin to keep it above other windows. Minimize to keep counting or close to save a paused interval.

## Find your colors

Automatic mode switches between Midnight Soda, Lime Cream and Encore. Use the arrows or **Settings → Timer** to keep any scene you like.

| Lime Cream | Blue Signal |
|---|---|
| ![Miku at a lime café](docs/approved-1.png) | ![Miku with headphones](docs/approved-2.png) |
| **Snow Day** | **Encore** |
| ![Miku snowboarding](docs/approved-4.png) | ![Miku on stage](docs/approved-5.png) |

These five scenes are unofficial Hatsune Miku fan art. [Swap in your own pictures and match the colors with an LLM](THEMES.md).

## Make it yours

![Effects settings](docs/effects.png)

Open **Settings → Effects** to change the single-line message, preview a celebration, or choose a color for click sparkles and confetti. **Theme** follows the current art. You can switch off sparkles and 3D panning separately. Reduce motion also disables the bounce and confetti.

| Shortcut | Action |
|---|---|
| Ctrl + Space | Start, pause or resume |
| Ctrl + M | Switch player size |
| Ctrl + , | Open settings in the full player |
| Esc | Cancel a dialog or leave mini mode |

![Compact player](docs/mini.png)

## Local data

Focus 39 stores your timer, settings, message and daily counts in `%LOCALAPPDATA%\Focus39Chibi`. No account or network connection is needed. **Desktop effects** is a separate, opt-in mouse setting for tilt and sparkles. Turning it on lets the player receive mouse movement and click notifications over other windows while running, including when minimized. The app does not log these events. Close the app to stop the listener.

Windows v1.2.0 reads older saves. To switch back to v1.1.0, re-enable both overlay switches, save and close the player first. The older version cannot read the new fields stored when either overlay is off.

## Build the Windows app from source

From this directory on Windows with the .NET 9 SDK installed, run

```powershell
dotnet run --project tests/CoreTests -c Release
dotnet run --project tests/Release -c Release
dotnet publish src/Desktop -c Release -r win-x64 --no-self-contained -p:PublishReadyToRun=true -o dist/windows
```

Run `dist/windows/Focus39.exe`. The portable player includes artwork and fonts. You can [use your own portraits without rebuilding](THEMES.md).

The desktop tests use a temporary profile in an interactive Windows session. Add `-- --screenshots` to the desktop test command to write captures under `artifacts/windows`. Use `-- --motion` instead for a visible drag, tilt and celebration benchmark. To measure startup and idle usage after publishing locally, run `./tests/Release/Measure.ps1` in PowerShell.

[Credits](../../CREDITS.md) · [Back to the toolbox](../../README.md)
