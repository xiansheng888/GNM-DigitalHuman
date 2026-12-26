# Models and library for a 64-bit Windows player. No Python at build or runtime.
$ErrorActionPreference='Stop'
$root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
function Install-PrismVoiceModel([string]$name, [string]$repository, [string]$hash) {
    $model=Join-Path $root "Models\$name"
    if (!(Test-Path -LiteralPath $model)) {
        New-Item -ItemType Directory -Force (Split-Path $model -Parent) | Out-Null
        $part="$model.part"
        curl.exe -fsSL --retry 2 --max-time 900 "https://huggingface.co/$repository/resolve/main/$($name)?download=true" -o $part
        if($LASTEXITCODE -or (Get-FileHash -LiteralPath $part).Hash -ne $hash){throw "Download or checksum failed: $name"}
        Move-Item -LiteralPath $part -Destination $model
    }
    if ((Get-FileHash -LiteralPath $model).Hash -ne $hash){throw "Invalid model: $name"}
}
Install-PrismVoiceModel 'ggml-small-q5_1.bin' 'ggerganov/whisper.cpp' 'ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb'
Install-PrismVoiceModel 'ggml-silero-v5.1.2.bin' 'ggml-org/whisper-vad' '29940d98d42b91fbd05ce489f3ecf7c72f0a42f027e4875919a28fb4c04ea2cf'
if (!(Test-Path "$PSScriptRoot\PrismWhisper.dll")) { & "$PSScriptRoot\compile.ps1" }
