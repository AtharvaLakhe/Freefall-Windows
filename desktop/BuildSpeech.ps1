param([Parameter(Mandatory=$true)][string]$Destination,[Parameter(Mandatory=$true)][string]$Cache)
$ErrorActionPreference='Stop'
$Cache=[IO.Path]::GetFullPath($Cache)
$dest=Join-Path ([IO.Path]::GetFullPath($Destination)) 'runtime\speech'
New-Item -ItemType Directory -Force -Path $Cache,$dest | Out-Null
function Get-SpeechDependency([string]$Uri,[string]$File,[string]$Hash){
    if(!(Test-Path -LiteralPath $File)){
        Invoke-WebRequest -UseBasicParsing -Uri $Uri -OutFile $File
    }
    if((Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash -ne $Hash){throw "Check failed for $File"}
}
Get-SpeechDependency 'https://codeload.github.com/ggml-org/whisper.cpp/tar.gz/refs/tags/v1.9.6' "$Cache\whisper-src.tgz" '7AB15DC88022D2425AD94DCFFD8ABBF1B6D7018089B4E48D6B40780738E0B445'
Get-SpeechDependency 'https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.en-q5_1.bin' "$Cache\ggml-base.en-q5_1.bin" '4baf70dd0d7c4247ba2b81fafd9c01005ac77c2f9ef064e00dcf195d0e2fdd2f'
$src="$Cache\whisper.cpp-1.9.6"
$build="$Cache\whisper-static"
tar -xf "$Cache\whisper-src.tgz" -C $Cache
if($LASTEXITCODE){throw 'Source extraction failed'}
cmake -S $src -B $build -G Ninja -DCMAKE_BUILD_TYPE=Release -DBUILD_SHARED_LIBS=OFF -DGGML_NATIVE=OFF -DGGML_OPENMP=OFF -DGGML_AVX=ON -DGGML_AVX2=ON -DGGML_AVX512=OFF -DWHISPER_BUILD_TESTS=OFF -DWHISPER_BUILD_SERVER=OFF -DCMAKE_EXE_LINKER_FLAGS=-static
if($LASTEXITCODE){throw 'CMake configuration failed'}
cmake --build $build --target whisper --parallel 5
if($LASTEXITCODE){throw 'Speech library build failed'}
g++ -O3 -std=c++17 -s -static "-I$src\include" "-I$src\ggml\include" "$PSScriptRoot\speech_worker.cpp" "$build\src\libwhisper.a" "$build\ggml\src\ggml.a" "$build\ggml\src\ggml-cpu.a" "$build\ggml\src\ggml-base.a" -o "$dest\freefall-speech.exe"
if($LASTEXITCODE){throw 'Speech worker build failed'}
Copy-Item -LiteralPath "$Cache\ggml-base.en-q5_1.bin" -Destination "$dest\base.en.bin"
Copy-Item -LiteralPath "$src\LICENSE" -Destination "$dest\whisper-cpp-LICENSE.txt"
Copy-Item -LiteralPath "$PSScriptRoot\whisper-model-LICENSE.txt" -Destination "$dest\whisper-model-LICENSE.txt"
