# Focus 39 on your phone

Start a focus session with Midnight Soda. The artwork dims after eight seconds while the clock and controls stay bright. Tap to wake the picture or swipe it to change scenes.

<p align="center">
  <img src="docs/mobile-focus.png" alt="Focus 39 ready for a 25-minute session" width="30%">
  <img src="docs/mobile-scenes.png" alt="Choose an illustration or use Automatic" width="30%">
  <img src="docs/mobile-finish.png" alt="Focus complete with the option to start a break" width="30%">
</p>

These screenshots show Expo’s web preview at phone size. The mobile edition is available as source. For the Windows download, see the [desktop guide](README.md).

## Try it

Use Node 22.13 or a later 22.x release and npm. From `tools/focus-39`, run

```sh
npm ci
npm start
```

Scan the QR code with a compatible Expo Go client on the same network, or press **w** to preview in a browser. Use a native build to check the app’s own notification icon, custom bell and Android alarm behavior.

**Windows path tip** — Use a short path with plain ASCII characters for local native builds, such as `C:\dev\evergreen-toolbox`. The Windows template extractor can misread emoji in a parent folder. Bundling and web preview work independently of native project generation.

## Make it yours

- **Scenes** — Tap the scene name to choose a portrait. A manual choice stays pinned. Automatic pairs Midnight Soda with focus, Lime Cream with short breaks and Encore with long breaks.
- **Timer** — Sessions begin at 25 minutes with 5-minute short breaks and a 15-minute long break after four completed sessions. Every interval waits for Start. Duration edits take effect on the next interval or reset.
- **Reminders** — On a phone, open **Settings → Timer → Device reminders** and allow notifications. Reminders are opt-in. While the app is closed or suspended the saved deadline keeps your place. The app reconciles it when you return. Pausing clears the scheduled reminder.
- **Effects** — Change the message, preview confetti, set the sparkle color or turn off motion. The system’s reduced-motion setting also suppresses animation. The desktop’s window effects stay on Windows.

Settings, counts and the current interval live in local storage on each device. There is no account or cross-device sync. No server or remote push token is needed. The browser preview has no lock-screen reminders or haptics.

## Check a change

```sh
npm run typecheck
npm test
npx expo-doctor
npm run export
```

The export writes iOS and Android JavaScript bundles and the web preview to `dist/mobile`. To compile a native app, use `npx expo run:android` with an Android development environment or `npx expo run:ios` on a Mac with Xcode. Native projects are generated locally. Keep changes to native configuration in [app.json](app.json) and the [alarm plugin](withTimerAlarms.js).

The [EAS profiles](eas.json) define an internal preview and a production configuration. To use a cloud build, first configure your own Expo project and signing credentials following [Expo’s build guide](https://docs.expo.dev/build/setup/). Forks should choose unique app identifiers. No signing credentials are stored here.

## Where the code lives

| File | Responsibility |
| --- | --- |
| [App.tsx](App.tsx) | Fonts, screen state, controls and overlays |
| [timer.ts](mobile/timer.ts) | Pure timer transitions, local-day totals and validated saves |
| [useTimer.ts](mobile/useTimer.ts) | Lifecycle events, foreground ticks and serialized storage writes |
| [feedback.ts](mobile/feedback.ts) | One local reminder per deadline, foreground bell and haptics |
| [theme.ts](mobile/theme.ts) | Five palettes, bundled art and vertical crop positions |
| [Player](mobile/Player.tsx) and [Settings](mobile/Settings.tsx) | Responsive controls, scene selection and preferences |

To add your own art, put 2:3 portraits in `assets/scenes`, change the static image references and palette in `mobile/theme.ts`, and rebuild. Check each crop on a short screen. The [desktop customization guide](THEMES.md) covers the separate Windows loader.

## Before distributing a build

Test on physical iOS and Android devices. Check the keyboard with the message field focused, landscape sheets, screen-reader controls, the bell over music and lock-screen reminders with the phone idle. Pause and resume, relaunch after expiry, and confirm that only one session is credited. Device settings can affect alert delivery.

Android’s [exact alarm permissions](https://developer.android.com/reference/android/Manifest.permission#USE_EXACT_ALARM) are scoped by OS version for this timer. Review the applicable store declarations before submission. Review the [artwork and credits](../../CREDITS.md) and clear or replace fan art before distribution. This repository contains no signed mobile release.
