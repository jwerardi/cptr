# cptr for macOS · developer preview

This is a Swift source package for macOS 15 or later. It has been syntax checked on Windows. It has yet to be compiled, signed or run on a Mac.

## Build and run

Use Xcode 16 or later or the corresponding Command Line Tools with the macOS 15 SDK or newer. From the repository root, run

```sh
bash scripts/build.sh
open "$(cat macOS/build/latest.txt)"
```

The script builds a universal app for Apple silicon and Intel. The default build is ad hoc signed for local testing. See [release signing](../docs/releasing.md#signing) for Developer ID and notarization. For login startup, move the app to Applications before first launch and enable Start at login in Settings. Rebuilding or moving an ad hoc app may require granting permissions again.

## First launch

Use the viewfinder menu bar icon to open Settings. Click Check access. In System Settings → Privacy & Security allow Screen & System Audio Recording for capture and Accessibility for global shortcuts. Quit and reopen cptr. If macOS requests Input Monitoring for the event tap, review that request as well. The menu remains available without global shortcuts. Until the shortcut filter connects and screen access is granted, Apple's shortcuts stay available.

The shortcut filter runs in this process. It checks key codes and modifier flags locally and does not log keystrokes or transmit them. Only the requested shortcut label and key combination are saved when assigning a binding. cptr never edits Apple shortcut preferences, disables a service or kills Screenshot. Manual launch, custom Apple bindings and unrelated shortcuts remain available. Secure input or system-reserved shortcuts may prevent interception. The redirection switch takes effect immediately. Quitting or terminating cptr removes the filter.

| Shortcut | Action |
| --- | --- |
| ⇧⌘3 | Capture display beneath pointer |
| ⇧⌘4 | Drag to capture a region or stop recording |
| ⇧⌘5 | Open four-mode capture bar |
| ⌃⇧⌘3 or ⌃⇧⌘4 | Also force a clipboard copy, even if automatic copy is off |
| Hold ⇧⌥ for 3 seconds | Capture bar |
| ⇧⌥4 | Region screenshot or stop |
| ⇧⌥5 | Region recording |
| ⌃⇧⌥4 | Delayed region screenshot |
| ⌃⇧⌥5 | Delayed region recording |
| ⇧⌥S | Stop |
| Esc | Cancel selection |
| Hold ⇧⌥ and tap E twice | Edit the latest capture within one minute of saving |
| P twice after saving | Open the last capture in Markup within five seconds |

For either delayed shortcut, select the region first. Capture starts after three seconds. You can set **Capture delay** to 1–60 seconds in Settings. Press Esc during the countdown to cancel.

Choose **Settings → Microphone** and select an input. If you have not chosen an input, **M** or **Set mic** opens Settings. Reopen the recording overlay after setup. Click **Refresh** after connecting a device. Reconnect an unavailable input or select another. cptr never substitutes the system default.

For narration, press ⇧⌥5 and click **Mic off** or press **M** before dragging. Check the input name above the controls. In the capture bar, choose either recording mode first. The toggle applies to one take, including delayed recordings. Direct full-screen shortcuts use **Settings → Use microphone by default**, initially off.

Allow microphone access when prompted. Wait for the timer to start before speaking. If recording fails, check the system error in the alert and confirm that the selected microphone is connected. The microphone icon beside the timer indicates narration. cptr records the selected microphone into the MP4 without system audio. ScreenCaptureKit uses the same 30 fps target with or without narration. Wait for Saving to finish before opening the combined MP4.

The Option bindings and duration can be changed. For 60 seconds after saving a screenshot or recording, hold Shift+Option and tap E twice within 600 ms. Typing or switching apps before the pair is fine. The last capture opens in its editor, or the existing window returns to the front. Edited exports do not replace the target. Customize or clear Edit last (double-tap) in Settings. An existing conflicting binding keeps priority on upgrade. To open Markup, press plain P twice within 600 ms during the first five seconds after capture. A single P during that interval is consumed. Another key cancels the gesture. Edit last capture is also in the menu. Saved originals stay in ~/Documents/cptr unless changed. The clipboard receives an image or an MP4 file reference. Screen recordings are H.264 (silent by default) at up to 30 fps, limited to 3840 pixels on the longest side.

Settings has separate switches for copying captures and copying edited images and videos. New installations enable both. Existing installations inherit the old copy preference for both switches. Allow notifications when prompted, then click a save notification to reveal its file in Finder. Saving and copying work even when notifications are disabled.

## Recording overlays

In Settings under Captures, **Appearance** defaults to System. Choose Windows 95 Dark, Windows XP Dark, Blackrock, Moonwell, War Chief or one of the original nine themes. The editor, capture bar, countdown and recording controls share this choice. The editor toolbar has a pin for keeping the window on top and a gear for Settings. Both editors include quick swatches and a width menu. Mac window buttons stay native. Changes apply immediately. The recording bar shows elapsed time and changes to Saving when you stop.

## Markup

Click **Open…** or press **Command+O** in either editor. The picker starts in the capture folder from Settings. Choose an image or video to open it in its own editor. A file already open comes back to the front with its edits intact.

Press **Command+C** or click **Copy** in either editor to copy the current edit without saving to Captures. Automatic copying can be off. While typing, Command+C copies selected text. Images go straight to the clipboard. For video, wait for the copied message and paste into an app that accepts MP4 files. The editor stays open. A later video copy cleans up temporary MP4s older than a day.

Draw with Pen, Highlight, Arrow, Box, Oval or Text. Use Undo and Redo or change color and width. In a recording, seek to the desired time, draw, then select an annotation and use Set in and Set out to adjust its visibility. Shift-click a second annotation row to select a range. Drag a selected bar to move the group while the playhead and preview follow the point you grabbed. Done saves a PNG and Export MP4 saves a video. Wait for export to finish before quitting. The editor uses native Mac styling. Screenshot cropping, blur, pixelation, font selection and group resizing are not included. Selection is live until capture. Drag outside the current selection to redraw it.

- Click **Crop**, drag a rectangle around the part of the picture to keep, then release. This applies to the whole clip. Click **Reset crop** to restore the full frame.
- Drag either end of the **Trim** row, or seek to a point and click **Trim start** or **Trim end**.
- To remove a section in the middle, drag across the **Trim** row in either direction. Check the red selection, then click **Cut selection**. Repeat for more cuts. Click the row to clear a selection.
- Play skips removed sections. The timeline keeps original timestamps for positioning annotations. **Output** shows the shortened length. **Undo** restores the last edit. **Reset trim** restores all the footage while keeping the crop.
- **Copy** and **Export MP4** apply the crop and cuts to a new video. Audio follows the cuts and the original stays unchanged.

Press **Delete** or tap **D twice** within 600 ms to delete the selected mark or range of video tracks. Holding D or typing in a text field won’t trigger the shortcut. Command+Z restores the deleted marks in one step.

Click a mark in the image or video to bring it to the front. Drag it to move it with any tool selected. Start on empty canvas to draw something new. Shift-drag moves non-sticker marks. Control-drag or Command-drag resizes it. Option-click the overlap to reach a covered mark. Undo and Redo include changes to position, size and drawing order. Selecting a video mark keeps its timing and annotation number. Exports omit selection outlines and flatten the marks.

## Stickers

Choose **Stickers** in either editor. Pick a [reaction](../docs/emoji-packs.png) or scroll to **Words** for ten [WordArt stickers](../docs/wordart.png). Click to place one or drag from the center to size it. In video, adjust visibility with Set in and Set out.

Hold **Shift** and drag near a sticker’s edge. Circle its center to rotate, pull away to enlarge, or move inward to shrink. Combine both movements in one drag. The angle and size update as you drag. Release to commit the change in one undo step. Plain drag moves the sticker and Control-drag resizes it without changing the angle.

Use **Import** or drop pictures into the picker. Dropping onto the canvas also places the first picture immediately. Imports are static PNG copies up to 1024 pixels on the long edge. Remove unwanted copies from `~/Library/Application Support/cptr/Stickers` and reopen the picker.

## On-device release checks

1. Before opening cptr, verify ⇧⌘5 opens Screenshot and press Esc. Launch cptr without permissions and repeat. Grant access and restart. Verify the status reads Global shortcuts active.
2. Confirm ⇧⌘3, ⇧⌘4 and ⇧⌘5 each trigger a single cptr action without Apple's thumbnail or toolbar. Toggle redirection off and repeat. Quit and repeat. Confirm the original system behavior returns without changing Keyboard settings.
3. Test all four modes on Retina and external displays. Confirm the saved image matches the selected area. Paste the image into Preview and paste a video into Finder. Check a custom folder and relaunch.
4. Record an open editor. Stop separately with the floating control, capture-region shortcut, and menu bar. Play each file and check that the editor appears and the Stop bar is excluded. Quit during a recording and verify finalization.
5. Test double P, annotation placement at opposite corners, timed video marks and export. Check originals remain intact. Revoke capture access and confirm Apple's shortcuts still work.



6. Save an edited image and video with capture copying off and export copying on. Paste each result, then reverse the switches and verify exports leave the clipboard unchanged. Click both notifications and verify Finder selects the corresponding files.


7. Save a screenshot, type unrelated text, wait 30 seconds and test ⇧⌥E twice. Repeat with a recording and verify the video editor appears. Hold E to check repeat suppression and test again after 61 seconds to verify expiry.
8. Check the picker for 20 reactions and 10 phrases. Import a transparent PNG, place it on both types of capture, undo and redo, and inspect the saved image and video at the chosen times.
9. Make overlapping marks. Click the lower mark to bring it forward, then Option-click the overlap. Test moving and resizing each type, undo and redo. Check PNG and video exports for drawing order, timing and absence of selection outlines.
