# Compile SDRLink en un seul exe autonome, avec le compilateur C# fourni avec Windows (.NET Framework 4.x).
param([string]$Out = 'dist')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$pkg  = Join-Path $root 'packages\webview2'
$bin  = Join-Path $root $Out
$csc  = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'

if (-not (Test-Path $pkg)) {
    New-Item -ItemType Directory -Force (Join-Path $root 'packages') | Out-Null
    $zip = Join-Path $root 'packages\webview2.zip'
    Invoke-WebRequest -UseBasicParsing 'https://www.nuget.org/api/v2/package/Microsoft.Web.WebView2/1.0.2903.40' -OutFile $zip
    Expand-Archive -Force $zip $pkg
}

$lib    = Join-Path $pkg 'lib\net462'
$core   = Join-Path $lib 'Microsoft.Web.WebView2.Core.dll'
$wf     = Join-Path $lib 'Microsoft.Web.WebView2.WinForms.dll'
$loader = Join-Path $pkg 'runtimes\win-x86\native\WebView2Loader.dll'
$ico    = Join-Path $root 'src\SDRLink.ico'   # fabriquée par tools\makeicon.ps1
$fdv    = Join-Path $root 'native\sdrlink_freedv.dll.gz'   # décodeur FreeDV, fabriqué par native\build-freedv.ps1
$digi   = Join-Path $root 'native\sdrlink_digi.dll.gz'     # FT8/FT4/FT2 (ft8_lib) et Olivia/Contestia (Jalocha), fabriqué par native\build-digi.ps1
$lidA   = Join-Path $root 'native\sdrlink_lid_avx2.dll.gz'   # détection de langue du scan (whisper.cpp, MIT), fabriquée par native\build-whisper.ps1
$lidS   = Join-Path $root 'native\sdrlink_lid_sse.dll.gz'    # la même pour les processeurs sans AVX2
$jsc    = Join-Path $root 'data\js8jsc.bin.gz'               # dictionnaire de compression du texte JS8 (repris de PhoneSDRLink)
$voix   = Join-Path $root 'data\F5PBG.voix'                  # voix enregistrée F5PBG (1.90), 1931 mots, fabriquée par HamRadioLink (--voix=)
$mots   = Join-Path $root 'data\voix-mots.txt'               # mots dits par la voix, une colonne par langue
$c0c64  = Join-Path $root 'vendor\com0com\Setup_com0com_v3.0.0.0_W7_x64_signed.exe'   # com0com (port COM virtuel, 1.49), installateurs signés non modifiés
$c0c86  = Join-Path $root 'vendor\com0com\Setup_com0com_v3.0.0.0_W7_x86_signed.exe'
# Reconnaissance vocale de Windows (commande vocale du scan, 1.52) : dans le GAC de .NET 4, présente sur tout Windows.
$speech = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Speech\v4.0_4.0.0.0__31bf3856ad364e35\System.Speech.dll'

New-Item -ItemType Directory -Force $bin | Out-Null
# Anciennes DLL posées à côté de l'exe : plus nécessaires.
Remove-Item (Join-Path $bin '*.dll') -ErrorAction SilentlyContinue

$sources = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
& $csc /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 `
    "/out:$bin\SDRLink.exe" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Device.dll /r:System.Security.dll "/r:$speech" "/r:$core" "/r:$wf" `
    "/resource:$core,Microsoft.Web.WebView2.Core.dll" `
    "/resource:$wf,Microsoft.Web.WebView2.WinForms.dll" `
    "/resource:$loader,WebView2Loader.dll" `
    "/resource:$ico,SDRLink.ico" "/win32icon:$ico" `
    "/resource:$fdv,sdrlink_freedv.dll.gz" `
    "/resource:$digi,sdrlink_digi.dll.gz" `
    "/resource:$jsc,js8jsc.bin.gz" `
    "/resource:$voix,mots-F5PBG" `
    "/resource:$mots,voix-mots.txt" `
    "/resource:$lidA,sdrlink_lid_avx2.dll.gz" `
    "/resource:$lidS,sdrlink_lid_sse.dll.gz" `
    "/resource:$c0c64,com0com-x64.exe" `
    "/resource:$c0c86,com0com-x86.exe" `
    $sources
if ($LASTEXITCODE -ne 0) { throw "Échec de la compilation" }
Write-Host "OK : $bin\SDRLink.exe (autonome)"
