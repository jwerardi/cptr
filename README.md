# cptr

Take a screenshot or record a bug, draw on it, and paste it into a chat. cptr lives in the system tray on Windows and the menu bar on Mac.

**Windows x64** — Run `cptr.exe` from the latest GitHub release. The first time you use video, cptr offers to install [FFmpeg](https://ffmpeg.org/) through WinGet.

**Mac preview** — macOS 15 or later. The [Mac guide](macOS/README.md) covers building, permissions and the features still in progress.

## Quick start

Hold **Shift + Alt** for three seconds to choose a region or the whole screen. On Mac, use **Option** instead of Alt.

- **Shift + Alt + 4** takes a screenshot of the area you drag over.
- **Shift + Alt + 5** records that area. Click **Stop** or press **Shift + Alt + 4** to finish.
- To edit your last capture, hold **Shift + Alt** and tap **E twice** within a minute of saving it.

Pick a [sticker](docs/stickers.png) in either editor or drop in your own picture. Click to place it, or drag from the center to size it.

Click a mark to bring it forward. Drag it to move it, even with a tool selected. **Ctrl-drag** resizes it. **Alt-click** reaches behind overlapping marks. Start on empty canvas to draw something new.

Captures go to `Documents/cptr` and your clipboard. Edits save as a new file. Open Settings from the tray or menu bar to change shortcuts, the save folder or either clipboard option.

[Windows guide](docs/windows.md) · [Mac guide](macOS/README.md) · [Build and release](docs/releasing.md) · [MIT license](LICENSE)
