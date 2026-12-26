param(
    [ValidateSet('Windows','Android','Both')][string]$Platform='Both',
    [string]$Unity='C:\Program Files\Unity\Hub\Editor\2022.3.62f1c1\Editor\Unity.exe',
    [ValidatePattern('^Studio(-[a-zA-Z0-9]+)?$')][string]$WorkName='Studio',
    [switch]$PrepareOnly
)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
$work=Join-Path $PWD $WorkName
$base='Assets/HotFix/BusinessLogic'
$module="$base/DigitalHuman"
if(!(Test-Path "UnityProject/$module/_Resources/Portrait.unity")){throw 'Generate Portrait scene first'}
if(Test-Path "$work/Temp/UnityLockfile"){
    # An aborted batch build can leave a stale file. An active editor holds it open.
    try { [IO.File]::Open("$work/Temp/UnityLockfile","Open","ReadWrite","None").Dispose() }
    catch { throw "Close the build project before syncing: $work" }
}
if(!(Test-Path "$work/ProjectSettings/ProjectVersion.txt")){
    if((Test-Path $work) -and (Get-ChildItem -LiteralPath $work -Force | Select-Object -First 1)){
        throw "Refusing to overwrite a non-empty directory without Unity project settings: $work"
    }
    New-Item -ItemType Directory -Force -Path $work | Out-Null
    Copy-Item -LiteralPath "$PSScriptRoot/BuildTemplate/ProjectSettings" -Destination $work -Recurse
}
foreach($part in 'Assets','Packages'){
    robocopy "$PSScriptRoot/BuildTemplate/$part" "$work/$part" /E /NP /NJH /NJS /NFL /NDL /R:1 /W:1
    if($LASTEXITCODE -ge 8){throw "Build template copy failed: $part"}
}
$shared="$base/Common/UIComponents"
New-Item -Type Directory -Force "$work/$shared", "$work/$module", Builds | Out-Null
foreach ($item in 'CustomImage.cs','CustomButton.cs'){
    Copy-Item -LiteralPath "UnityProject/$shared/$item","UnityProject/$shared/$item.meta" -Destination "$work/$shared" -Force
}
robocopy "UnityProject/$module" "$work/$module" /E /NP /NJH /NJS /NFL /NDL /R:1 /W:1
if($LASTEXITCODE -ge 8){throw 'Module copy failed'}
robocopy UnityProject/Packages/com.github.homuler.mediapipe "$work/Packages/com.github.homuler.mediapipe" /E /NP /NJH /NJS /NFL /NDL /R:1 /W:1
if($LASTEXITCODE -ge 8){throw 'Package copy failed'}
if($PrepareOnly){Write-Output "Prepared $work"; return}
function Invoke-PortraitBuild([string]$target) {
    $log=Join-Path $PWD "$target.log"
    $params="-batchmode -nographics -projectPath `"$work`" -buildTarget $target -executeMethod DigitalHuman.Editor.PortraitBuilder.Build -logFile `"$log`" -quit"
    $p=Start-Process -WindowStyle Hidden -FilePath $Unity -ArgumentList $params -PassThru -Wait
    Get-Content $log -Tail 10
    if($p.ExitCode -ne 0){throw "Unity failed with exit code $($p.ExitCode), see $log"}
}

if($Platform -ne 'Windows'){Invoke-PortraitBuild Android}
if($Platform -ne 'Android'){
    & "$PSScriptRoot/WindowsVoice/prepare.ps1"
    Invoke-PortraitBuild Win64
    $voice=Join-Path $PWD "Builds/Windows/VoiceService"
    New-Item -ItemType Directory -Force $voice | Out-Null
    Copy-Item -LiteralPath 'Models/ggml-small-q5_1.bin','Models/ggml-silero-v5.1.2.bin',"$PSScriptRoot/WindowsVoice/PrismWhisper.dll","$PSScriptRoot/WindowsVoice/LICENSE.txt" -Destination $voice -Force
    # Retire the three generated legacy service files on upgrades.
    foreach($file in 'dialogue.py','voice_local.py','read_aloud.ps1'){
        $legacy=Join-Path $voice $file
        if(Test-Path -LiteralPath $legacy -PathType Leaf){Remove-Item -LiteralPath $legacy}
    }
}



