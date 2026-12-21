# Run from PowerShell with FFmpeg and FFprobe on PATH. No system clipboard writes.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$stage=Join-Path $root ("build/copy-"+[guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $stage | Out-Null
$sources=(Get-ChildItem "$root/Source/*.cs").FullName
& "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /codepage:65001 /main:EditorCopyTests "/resource:$root\Stickers\Packs\Mixed.txt,cptr.Folk.Mixed.txt" "/out:$stage/Copy.exe" @sources "$PSScriptRoot\EditorCopyTests.cs"
if($LASTEXITCODE){throw 'Compilation failed'}
& ffmpeg -v error -f lavfi -i "color=black:s=320x180:r=24:d=3" -f lavfi -i "sine=frequency=500:duration=3:sample_rate=48000" -af "volume=0:enable='lt(t,1)+gte(t,2)'" -c:a aac -c:v libx264 -preset ultrafast "$stage/test.mp4"
if($LASTEXITCODE){throw 'Fixture failed'}
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
try {
 $env:TEMP=$stage
 $env:TMP=$stage
 & "$stage/Copy.exe" "$stage/test.mp4"
} finally {
 $env:TEMP=$oldTemp
 $env:TMP=$oldTmp
}
if($LASTEXITCODE){throw 'Copy failed'}
# The tone exists only in the removed second. Ignore codec bleed at the seam.
function Get-ClipPeak($path,$offset,$length) {
 $log=(& ffmpeg -hide_banner -ss $offset -i $path -t $length -vn -af volumedetect -f null - 2>&1 | Out-String)
 if($log -notmatch 'max_volume: ([-0-9.]+) dB'){throw 'Could not check audio'}
 return [double]$Matches[1]
}
if((Get-ClipPeak "$stage/test.mp4" 1.2 0.5) -lt -30){throw 'Missing fixture tone'}
if((Get-ClipPeak "$stage/splice.mp4" 0 0.58) -gt -55 -or (Get-ClipPeak "$stage/splice.mp4" 0.90 0.5) -gt -55){throw 'Excised audio still present'}
$joined=& ffprobe -v error -show_entries stream=codec_name,duration -of csv "$stage/splice.mp4"
if(!($joined -match 'stream,aac,1\.50') -or !($joined -match 'stream,h264,1\.50')){throw "Splice duration mismatch $joined"}
$joined
$mp4=Get-ChildItem "$stage/cptr-clipboard/*.mp4" | Select-Object -First 1
$streams=& ffprobe -v error -show_entries stream=codec_name,duration -of csv $mp4.FullName
if($LASTEXITCODE -or !($streams -match 'stream,aac,2\.0') -or !($streams -match 'stream,h264,2\.0')){throw 'Expected two seconds of H.264 and AAC'}
$streams
