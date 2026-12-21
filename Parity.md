# cptr feature parity

Windows code lives in Source and Mac code in macOS/Sources. This baseline compares the existing Windows app with the first Mac source preview. The Mac build and runtime are unverified.

## Known gaps

| Area | Work remaining on macOS |
| --- | --- |
| Capture | Freeze the screenshot preview, resize selections from edges, and support keyboard mode switching. |
| Screenshot markup | Add crop, blur, pixelation, font and text size controls, swatches, movable toolbar and tool shortcuts. |
| Video input | Add open and drop support for existing videos and separate access to the last screenshot and recording. |
| Video editing | Add clip trimming, blur, pixelation, resizable tracks, scrolling, zoom, range selection, group timing, Match longest and deletion. Align default mark duration and verify audio preservation on export. |
| Appearance | Mac capture overlays have all nine palettes. Editors and preferences still use native styling. Mac changes persist immediately. |

## Export clipboard and notifications

Both implementations have separate controls for copying captures and edited files. The Windows build passed image and video export tests, settings migration, clipboard data checks and simulated notification clicks with clipboard and Explorer calls intercepted. A real desktop notification click is unverified. The Windows tray click target is the latest saved file. Mac notifications retain individual paths. All seven Swift files passed parsing, with building and runtime checks pending on macOS.

## Edit the latest capture

The default is Shift+Alt+E twice on Windows and Shift+Option+E twice on Mac. The old modified P default migrates unless E is already assigned. Plain P twice still works for five seconds. Both implementations have a configurable 60-second shortcut with a 600 ms double-tap interval. The Windows build passed timing and preference tests in Tests/RecentEditTests.cs. Simulated keyboard events with a synthetic screenshot and recording opened the correct editors, suppressed repeats, cancelled the held capture bar and reused open windows. Physical keyboard verification is pending. The Mac Swift sources passed parsing. Build and on-device tests remain open.

## Release packaging

The Windows x64 EXE and Mac universal ZIP share VERSION and the same draft release workflow. Windows offers WinGet setup when video tools are missing. Mac uses system frameworks. Test first-use install prompts, both downloads and publisher signatures before a public release. macOS build verification is pending.

## Stickers

Both editors share 18 character packs, Mixed, 20 classic reactions and ten WordArt phrases. The Windows build passed resource tests and the picker loaded a full-resolution WordArt sticker. The Mac build script copies the same PNGs and the picker reads them from the bundle. Runtime verification on Mac is pending. Both implementations support picture import, drag and drop, reusable local stickers, aspect-preserving placement and timed video marks. Windows tests cover embedded assets, sizing, simulated file drops, undo and redo, transparency and video frames before, during and after a cue. Mac compilation and on-device tests remain pending.

## Selecting, moving and resizing

Both editors give existing marks priority on pointer-down. Plain dragging moves a hit mark even with an active creation tool. Windows tests checked direct dragging and click jitter across mark types, text and sticker tool interactions, stamping on empty canvas, resizing, undo and exported overlap timing. The updated Mac sources passed syntax checks only.

The two implementations support selection, front promotion, reaching a covered mark with Alt or Option, Shift-drag to move and Control-drag to resize. Commands operate on the current editing session. Video timing and track order are independent of drawing order. Windows tests cover each tool, overlapping marks, cropping, undo, redo, movement and resizing. Simulated editor input and exported video frames verified promotion and timing. Mac source parsing passed. Controls and rendering still need on-device verification on macOS.

## Recording overlays

Windows uses the app appearance for the capture prompt, countdown, recording bar and Saving state. The [Windows comparison](docs/recording-themes.png) shows all nine choices. Tests/OverlayThemes.cs rendered the controls, switched themes in place and verified Stop callbacks and disabled Saving buttons. A separate mock test verified countdown timing and cancellation. Mac overlays use System by default with all nine choices under Captures. Swift syntax passed. Mac builds, runtime changes and on-device capture exclusion remain unverified.

## Group timeline scrubbing

Shift-click selects a range of annotation rows. Dragging follows the grabbed instant with the playhead and preview, limited by the first and last marks in the group. Windows also pans at zoomed timeline edges. Tests/TimelineScrub.ps1 passed on Windows with live color checks during continuous forward and backward movement, both clip limits, final frame and zoomed panning. The Mac editor now has full-duration timing rows and grouped movement. Swift syntax checks passed. Mac build, preview, selection and undo testing remain open. Group edge resizing and timeline zoom are still Windows-only.

## Verification for each change

1. Describe the shared behavior and any intentional OS differences. Apple's screenshot shortcut takeover is Mac-specific.
2. Exercise the changed workflow on both platforms, including cancellation, keyboard use and saved preferences where applicable.
3. For capture and editor changes, check capture while editing, Stop controls, clipboard contents, output files and preservation of originals.
4. Record which builds, automated checks and on-device tests ran. Leave untested behavior marked unverified.
