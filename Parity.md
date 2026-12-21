# cptr feature parity

Windows code lives in Source and Mac code in macOS/Sources. This baseline compares the existing Windows app with the first Mac source preview. The Mac build and runtime are unverified.

## Known gaps

| Area | Work remaining on macOS |
| --- | --- |
| Capture | Freeze the screenshot preview, resize selections from edges, and support keyboard mode switching. |
| Screenshot markup | Add crop, blur, pixelation, font and text size controls, swatches, movable toolbar and tool shortcuts. |
| Video input | Add drop support for existing videos and separate access to the last screenshot and recording. |
| Video editing | Verify video crop, trimming and section cuts. Add blur, pixelation, resizable tracks, scrolling, zoom, range selection, group timing and Match longest. Align default mark duration and verify audio preservation on export. |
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

## Optional microphone narration — verification open

Both platforms default to silent. M or the Mic button in a video overlay changes one take. Settings controls the default, including direct display shortcuts. Delayed recordings retain the choice. The recording bar indicates microphone use. A microphone must be explicitly selected in Settings. M opens setup until an input is selected. Refresh rescans inputs. The overlay shows the input name, and recordings use its saved ID without falling back to the system default. Check the resulting MP4 for an audio track when narration was requested.

- Windows build passed. The compiled DirectShow picker listed two live inputs with distinct device arguments. Tests covered setup via M, previous mic-on preferences without a device, saved IDs, duplicate labels, and filtering out video inputs. Synthetic region and display recordings with editors open produced H.264 alone or H.264 with AAC as selected. Trimmed editor copy retained two seconds of each stream. Preference migration, M and click toggles, Stop across 14 appearances, and timeline tests passed. The editor preview remains silent.
- macOS uses AVFoundation input discovery and ScreenCaptureKit device selection. Swift syntax and plist XML checks passed. This Windows host lacks the macOS SDK and runtime. Build, signing, microphone permission, capture and export still need testing there.
- Windows FFmpeg 9.1 rejected thread_queue_size before the microphone input. Removing it fixed the reproduced startup failure. A two-second live Scarlett Solo test with generated video encoded AAC and H.264 to a discarded pipe. The synthetic editor test now preserves microphone input flags. The direct mapping passed with generated sources and CPU encoding. macOS uses native ScreenCaptureKit and already forwards recording errors.
- Still verify end-to-end capture on both systems, NVIDIA capture on Windows, physical input on Mac, hot unplug, refresh, denied access, delayed capture, long recording sync and playback after editing.

## Video crop and section cuts — Mac verification open

Both editors keep crop coordinates and annotation times relative to the original. Drag a crop rectangle to keep it, drag Trim handles or use Trim start/end, and drag a red range before Cut selection. Playback skips removed ranges. Reset crop and Reset trim are independent. Undo, redo, copy and export include these edits.

- Windows x64 built. StudioTests checked layouts across 14 themes and simulated cropping, both trim handles, reverse selection, cutting, undo, redo and reset. TimelineScrub passed. EditorCopyTests verified multiple cuts on silent footage, overlapping cuts with audio, a 180 × 100 crop, mark timing after the splice and removal of the test tone. FFprobe measured matching video and AAC durations of 1.5 seconds on export and 2 seconds on the separate clipboard test. The system clipboard write was intercepted. Physical playback and hardware encoding remain unverified.
- Mac Swift syntax passed. No Apple SDK or runtime is available here. Verify crop framing, rotated footage, handles, section selection, skip playback, history, clipboard and audio sync on a Mac.

## Narrated recording frame rate — Windows hardware tested

The 30 ms DirectShow buffer alone still produced 8.5 fps. Windows now uses independent FFmpeg processes for video and microphone capture. Stop signals both and combines the streams without re-encoding. On a three-display system, two 1546 × 1174 GDI/NVENC region tests with the Scarlett Solo produced 27.1 and 27.5 fps versus a recent silent reference at 27.8 fps. Each had one gap above 100 ms. The second test used native sample timestamps. Audio started 38 ms after video and ended 0.52 s earlier. The temporary live clips were deleted.

The Windows build, synthetic input failures, temporary track cleanup, editor copy, trim and generated video recording with editors open passed. Long-duration sync, the audio tail, other devices and single-display Desktop Duplication still need verification. macOS uses ScreenCaptureKit with the same 30 fps target and queue depth in both modes. No DirectShow code applies there. Mac build and runtime comparisons require macOS.

## Verification for each change

1. Describe the shared behavior and any intentional OS differences. Apple's screenshot shortcut takeover is Mac-specific.
2. Exercise the changed workflow on both platforms, including cancellation, keyboard use and saved preferences where applicable.
3. For capture and editor changes, check capture while editing, Stop controls, clipboard contents, output files and preservation of originals.
4. Record which builds, automated checks and on-device tests ran. Leave untested behavior marked unverified.
