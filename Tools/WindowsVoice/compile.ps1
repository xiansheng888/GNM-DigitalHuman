$ErrorActionPreference='Stop'
$root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$work=Join-Path $root 'Builds\NativeVoice'
$src=Join-Path $work 'whisper.cpp'
$build=Join-Path $work 'out'
$cmake='C:\Program Files\Microsoft Visual Studio\2022\Community\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'
if (!(Test-Path $cmake)) { $cmake='cmake.exe' }
if (!(Test-Path "$src\.git")) {
    git clone --depth 1 --branch v1.8.2 https://github.com/ggml-org/whisper.cpp.git $src
    if($LASTEXITCODE){throw 'whisper.cpp download failed'}
}
if ((git -C $src rev-parse HEAD) -ne '4979e04f5dcaccb36057e059bbaed8a2f5288315') {throw 'Unexpected whisper.cpp revision'}
& $cmake -S $PSScriptRoot -B $build -G 'Visual Studio 17 2022' -A x64 "-DWHISPER_SOURCE=$src"
if($LASTEXITCODE){throw 'CMake configure failed'}
& $cmake --build $build --config Release --target PrismWhisper --parallel 4
if($LASTEXITCODE){throw 'Native voice build failed'}
Copy-Item "$build\Release\PrismWhisper.dll" $PSScriptRoot -Force
