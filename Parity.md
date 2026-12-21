# cptr feature parity

Windows code lives in Source and Mac code in macOS/Sources. This baseline compares the existing Windows app with the first Mac source preview. The Mac build and runtime are unverified.

## Known gaps

| Area | Work remaining on macOS |
| --- | --- |
| Capture | Freeze the screenshot preview, resize selections from edges, and support keyboard mode switching. |
| Screenshot markup | Add crop, blur, pixelation, font and text size controls, swatches, movable toolbar and tool shortcuts. |
| Video input | Add drop support for existing videos and separate access to the last screenshot and recording. |
| Video editing | Add clip trimming, blur, pixelation, resizable tracks, scrolling, zoom, range selection, group timing and Match longest. Align default mark duration and verify audio preservation on export. |
| Appearance | Mac has all 14 palettes and System. Editor and Settings windows retain Mac controls. Verify title tint, pin, gear, selected tools and palette on macOS. |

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

## Opening captures from an editor

Both editors have an Open button and a standard shortcut (Ctrl+O on Windows, Command+O on Mac). Each request starts in the configured capture folder and reuses an existing editor for the same path. Windows tests checked button and shortcut dispatch, preserving unfinished text, PNG and MP4 routing, window reuse, cancellation and folder changes using a simulated dialog result. Mac Swift syntax passed. Native file dialog interaction and Mac build and runtime checks remain open.

## Sticker rotation

Shift-drag rotates and scales stickers about their center in both editors. Plain drag moves, and Control-drag resizes. Windows tests covered both rotation directions, combined scaling, transformed hit testing, cropping, undo and redo. Simulated canvas drags and decoded MP4 frames verified timing and orientation. Mac Swift syntax passed. Mac compilation and on-device gesture and export checks remain open.

## Group timeline scrubbing

Shift-click selects a range of annotation rows. Dragging follows the grabbed instant with the playhead and preview, limited by the first and last marks in the group. Windows also pans at zoomed timeline edges. Tests/TimelineScrub.ps1 passed on Windows with live color checks during continuous forward and backward movement, both clip limits, final frame and zoomed panning. The Mac editor now has full-duration timing rows and grouped movement. Swift syntax checks passed. Mac build, preview, selection and undo testing remain open. Group edge resizing and timeline zoom are still Windows-only.

## Editor appearance and window controls

Both editors have themed title areas, a per-window pin, a Settings shortcut, quick swatches and a width menu. Windows uses custom title buttons and themed timeline scrollbars. macOS uses the native title area, toolbar and scrolling. The original theme preferences are preserved.

Windows StudioTests checked the layout at two window sizes across all 14 themes, settings dispatch, pinning and scrollbar movement. The Windows frame suppresses the native caption at creation. Live Midnight 95 checks from the outer window edge verified one title bar and working button targets in both editors. Tests also cover native frame styles, top-edge resizing, maximize and restore. The Mac window already uses a single native title area. OverlayThemes passed 14 Stop callbacks and Saving checks. TimelineScrub passed with physical mouse moves filtered from the simulated drags. Mac Swift syntax was checked on Windows. Mac compilation and on-device checks remain open. Full capture while editing, clipboard and export workflows have not been rerun for this change.

## Copying without saving

Both editors support Copy and Ctrl+C on Windows or Command+C on Mac. Text editing retains normal copy behavior. Explicit copy ignores automatic copy preferences. Images are rendered in memory. Videos use a temporary MP4 so file paste still works after the editor closes. A successful video copy removes prior temporary clips older than 24 hours.

Windows EditorCopyTests intercepted the final clipboard write and verified crop, undo, text editing, unsaved state, trim, timed overlays and unchanged originals. FFprobe confirmed audio and video durations. Synthetic recording and stopping with both editors open preserved edits. Real paste into another app is unverified. Mac Swift syntax passed on Windows. Compilation, keyboard routing, clipboard contents, recording and on-device paste checks remain open on Mac.

## Double D to delete

In either editor, two plain D presses within 600 ms delete the selected mark or video track range in one undo step. Text editing keeps its normal key handling. Windows StudioTests exercised single and group deletion, Delete, undo, timeout, auto-repeat, intervening keys, focus, selection changes and text entry. Mac uses a window-scoped AppKit event monitor with the same timing. Swift syntax passed. Mac compilation and on-device keyboard, text and group checks remain unverified. Windows regression checks passed for synthetic recording while editing, Stop, timeline scrubbing and clipboard payloads with the system write intercepted.

## Verification for each change

1. Describe the shared behavior and any intentional OS differences. Apple's screenshot shortcut takeover is Mac-specific.
2. Exercise the changed workflow on both platforms, including cancellation, keyboard use and saved preferences where applicable.
3. For capture and editor changes, check capture while editing, Stop controls, clipboard contents, output files and preservation of originals.
4. Record which builds, automated checks and on-device tests ran. Leave untested behavior marked unverified.
