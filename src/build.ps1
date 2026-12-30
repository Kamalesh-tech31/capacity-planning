param([switch]$Demo)
$ErrorActionPreference = 'Stop'
$f = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
Push-Location $PSScriptRoot
try {
    # The standalone TXT export keeps all files together.
    $dest = $PSScriptRoot
    if ((Split-Path $PSScriptRoot -Leaf) -eq 'src' -and (Test-Path ..\releases\Demo)) {
        $dest = if ($Demo) { '..\releases\Demo' } else { '..' }
    }
    $options=if($Demo){'/define:DEMO',"/out:$dest\EnginePlanner-Fluent-Demo.exe"}else{"/out:$dest\EnginePlanner-Fluent.exe"}
    & "$f\csc.exe" /nologo /platform:x86 /target:winexe $options /codepage:65001 "/lib:$f\WPF" /reference:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.IO.Compression.dll,System.Xml.Linq.dll,System.Data.dll /resource:Dashboard.xaml,Dashboard.xaml Planner.cs Dashboard.cs Charts.cs Monthly.cs Workspace.cs Imports.cs Review.cs
    if ($LASTEXITCODE) { throw "Compilation failed" }
} finally { Pop-Location }



