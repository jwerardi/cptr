# cptr for Windows

Launch cptr.exe once. The mint circle in the notification area opens the capture bar. Right-click it for Settings, Open captures, and Quit cptr. Windows may tuck the icon under the up arrow.

## Shortcuts

| Action | Default |
| --- | --- |
| Show the capture bar | Hold Shift+Alt for 3 seconds |
| Capture region | Shift+Alt+4 |
| Record region | Shift+Alt+5 |
| Delayed region screenshot | Ctrl+Shift+Alt+4 |
| Delayed region recording | Ctrl+Shift+Alt+5 |
| Stop recording | Shift+Alt+4 (Capture region) or Shift+Alt+S |
| Capture display or record display | Assign in Settings |
| Edit most recent capture | Hold Shift+Alt and tap E twice within one minute of saving |

For delayed captures, drag to choose the region, then use the countdown to set up the screen. The default is three seconds. Change **Capture delay** in Settings (1–60 seconds) or press Esc during the countdown to cancel.

The two direct region shortcuts start on mouse release. Drag from one corner to the opposite corner. Press Esc or right-click to cancel before releasing. The bar provides a chance to adjust your selection first. Drag inside to move it, drag the edges to resize it, or drag outside to draw a new box. Keys 1 through 4 select the four modes in order. Press Enter to confirm. A screenshot uses the frozen preview. A recording starts after the overlay closes.

Choose **Settings → Microphone**, select the input you want, and click **Save**. If you have not chosen an input, **M** or **Set mic** opens Settings. Reopen the recording overlay after setup. Use **Refresh** after connecting a device. If your saved input is unavailable, reconnect it or choose another. cptr never substitutes the Windows default.

For narration, press Shift+Alt+5 and click **Mic off** or press **M** before dragging. Check the input name above the controls. In the capture bar, choose either recording mode first. The toggle applies to one take, including delayed recordings. **MIC** beside the timer means narration is enabled. Direct full-display shortcuts use **Settings → Use microphone by default**, initially off.

cptr records the selected microphone into the MP4 without system audio. Narration requires FFmpeg with DirectShow input and Windows microphone access for desktop apps. The microphone and screen record independently. After Stop, wait for Saving to finish. cptr combines the tracks without re-encoding the video. Allow space for a temporary second copy of the clip. If joining fails, the error identifies the separate audio file. If a narrated recording fails, the dialog includes the recorder’s error when available. Press Ctrl+C with the dialog active to copy the message. The editor preview is muted. Play the original or edited MP4 in a media player to hear it.

cptr uses the display under the pointer. Captures stay on one display. During recording, a floating bar shows elapsed time and a red Stop button. Drag the timer to reposition it. Click Stop, click the red tray icon, press the Capture region shortcut, or use the separate Stop recording shortcut to finish. Changing Capture region also changes its stop shortcut. cptr requests Windows capture exclusion for the bar. If unsupported, the bar or a black rectangle may appear in the video.

## cptr Markup

Click **Open…** or press **Ctrl+O** in either editor. The picker starts in the capture folder from Settings. Choose an image or video to open it in its own editor. A file already open comes back to the front with its edits intact.

For 60 seconds after a screenshot or recording saves, hold Shift+Alt and tap E twice within 600 ms to open the latest capture in its editor. You can type or switch apps before using it. Repeating the shortcut brings an open editor forward. Another capture restarts the minute. Edited exports leave the target unchanged. Change **Edit last (double-tap)** in Settings or clear it to disable this shortcut. If an existing shortcut already uses Shift+Alt+E, it keeps priority on upgrade.

After a screenshot, release the shortcut keys and tap P twice within five seconds. Keep the taps within 600 ms of each other. cptr opens the screenshot in its built-in editor. You can also right-click the tray icon and choose Edit last screenshot during the same session. A different key cancels the gesture. cptr consumes the first plain P during this window even if you only tap once. After stopping a recording, the same gesture opens the video editor.

Use 1 through 9 for Pen, Highlight, Arrow, Box, Oval, Text, Blur, Pixelate and Crop. Select a swatch or click Color to mix a custom color. The pixel dropdown sets stroke width or effect strength. Text has separate font and pixel size menus. You can adjust these and the color while typing before pressing Enter. Drag the dotted grip beside Redo to move the toolbar between top and bottom. Drag on the image to apply a tool. For text, click, type and press Enter to place it. Ctrl+Z undoes and Ctrl+Y redoes. Esc cancels a stroke or leaves the editor.

Press **Ctrl+C** or click **Copy** to put the full-resolution edited image on the clipboard and keep editing. This works even with automatic copying turned off. While typing an annotation, Ctrl+C copies selected text. Press Enter to place the text first, or click Copy to include it.

Press Enter or Done to save a separate PNG with " - edited" in its name. cptr updates the clipboard if copying edited files is enabled. The original file stays intact, and its previous clipboard entry may remain in Windows clipboard history. Blur and pixelation are visual effects. Crop out sensitive information before sharing.

## Select and adjust marks

Click a mark to select it and bring it to the front. Drag the mark to move it with any tool selected. Start on empty canvas to draw, even if your stroke crosses another mark. Shift-drag moves non-sticker marks. Hold Ctrl and drag a corner to resize. Alt-click an overlap to bring the backmost mark forward. Press **Delete** or tap **D twice** within 600 ms to delete the selected mark or range of video tracks. Holding D or typing in a text field won’t trigger the shortcut. Ctrl+Z restores the selection’s contents in one step. Esc cancels a drag or clears selection. Ctrl+Z and Ctrl+Y undo and redo changes, including drawing order.

These controls work on strokes, highlights, arrows, shapes, text, stickers, blur and pixelation. Crop changes the canvas and can be undone. The remaining marks stay editable after a crop. In video, select a mark at a time when it is visible. Moving it leaves the timeline row and timing alone.

Selection outlines only appear in the editor. Keep the editor open to continue adjusting individual marks. Saved PNGs and MP4s contain the finished pixels.

## Stickers

Click **Stickers** or press **S** in either editor. Pick a [reaction](emoji-packs.png) or scroll to **Words** for ten [WordArt stickers](wordart.png), then click to stamp it. Drag outward from the center to set its size. Click again to reuse it. In video, drag the sticker's timeline edges to set when it appears.

Hold **Shift** and drag near a sticker’s edge. Circle its center to rotate, pull away to enlarge, or move inward to shrink. Combine both movements in one drag. The angle and size update as you drag. Release to commit the change in one undo step. Plain drag moves the sticker and Ctrl-drag resizes it without changing the angle.

**Import** adds one or more pictures to **My stickers** and selects the first. Dropping a picture onto the canvas also places it immediately. PNG, JPEG, GIF, BMP and TIFF work. Transparent backgrounds stay transparent. Animated images use one frame. The library stores local PNG copies up to 1024 pixels on the long edge. To remove one, delete its copy from `%LOCALAPPDATA%\cptr\Stickers` and reopen the picker.

## Record an editor

Leave the editor open, press Shift+Alt+5 and drag around the area to record. The capture bar and full-display recording also work while editing. Stop, then double-tap P to open the clip alongside the original editor. cptr keeps one window per file. Unsaved edits stay in their respective windows until closed.

## Video markup

Double-tap P within five seconds of stopping a recording, or right-click the tray icon and choose Edit last recording or Open video. You can also drop a local video into Settings or the video editor. cptr uses ffmpeg.exe and ffprobe.exe from its folder or PATH. Use a recent build with -/filter_complex support.

- Drag the divider above the playback controls to resize the timeline. The visible track count and vertical scrollbar show how many tracks are off screen. Zoom with + and − or Ctrl+wheel. Use the horizontal scrollbar or Shift+wheel to pan, and Fit to show the whole video.
- Press Space to play or pause. Click or drag the seek bar. Left and Right move by 0.1 seconds. The preview is silent and runs at up to 24 fps.
- Click **Crop**, drag a rectangle around the part of the picture to keep, then release. This applies to the whole clip. Click **Reset crop** to restore the full frame.
- Drag either end of the **Trim** row, or seek to a point and click **Trim start** or **Trim end**.
- To remove a section in the middle, drag across the **Trim** row in either direction. Check the red selection, then click **Cut selection**. Repeat for more cuts. Click the row to clear a selection.
- Play skips removed sections. The timeline keeps original timestamps for positioning annotations. **Output** shows the shortened length. **Undo** restores the last edit. **Reset trim** restores all the footage while keeping the crop.
- **Copy** and **Export MP4** apply the crop and cuts to a new video. Audio follows the cuts and the original stays unchanged.
- Select Pen, Highlight, Arrow, Box, Oval, Text, Blur or Pixelate with the toolbar or 1–8. Click the swatch to change color. The pixel button cycles through sizes. Draw on the paused frame. For text, click, type and press Enter.
- Each mark starts at the playhead and lasts up to three seconds by default. Drag its track to move it or drag either edge to retime it. Scroll through additional tracks with the mouse wheel. Click a track label to select it and jump to its start. Shift-click another label or bar to select the whole range, including tracks off screen. Ctrl+A selects all annotations. Drag the middle of a selected bar to move the group without changing durations. You can keep Shift held. The playhead and video preview follow the point you grabbed. When zoomed in, hold the drag at either edge to scroll. Match longest gives all selected marks the longest duration in the group. Dragging an edge starts from that longest duration and changes all lengths together. Drag the right edge to keep starts fixed or the left edge to keep ends fixed. Marks shift only as needed to fit within the video. Delete removes the selection in one step. Esc clears it. Ctrl+Z undoes and Ctrl+Y redoes.
- **Ctrl+C** or **Copy** renders the trimmed video with its timed annotations and copies a temporary MP4 for pasting into apps that accept files. Wait for the copied message. The editor stays open, and no file is added to Captures. On a subsequent video copy, cptr cleans up temporary clips older than a day. Use Export MP4 to keep a permanent copy.
- Export MP4 or Ctrl+S renders a separate H.264 file in the configured capture folder and copies the file if copying edited files is on. The first audio track, if present, is re-encoded as AAC. cptr tries NVENC on NVIDIA computers and otherwise uses libx264. The original file stays unchanged. Exported marks are permanent. Editable timelines are only kept while the window is open.

Marks remain at fixed positions. Blur and pixelation are visual effects and may differ slightly from the preview. Check moving content before sharing.

## Settings

Use the gear on either editor’s title bar to open Settings. Click the pin to keep that editor above other windows. Click it again to unpin. Drag the title bar to move the window or double-click it to maximize or restore.

Select Appearance to preview Windows 95 Dark, Windows XP Dark, Blackrock, Moonwell, War Chief, Classic 95, Midnight 95, Terminal 95, Amethyst 95, Windows XP, Reel, Vesper, Porcelain or the original cptr theme. The [countdown, recording timer, Stop button and Saving state](recording-themes.png) follow the same choice. Preview changes apply immediately to open editors and overlays, even while recording. Save keeps the choice across restarts. Cancel or closing Settings restores your saved appearance. The theme includes editor title bars, the Settings and sticker windows, and the timeline scrollbars. Both editors have quick color swatches and a width menu. Changing the theme leaves exported annotations unchanged. Windows still styles system dialogs.

Use cptr Settings.lnk or press F2 while the capture bar is open. Opening cptr.exe again while cptr is running also brings Settings forward. The shortcut points to the original location. If you move the app, run cptr.exe --settings instead.

By default cptr also copies each screenshot as an image and each completed recording as an MP4 file. Paste with Ctrl+V into an app that supports that format. Keep the original MP4 in place until pasted. To disable automatic copying, uncheck Copy captures to clipboard in Settings.

Use **Copy edited images and videos to clipboard** to control exports independently. Done copies the edited image and Export MP4 copies the saved video file. Both options default to on. When upgrading, cptr carries the old clipboard preference over to both options. Click Save to keep changes.

Click the current save popup to open File Explorer with the latest saved file selected. If it has moved, cptr opens its original folder when available. Windows tray popups share one click target, so a newer save replaces the previous target.

Files go to Documents\cptr by default. Browse to change the folder. Enable Start cptr when I sign in to start automatically for your Windows account. Save again after moving the executable. Disable this option before deleting cptr.

Type shortcuts with + between keys. Use Ctrl, Shift, Alt or Win with letters, digits, Space, PrintScreen or F1 through F24. Function keys and PrintScreen can also stand alone for instant actions. The capture bar requires a modifier and allows a hold of 1 to 10 seconds. Windows may reserve shortcuts or use Alt+Shift to switch input languages. Choose another combination if needed. Settings live in %LOCALAPPDATA%\cptr\settings.txt.

## Recording and build

Screenshots are PNGs. Video is H.264 MP4 (silent by default) at a target of 30 fps with the pointer included. Odd dimensions are padded to even sizes. Recording needs FFmpeg with gdigrab and libx264 on PATH or next to cptr.exe. Compatible NVIDIA systems use NVENC. Single-display NVIDIA systems with even capture dimensions try Desktop Duplication directly. If encoder startup fails, cptr retries with CPU encoding and a .cpu.mp4 suffix. A failed attempt can leave an empty file.

If FFmpeg or FFprobe is missing, cptr offers to run `winget install --id Gyan.FFmpeg --exact --source winget`. Accept to install it and try your video action again. You can decline and keep using screenshots. To install manually, use a [Windows build listed by FFmpeg](https://ffmpeg.org/download.html#build-windows) and place both tools in the app folder or on PATH. cptr does not bundle FFmpeg. Its [license terms](https://ffmpeg.org/legal.html) are separate.

The [build guide](releasing.md) explains how to create a fresh EXE in dist/windows. The build leaves any running copy alone.
