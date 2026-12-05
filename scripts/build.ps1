param(
  [string]$OutExe = ""
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root "src"
$assets = Join-Path $root "assets"
$cache = Join-Path $root ".build_cache"
$dist = Join-Path $root "dist"

New-Item -ItemType Directory -Force -Path $cache, $dist | Out-Null
if ([string]::IsNullOrWhiteSpace($OutExe)) {
  $OutExe = Join-Path $dist "EZ-Go-Gamer.exe"
}

# 1. Download official Microsoft.Web.WebView2 NuGet package if not cached
$wv2Ver = "1.0.4370.26"
$wv2Dir = Join-Path $cache "webview2-$wv2Ver"
if (-not (Test-Path (Join-Path $wv2Dir "lib\net462\Microsoft.Web.WebView2.WinForms.dll"))) {
  Write-Host "[1/3] Downloading Microsoft.Web.WebView2 $wv2Ver from NuGet..."
  $nupkg = Join-Path $cache "webview2.zip"
  $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$wv2Ver/microsoft.web.webview2.$wv2Ver.nupkg"
  Invoke-WebRequest -Uri $url -OutFile $nupkg -UseBasicParsing
  Expand-Archive -Path $nupkg -DestinationPath $wv2Dir -Force
}

# 2. Download hls.min.js if not cached
$hlsJs = Join-Path $cache "hls.min.js"
if (-not (Test-Path $hlsJs)) {
  Write-Host "[2/3] Downloading hls.min.js..."
  Invoke-WebRequest -Uri "https://cdn.jsdelivr.net/npm/hls.js@1.5.17/dist/hls.min.js" -OutFile $hlsJs -UseBasicParsing
}

# 3. Compile standalone single-file EXE using Windows built-in csc.exe
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
  throw "C# compiler not found at $csc. Please ensure .NET Framework 4.x is installed."
}

$coreDll = Join-Path $wv2Dir "lib\net462\Microsoft.Web.WebView2.Core.dll"
$wfDll = Join-Path $wv2Dir "lib\net462\Microsoft.Web.WebView2.WinForms.dll"
$loaderDll = Join-Path $wv2Dir "runtimes\win-x64\native\WebView2Loader.dll"
$iconIco = Join-Path $assets "app.ico"

Write-Host "[3/3] Compiling $OutExe..."
& $csc /nologo /target:winexe /platform:x64 /optimize+ `
  /win32icon:"$iconIco" `
  /out:"$OutExe" `
  /reference:System.dll `
  /reference:System.Core.dll `
  /reference:System.Drawing.dll `
  /reference:System.Windows.Forms.dll `
  /reference:System.Web.Extensions.dll `
  /reference:System.IO.Compression.dll `
  /reference:System.IO.Compression.FileSystem.dll `
  /reference:"$coreDll" `
  /reference:"$wfDll" `
  /resource:"$src\ui.html,ui.html" `
  /resource:"$hlsJs,hls.min.js" `
  /resource:"$coreDll,Microsoft.Web.WebView2.Core.dll" `
  /resource:"$wfDll,Microsoft.Web.WebView2.WinForms.dll" `
  /resource:"$loaderDll,WebView2Loader.dll" `
  "$src\Program.cs" `
  "$src\IconExtractor.cs" `
  "$src\PosterFetcher.cs" `
  "$src\SaveManager.cs" `
  "$src\GameScanner.cs" `
  "$src\LauncherForm.cs"

if ($LASTEXITCODE -ne 0) {
  throw "Compilation failed with exit code $LASTEXITCODE"
}

$fi = Get-Item $OutExe
Write-Host "Build succeeded: $($fi.FullName) ($([math]::Round($fi.Length / 1KB)) KB)"
