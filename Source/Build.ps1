$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$version = (Get-Content "$root\VERSION" -Raw).Trim()
if ($version -notmatch '^\d{1,4}\.\d{1,4}\.\d{1,4}$') {throw "Invalid VERSION"}
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $compiler)) {throw "Install .NET Framework 4.8 on Windows x64."}
$stage = Join-Path $root "build\windows-$([guid]::NewGuid().ToString('N'))"
$dist = Join-Path $root "dist\windows"
New-Item -ItemType Directory -Force $stage,$dist | Out-Null
Push-Location $PSScriptRoot
try {
 $metadata = "$stage\Version.cs"
 @"
using System.Reflection;
[assembly:AssemblyVersion("$version.0")]
[assembly:AssemblyFileVersion("$version.0")]
[assembly:AssemblyInformationalVersion("$version")]
[assembly:AssemblyCopyright("Copyright (c) 2026 cptr contributors. MIT License.")]
"@ | Set-Content $metadata -Encoding UTF8
 $sources = @('Cptr.cs','Markup.cs','Video.cs','Theme.cs','Icons.cs','Stickers.cs','Elements.cs',$metadata)
 $flags = @('/nologo','/optimize+','/platform:x64','/codepage:65001',"/resource:$root\LICENSE,cptr.LICENSE")
 foreach ($sticker in Get-ChildItem "$root\Stickers" -Filter '*.png') {
  $flags += "/resource:$($sticker.FullName),cptr.Stickers.$($sticker.Name)"
 }
 # A response file keeps the sticker paths below the Windows command line limit.
 $resources = Get-ChildItem "$root\Stickers\Packs" -Recurse -File | ForEach-Object {
  $name = $_.FullName.Substring("$root\Stickers\Packs\".Length).Replace('\','/')
  '/resource:"' + $_.FullName + '","cptr.Folk.' + $name + '"'
 }
 $resources | Set-Content "$stage\packs.rsp" -Encoding UTF8
 $flags += "@$stage\packs.rsp"
 & $compiler @flags /target:exe /main:RecentEditTests "/out:$stage\Tests.exe" @sources "$root\Tests\RecentEditTests.cs" "$root\Tests\StickerTests.cs" "$root\Tests\ElementTests.cs"
 if ($LASTEXITCODE) {throw 'Test compilation failed'}
 & "$stage\Tests.exe"
 if ($LASTEXITCODE) {throw 'Tests failed'}
 $exe = "$stage\cptr.exe"
 & $compiler @flags /target:winexe /win32icon:cptr.ico "/out:$exe" @sources
 if ($LASTEXITCODE) {throw 'Compilation failed'}
 if ($env:CPTR_SIGN_THUMBPRINT) {
  $sign = (Get-Command signtool.exe -ErrorAction Stop).Source
  & $sign sign /sha1 $env:CPTR_SIGN_THUMBPRINT /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 $exe
  if ($LASTEXITCODE) {throw 'Signing failed'}
  & $sign verify /pa $exe
  if ($LASTEXITCODE) {throw 'Signature verification failed'}
 } else {Write-Warning 'Unsigned Windows preview'}
 if ((Get-Item $exe).VersionInfo.FileVersion -ne "$version.0") {throw 'Incorrect file version'}
 Copy-Item -LiteralPath $exe -Destination "$dist\cptr.exe" -Force
 $sha = [Security.Cryptography.SHA256]::Create()
 try {
  $bytes = $sha.ComputeHash([IO.File]::ReadAllBytes("$dist\cptr.exe"))
  $hash = [BitConverter]::ToString($bytes).Replace('-','').ToLowerInvariant()
 } finally { $sha.Dispose() }
 [IO.File]::WriteAllText("$dist\cptr.exe.sha256", "$hash  cptr.exe`n", [Text.Encoding]::ASCII)
 Write-Host "Built cptr $version at $dist\cptr.exe"
} finally {Pop-Location}
