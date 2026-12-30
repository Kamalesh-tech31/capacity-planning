param([switch]$Demo,[switch]$Preview,[switch]$CapacityPreview,[switch]$PreviewScroll)
$ErrorActionPreference = 'Stop'
$f = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
Push-Location $PSScriptRoot
try {
    # The standalone TXT export keeps all files together.
    $dest = $PSScriptRoot
    if ((Split-Path $PSScriptRoot -Leaf) -eq 'src' -and (!$Demo -or (Test-Path ..\releases\Demo))) {
        $dest = if ($Demo) { '..\releases\Demo' } else { '..' }
    }
    $options=if($Demo){'/define:DEMO',"/out:$dest\EnginePlanner-Fluent-Demo.exe"}else{"/out:$dest\EnginePlanner.exe"}
    if($Preview -and !$Demo){$options="/out:$dest\EnginePlanner-Breakdown.exe"}
    if($CapacityPreview -and !$Demo){$options="/out:$dest\EnginePlanner-Capacity.exe"}
    if($PreviewScroll -and !$Demo){$options="/out:$dest\EnginePlanner.exe"}
    & "$f\csc.exe" /nologo /platform:x86 /target:winexe $options /codepage:65001 "/lib:$f\WPF" /reference:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.IO.Compression.dll,System.Xml.Linq.dll,System.Data.dll /resource:Dashboard.xaml,Dashboard.xaml Planner.cs Dashboard.cs Charts.cs Monthly.cs Workspace.cs Imports.cs Review.cs Scenario.cs History.cs Mapping.cs Breakdown.cs Capacity.cs LogicRules.cs
    if ($LASTEXITCODE) { throw "Compilation failed" }
} finally { Pop-Location }
