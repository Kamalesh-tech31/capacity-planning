# Engine Planner Overview preview

The office package is `releases/Packages/OverviewPreview.zip`. Extract it and follow [Readme.txt](Readme.txt). The main planner stays at the root and builds independently.

## Rebuild on a development PC

Use PowerShell 7 on Windows with .NET Framework and the [Microsoft WebView2 SDK 1.0.3537.50](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3537.50). Download the original NuGet package and provide the path to the downloaded file.

```powershell
./prototype/package.ps1 -Sdk C:\Downloads\microsoft.web.webview2.1.0.3537.50.nupkg
```

The script verifies the pinned package hash and bundles the x86 loader, managed assemblies and notices. It builds a separate entry point that uses the main monthly engine and annual net balances. The embedded UI uses only fictional data. Growth and shift scenarios are calculated in memory at startup. Changing shifts applies to the selected line across all months, with other lines at two shifts.

For a smoke test, run the extracted executable with `--check` in a writable test directory. It checks all line scenarios, switches periods and captures `overview-preview.png` on success or writes `overview-error.txt` on failure.
