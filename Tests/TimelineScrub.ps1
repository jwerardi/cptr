# Run on an interactive Windows desktop with ffmpeg and ffprobe on PATH.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$stage = Join-Path $root ("build\scrub-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
$src = (Get-ChildItem "$root\Source\*.cs").FullName
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /main:TimelineScrubTests "/resource:$root\Stickers\Packs\Mixed.txt,cptr.Folk.Mixed.txt" "/out:$stage\Scrub.exe" @src "$PSScriptRoot\TimelineScrubTests.cs"
if ($LASTEXITCODE) { throw "Test compilation failed" }
& ffmpeg -v error -f lavfi -i "color=red:s=320x180:r=24:d=3" -f lavfi -i "color=green:s=320x180:r=24:d=4" -f lavfi -i "color=blue:s=320x180:r=24:d=3" -filter_complex "[0:v][1:v][2:v]concat=n=3:v=1:a=0" -c:v libx264 -preset ultrafast "$stage\clip.mp4"
if ($LASTEXITCODE) { throw "Fixture creation failed" }
& "$stage\Scrub.exe" "$stage\clip.mp4"
if ($LASTEXITCODE) { throw "Live timeline scrubbing failed" }
