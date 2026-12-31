param([string]$Sdk)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=Split-Path $PSScriptRoot
if(!$Sdk){$Sdk=Join-Path $root '.bonsai\webview2.zip'}
# Microsoft.Web.WebView2 1.0.3537.50 from NuGet. No installation or package manager.
if((Get-FileHash -LiteralPath $Sdk).Hash -ne '5EA526BBD728ADDA0DA4D31219267E96460494A427E4894C4E09D9F320F4B9AA'){throw 'Unexpected SDK file'}
$out=Join-Path $root 'releases\OverviewPreview'
$packages=Join-Path $root 'releases\Packages'
[void][IO.Directory]::CreateDirectory($out)
[void][IO.Directory]::CreateDirectory($packages)
$zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Sdk).Path)
try{
    foreach($item in 'lib/net462/Microsoft.Web.WebView2.Core.dll','lib/net462/Microsoft.Web.WebView2.Wpf.dll','runtimes/win-x86/native/WebView2Loader.dll','LICENSE.txt','NOTICE.txt'){
        [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($item),(Join-Path $out (Split-Path $item -Leaf)), $true)
    }
} finally {$zip.Dispose()}
& "$root\src\build.ps1" -WebOverview $out
Copy-Item "$PSScriptRoot\Readme.txt" $out
$files='OverviewPreview.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','WebView2Loader.dll','Readme.txt','LICENSE.txt','NOTICE.txt'
Compress-Archive -LiteralPath ($files | ForEach-Object {Join-Path $out $_}) -DestinationPath "$packages\OverviewPreview.zip" -Force
