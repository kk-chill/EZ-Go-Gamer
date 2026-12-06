param(
  [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root "src"
$assets = Join-Path $root "assets"
$cache = Join-Path $root ".build_cache"
$dist = Join-Path $root "dist"

New-Item -ItemType Directory -Force -Path $cache, $dist | Out-Null
if ([string]::IsNullOrWhiteSpace($OutDir)) {
  $OutDir = Join-Path $dist "EZ-Go-Gamer"
}
if (Test-Path $OutDir) {
  Remove-Item -Recurse -Force $OutDir
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# 1. Download official Microsoft.Web.WebView2 NuGet package if not cached
$wv2Ver = "1.0.4370.26"
$wv2Dir = Join-Path $cache "webview2-$wv2Ver"
if (-not (Test-Path (Join-Path $wv2Dir "lib\net462\Microsoft.Web.WebView2.WinForms.dll"))) {
  Write-Host "[1/4] Downloading Microsoft.Web.WebView2 $wv2Ver from NuGet..."
  $nupkg = Join-Path $cache "webview2.zip"
  $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$wv2Ver/microsoft.web.webview2.$wv2Ver.nupkg"
  Invoke-WebRequest -Uri $url -OutFile $nupkg -UseBasicParsing
  Expand-Archive -Path $nupkg -DestinationPath $wv2Dir -Force
}

# 2. Download hls.min.js if not cached
$hlsJs = Join-Path $cache "hls.min.js"
if (-not (Test-Path $hlsJs)) {
  Write-Host "[2/4] Downloading hls.min.js..."
  Invoke-WebRequest -Uri "https://cdn.jsdelivr.net/npm/hls.js@1.5.17/dist/hls.min.js" -OutFile $hlsJs -UseBasicParsing
}

# 3. Compile clean Windows EXE (no embedded binary DLLs, includes AssemblyInfo + app.manifest)
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
  throw "C# compiler not found at $csc. Please ensure .NET Framework 4.x is installed."
}

$coreDll = Join-Path $wv2Dir "lib\net462\Microsoft.Web.WebView2.Core.dll"
$wfDll = Join-Path $wv2Dir "lib\net462\Microsoft.Web.WebView2.WinForms.dll"
$loaderDll = Join-Path $wv2Dir "runtimes\win-x64\native\WebView2Loader.dll"
$iconIco = Join-Path $assets "app.ico"
$manifest = Join-Path $src "app.manifest"
$outExe = Join-Path $OutDir "EZ-Go-Gamer.exe"

Write-Host "[3/4] Compiling $outExe..."
& $csc /nologo /target:winexe /platform:x64 /optimize+ `
  /win32icon:"$iconIco" `
  /win32manifest:"$manifest" `
  /out:"$outExe" `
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
  "$src\AssemblyInfo.cs" `
  "$src\Program.cs" `
  "$src\IconExtractor.cs" `
  "$src\PosterFetcher.cs" `
  "$src\SaveManager.cs" `
  "$src\GameScanner.cs" `
  "$src\LauncherForm.cs"

if ($LASTEXITCODE -ne 0) {
  throw "Compilation failed with exit code $LASTEXITCODE"
}

# Copy authentic Microsoft-signed WebView2 runtime DLLs alongside the EXE
Copy-Item -Path $coreDll, $wfDll, $loaderDll -Destination $OutDir -Force

# 4. Package portable ZIP & generate SHA256 checksum
$zipPath = Join-Path $dist "EZ-Go-Gamer-win-x64.zip"
$shaPath = Join-Path $dist "EZ-Go-Gamer-win-x64.zip.sha256"
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }

Write-Host "[4/4] Packaging $zipPath..."
Compress-Archive -Path (Join-Path $OutDir "*") -DestinationPath $zipPath -CompressionLevel Optimal
$hash = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path $shaPath -Value "$hash  EZ-Go-Gamer-win-x64.zip" -Encoding Ascii

$exeInfo = Get-Item $outExe
$zipInfo = Get-Item $zipPath
Write-Host "Build succeeded!"
Write-Host "  EXE : $($exeInfo.FullName) ($([math]::Round($exeInfo.Length / 1KB)) KB)"
Write-Host "  ZIP : $($zipInfo.FullName) ($([math]::Round($zipInfo.Length / 1KB)) KB)"
Write-Host "  SHA256: $hash"
