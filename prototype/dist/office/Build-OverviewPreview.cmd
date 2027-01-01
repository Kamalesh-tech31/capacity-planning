@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
set "FRAMEWORK=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FRAMEWORK%\csc.exe" set "FRAMEWORK=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FRAMEWORK%\csc.exe" goto missing
if not exist "%FRAMEWORK%\WPF\PresentationFramework.dll" goto missing
if exist "OverviewPreview" goto exists
echo Restoring bundled Microsoft WebView2 DLLs and notices.
echo Checking source and preparing the formula catalog...
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference='Stop'; $file='OverviewPreview-Source.txt';" ^
  "$sha=[Security.Cryptography.SHA256]::Create(); $hash=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes((Resolve-Path $file).Path))).Replace('-',''); $sha.Dispose(); if($hash -ne 'b893e28453485d08eb2dd979df166f285ee01f2e335907859219f19189501b6b'){throw 'Source file changed or incomplete. Extract both original files again.'};" ^
  "$names='Audit.cs,AuditExport.cs,AuditView.cs,Breakdown.cs,Capacity.cs,Charts.cs,Dashboard.cs,Dashboard.xaml,Formulas.txt,History.cs,Imports.cs,Inference.cs,LogicRules.cs,Mapping.cs,Monthly.cs,Planner.cs,Review.cs,Scenario.cs,Workspace.cs,Overview.cs,Overview.html,FORMULAS.md,LICENSE.txt,NOTICE.txt,Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.Wpf.dll,WebView2Loader.dll'.Split(','); $parts=(Get-Content -LiteralPath $file -Raw -Encoding UTF8) -split '(?m)^===== FILE ([\w.-]+) =====\r?\n';" ^
  "if($parts.Count -ne (1+2*$names.Count)){throw 'Incorrect source file count'};" ^
  "$out=New-Item -ItemType Directory -Path OverviewPreview; $src=New-Item -ItemType Directory -Path OverviewPreview\src;" ^
  "for($i=0;$i -lt $names.Count;$i++){ $name=$names[$i]; if($parts[2*$i+1] -cne $name){throw 'Unexpected source section'}; $dir=if($name -in @('FORMULAS.md','LICENSE.txt','NOTICE.txt')){$out}else{$src}; if($name.EndsWith('.dll')){[IO.File]::WriteAllBytes((Join-Path $out.FullName $name),[Convert]::FromBase64String($parts[2*$i+2]))}else{[IO.File]::WriteAllText((Join-Path $dir.FullName $name),$parts[2*$i+2])} };" ^
  "Set-Location -LiteralPath $src.FullName; $catalog='FormulaCatalog.txt'; $files=@{};" ^
  "$records=foreach($line in Get-Content -Encoding UTF8 Formulas.txt){$p=$line.Trim().Split('|'); $method,$anchor=$p[3].Split(':',2); $file=$method.Split('.')[0]+'.cs';" ^
  "if(!$files.ContainsKey($file)){$files[$file]=Get-Content -Encoding UTF8 $file}; $code=$files[$file]; $j=0; while($j -lt $code.Length -and !$code[$j].Contains($anchor)){$j++};" ^
  "if($j -eq $code.Length -or $p.Length -ne 7){throw ('Check formula '+$p[0])}; $p[3]=$file+' L'+($j+1)+' / '+$method.Substring($method.IndexOf('.')+1); ($p -join '|')+'|'+$code[$j].Trim() };" ^
  "Set-Content -LiteralPath $catalog -Value $records -Encoding UTF8; Write-Host $records.Count 'formulas ready.'"
if errorlevel 1 goto failed
cd /d "OverviewPreview\src" || goto failed
echo Compiling Overview Preview...
"%FRAMEWORK%\csc.exe" /resource:FormulaCatalog.txt,FormulaCatalog /nologo /main:OverviewPreview /reference:..\Microsoft.Web.WebView2.Core.dll,..\Microsoft.Web.WebView2.Wpf.dll,System.Web.Extensions.dll /resource:Overview.html,Overview.html /platform:x86 /target:winexe /out:..\OverviewPreview.exe /codepage:65001 "/lib:%FRAMEWORK%\WPF" /reference:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.IO.Compression.dll,System.Xml.Linq.dll,System.Data.dll /resource:Dashboard.xaml,Dashboard.xaml Overview.cs Planner.cs Dashboard.cs Charts.cs Monthly.cs Workspace.cs Imports.cs Review.cs Scenario.cs History.cs Mapping.cs Breakdown.cs Capacity.cs LogicRules.cs Inference.cs Audit.cs AuditView.cs AuditExport.cs
if errorlevel 1 goto failed
cd ..
echo Built "%CD%\OverviewPreview.exe"
if /i "%~1"=="/build-only" goto done
start "" "%CD%\OverviewPreview.exe"
if errorlevel 1 goto failed
:done
popd
exit /b 0
:exists
echo OverviewPreview already exists. Open OverviewPreview\OverviewPreview.exe or build in a fresh folder.
goto failed
:missing
echo Windows .NET Framework with the C# compiler and WPF is required. Contact your IT team.
:failed
echo Build or launch stopped. See the message above.
if /i "%~1" neq "/build-only" pause
popd
exit /b 1
