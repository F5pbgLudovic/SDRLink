# Compile la DLL de détection de langue du scan de SDRLink (1.74) : whisper.cpp (MIT, ggml-org) + native\whisper\sdrlink_lid.cpp,
# en 32 bits comme SDRLink.exe, avec LLVM-MinGW (tools\install-toolchain.ps1) et CMake (cmake.org).
# Deux variantes : AVX2 (processeurs depuis 2013 environ, rapide) et SSE (tous les processeurs) ; SDRLink choisit au lancement.
# Les sources de whisper.cpp (version $Tag) sont téléchargées dans native\out\whisper.cpp (hors dépôt).
# Résultat : native\sdrlink_lid_avx2.dll.gz et native\sdrlink_lid_sse.dll.gz (build.ps1 les embarque), à refaire seulement si
# sdrlink_lid.cpp ou la version de whisper.cpp changent.
param([string]$Tag = 'v1.9.6')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$cc = Get-ChildItem (Join-Path $root 'toolchain') -Filter 'i686-w64-mingw32-clang.exe' -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $cc) { throw 'LLVM-MinGW absent : lancer tools\install-toolchain.ps1' }
$bin = $cc.DirectoryName
$cxx = Join-Path $bin 'i686-w64-mingw32-clang++.exe'
$make = Join-Path $bin 'mingw32-make.exe'
$cmake = (Get-Command cmake -ErrorAction SilentlyContinue).Source
if (-not $cmake) { $cmake = 'C:\Program Files\CMake\bin\cmake.exe' }
$out = Join-Path $PSScriptRoot 'out'
$src = Join-Path $out 'whisper.cpp'
if (-not (Test-Path (Join-Path $src 'include\whisper.h'))) {
  New-Item -ItemType Directory -Force $out | Out-Null
  & git clone -q --depth 1 --branch $Tag https://github.com/ggml-org/whisper.cpp $src
  if ($LASTEXITCODE -ne 0) { throw 'téléchargement de whisper.cpp impossible' }
}
$env:PATH = $bin + ';' + $env:PATH

function Build([string]$name, [string[]]$isa) {
  $b = Join-Path $out ('whisper-' + $name)
  $flags = @('-DCMAKE_BUILD_TYPE=Release', '-G', 'MinGW Makefiles', "-DCMAKE_MAKE_PROGRAM=$make",
    "-DCMAKE_C_COMPILER=$($cc.FullName)", "-DCMAKE_CXX_COMPILER=$cxx", '-DCMAKE_SYSTEM_NAME=Windows', '-DCMAKE_SYSTEM_PROCESSOR=i686',
    '-DBUILD_SHARED_LIBS=OFF', '-DGGML_NATIVE=OFF', '-DGGML_OPENMP=OFF', '-DGGML_BACKEND_DL=OFF', '-DGGML_CPU_ALL_VARIANTS=OFF',
    '-DWHISPER_BUILD_EXAMPLES=OFF', '-DWHISPER_BUILD_TESTS=OFF', '-DWHISPER_BUILD_SERVER=OFF', '-DWHISPER_SDL2=OFF', '-DWHISPER_CURL=OFF') + $isa
  & $cmake -S $src -B $b @flags | Out-Null
  if ($LASTEXITCODE -ne 0) { throw "cmake ($name) : code $LASTEXITCODE" }
  & $cmake --build $b --config Release -j 8 --target whisper
  if ($LASTEXITCODE -ne 0) { throw "compilation ($name) : code $LASTEXITCODE" }
  # Noms selon la version de CMake/ggml : libwhisper.a, ggml.a ou libggml.a, etc.
  $libs = Get-ChildItem $b -Recurse -Filter '*.a'
  $order = @('whisper', 'ggml', 'ggml-cpu', 'ggml-base') | ForEach-Object { $n = $_; ($libs | Where-Object { $_.Name -eq "lib$n.a" -or $_.Name -eq "$n.a" } | Select-Object -First 1).FullName }
  if (@($order | Where-Object { $_ }).Count -ne 4) { throw "bibliothèques de whisper.cpp introuvables ($name)" }
  $dll = Join-Path $out ('sdrlink_lid_' + $name + '.dll')
  $isaCc = @()
  foreach ($f in $isa) { if ($f -eq '-DGGML_AVX2=ON') { $isaCc += @('-mavx2', '-mfma', '-mf16c') } }
  & $cxx -shared -O2 -std=c++17 @isaCc ('-I' + (Join-Path $src 'include')) ('-I' + (Join-Path $src 'ggml\include')) (Join-Path $PSScriptRoot 'whisper\sdrlink_lid.cpp') `
    '-Wl,--start-group' @order '-Wl,--end-group' -o $dll -static '-Wl,--kill-at' -s
  if ($LASTEXITCODE -ne 0) { throw "édition de liens ($name) : code $LASTEXITCODE" }
  "OK : $dll ({0:N0} octets)" -f (Get-Item $dll).Length
  $gz = Join-Path $PSScriptRoot ('sdrlink_lid_' + $name + '.dll.gz')
  $in = [IO.File]::OpenRead($dll)
  $fs = [IO.File]::Create($gz)
  $z = New-Object IO.Compression.GZipStream($fs, [IO.Compression.CompressionLevel]::Optimal)
  $in.CopyTo($z); $z.Dispose(); $fs.Dispose(); $in.Dispose()
  "OK : $gz ({0:N0} octets)" -f (Get-Item $gz).Length
}

Build 'avx2' @('-DGGML_SSE42=ON', '-DGGML_AVX=ON', '-DGGML_AVX2=ON', '-DGGML_FMA=ON', '-DGGML_F16C=ON', '-DGGML_BMI2=OFF', '-DGGML_AVX512=OFF')
Build 'sse' @('-DGGML_SSE42=OFF', '-DGGML_AVX=OFF', '-DGGML_AVX2=OFF', '-DGGML_FMA=OFF', '-DGGML_F16C=OFF', '-DGGML_BMI2=OFF', '-DGGML_AVX512=OFF')
