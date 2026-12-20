# Publishing cptr

## First upload

Create an empty GitHub repository called `cptr`. Leave the README, license and .gitignore boxes unchecked. All three files are already here.

Open Git Bash or Terminal in the folder containing VERSION. If you extracted a source ZIP, initialize it first.

```bash
git init -b main
git add .
git status --short
git commit -m "Initial cptr release"
```

Connect your repository and push. Replace YOUR-ACCOUNT with your GitHub name.

```bash
git remote add origin https://github.com/YOUR-ACCOUNT/cptr.git
git push -u origin main
```

Use Git to push so the hidden `.github/workflows` directory goes with the source. Check the Actions tab for both builds. No release is published by the first push.

## Build locally

Run `bash scripts/build.sh` from the repository root. Each platform builds its own app. GitHub Actions runs both jobs on pushes to main and on pull requests.

| Host | Tools | Output |
| --- | --- | --- |
| Windows x64 | Git Bash, Windows PowerShell, .NET Framework 4.8 | `dist/windows/cptr.exe` |
| macOS 15+ | Xcode 16+ or Command Line Tools with the macOS 15 SDK | `dist/macos/cptr-macOS.zip` for Intel and Apple silicon |

On Windows you can also run `./Source/Build.ps1` in PowerShell. The build runs the shortcut and settings tests, embeds the MIT license and stamps the file version. The EXE uses the installed Windows frameworks. FFmpeg is a separate optional download for video. See [video setup](windows.md#recording-and-build).

On Mac the build checks both CPU architectures and the bundle signature. To launch the local build, run `open "$(cat macOS/build/latest.txt)"`. The Mac implementation still needs [on-device testing](../macOS/README.md#on-device-release-checks).

Run `bash scripts/source.sh` to zip the committed source. It uses Git's tracked files. Private captures and local build outputs must stay untracked. Review `git ls-files` before publishing.

## Cut a release

1. Set VERSION to the next three-part number, such as `0.1.0`. Commit and push main. Wait for both builds to pass.
2. Run `bash scripts/release.sh` to check the tag locally. Run `bash scripts/release.sh --push` when ready. This tags the commit at origin/main.
3. Open the draft under GitHub Releases. The tag must match VERSION. Both builds must finish and their SHA-256 checksums must pass before the draft is created. If the tag push failed after local tag creation, retry with `git push origin v0.1.0` using your actual tag.
4. On clean machines test the exact downloads. Check first launch, permissions, the four capture modes, Stop, double E, exports, paste, saved settings, and quitting. Check video setup on a Windows account without FFmpeg. Follow the Mac test list too.
5. For a public signed build, use the signing steps below and replace the draft assets and checksums. Describe the changes, identify any preview limitations, then click **Publish release**. Keep one download per platform plus SHA256SUMS.

## Signing

The workflow produces test builds without private signing credentials. A checksum detects a changed download. It does not identify its publisher.

**Windows** — For a signed build, use a code signing certificate installed in the current user's certificate store and put the Windows SDK's `signtool.exe` on PATH. Export `CPTR_SIGN_THUMBPRINT` in Git Bash before building. The script signs, timestamps and verifies the EXE. An unsigned preview may trigger Windows warnings.

**Mac** — For public distribution, install a Developer ID Application identity and configure a [notarytool keychain profile](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution). Export `SIGN_IDENTITY` and `NOTARY_PROFILE` before building. This signs with the hardened runtime, submits the app, staples the ticket and checks Gatekeeper before creating the final ZIP. Without these, the build is ad hoc signed for development and a downloaded copy may be blocked.

Build both from the exact tagged commit. Put the final EXE and ZIP together and run `shasum -a 256 cptr.exe cptr-macOS.zip > SHA256SUMS` on Mac or use `sha256sum` in Git Bash. Upload all three together. Keep signing keys and passwords out of Git.
