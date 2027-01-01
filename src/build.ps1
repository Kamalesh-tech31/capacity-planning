param([switch]$Demo,[switch]$Preview,[switch]$CapacityPreview,[switch]$PreviewScroll,[string]$WebOverview)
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
    if($WebOverview){
        $options=@("/out:$WebOverview\OverviewPreview.exe",'/main:OverviewPreview',
            "/reference:$WebOverview\Microsoft.Web.WebView2.Core.dll","/reference:$WebOverview\Microsoft.Web.WebView2.Wpf.dll",
            '/reference:System.Web.Extensions.dll','/resource:..\prototype\Overview.html,Overview.html','..\prototype\Overview.cs')
    }
    # Embed only reviewed expressions from this exact build, never whole source files.
    $catalog = [IO.Path]::GetTempFileName()
    $files = @{}
    $records = foreach ($line in Get-Content -Encoding UTF8 Formulas.txt) {
        $parts = $line.Trim().Split('|')
        $method,$anchor = $parts[3].Split(':',2)
        $file = $method.Split('.')[0]+'.cs'
        if (!$files.ContainsKey($file)) { $files[$file] = Get-Content -Encoding UTF8 $file }
        $code = $files[$file]
        $index = 0
        while ($index -lt $code.Length -and !$code[$index].Contains($anchor)) { $index++ }
        if ($index -eq $code.Length -or $parts.Length -ne 7) { throw "Check formula $($parts[0]) in $file ($anchor)" }
        $parts[3] = "$file L$($index+1) / "+$method.Substring($method.IndexOf('.')+1)
        ($parts -join '|')+'|'+$code[$index].Trim()
    }
    Set-Content -LiteralPath $catalog -Value $records -Encoding UTF8
    & "$f\csc.exe" "/resource:$catalog,FormulaCatalog" /nologo /platform:x86 /target:winexe $options /codepage:65001 "/lib:$f\WPF" /reference:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.IO.Compression.dll,System.Xml.Linq.dll,System.Data.dll /resource:Dashboard.xaml,Dashboard.xaml Planner.cs DemandScenario.cs Plans.cs Comparison.cs SectionImport.cs Dashboard.cs Charts.cs Monthly.cs Workspace.cs Imports.cs Review.cs Scenario.cs History.cs Mapping.cs Breakdown.cs Capacity.cs LogicRules.cs Inference.cs Audit.cs AuditView.cs AuditExport.cs
    if ($LASTEXITCODE) { throw "Compilation failed" }
} finally {
    if ($catalog) { Remove-Item -LiteralPath $catalog -ErrorAction SilentlyContinue }
    Pop-Location
}
