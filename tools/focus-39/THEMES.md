# Bring your own art

## Change a picture without touching code

1. Close Focus 39. Open the extracted folder containing `Focus39.exe` and create a folder called `scenes` beside the executable.
2. Save one or more JPEGs there using the names below. Try a 1024 × 1536 portrait with the face in the upper half. Leave room near the bottom for the title and arrows.
3. Reopen Focus 39 and use the arrows to check the crop. Remove a replacement and reopen to restore the built-in picture.

| File inside `scenes` | Slot | Palette |
|---|---|---|
| `001-lime.jpg` | Lime Cream · automatic short break | Cream and leaf green |
| `002-signal.jpg` | Blue Signal | Deep blue, cyan and pink |
| `003-midnight.jpg` | Midnight Soda · automatic focus | Navy and mint |
| `004-snow.jpg` | Snow Day | Ice blue and violet |
| `005-encore.jpg` | Encore · automatic long break | Plum and rose |

Use actual JPEG files up to 12 MiB and 4096 pixels per side. The app reads them locally. Keep a copy of your `scenes` folder when upgrading. The player caches portraits for the session. Restart it after changing a file. Each slot keeps its original name and colors. The **Theme** setting follows the current slot.

## Ask a coding assistant to match the colors

Open the source folder `tools/focus-39` in your coding assistant. Give it the replacement image and filename. Only share artwork you are comfortable sending to that service. Paste this request and substitute your slot.

> I’m replacing 003-midnight.jpg in Focus 39. Look at my attached portrait and suggest a short title and a readable palette based on the image. Apply them to this slot only. Keep its filename, ID, automatic interval, timer behavior and saved settings intact. Update the embedded JPEG in assets/scenes, the scene name in src/Desktop/MainWindow.xaml.cs and the corresponding SceneTheme.For entry in src/Desktop/SceneTheme.cs. Check the special Midnight Soda gradient stops and light or dark treatment. Match the same row of Palettes in src/Desktop/Celebration.cs and the swatch label in Controls.cs. Keep the timer and button text easy to read on both sides of each gradient. Update any affected display expectations in tests/Release/Program.cs without weakening the checks. Run both test projects, build a separate Windows folder using the README instructions and show me the full player, mini player, settings and celebration. Leave my installed copy and all other scenes alone.

If you're working by hand, [SceneTheme.cs](src/Desktop/SceneTheme.cs) sets the player colors and [Celebration.cs](src/Desktop/Celebration.cs) sets the six effect colors in scene order. [Build and test the changes](README.md#build-the-windows-app-from-source). A personal `scenes` override takes priority over embedded artwork.

[Back to Focus 39](README.md)
