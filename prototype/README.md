# Engine Planner | Capacity review

**[Standalone HTML](dist/Capacity-Studio.html)** · **[Windows ZIP](dist/OverviewPreview.zip)** · [Office instructions](Readme.txt)

Download the HTML and open it in a modern browser, or extract the entire ZIP and open OverviewPreview.exe on Windows with WebView2. Both work offline and use the same fictional scenarios. The main planner remains independent. No npm, chart libraries, web fonts or external services are used.

![Capacity review with the October shortfall marked on the graph](dist/Overview.png)

## A two-minute team walkthrough

1. Start on H North at PNR. In October, demand is 4,066 engines. The installed limit is 3,200. The hatched area marks unmet demand after transfers.
2. Open **Demand flow** to follow 3,200 local engines and 64 transferred from South. The remaining shortfall is **802**.
3. Choose **Try 3 shifts** to see the shortfall clear and a surplus of 334 engines appear. The scenario changes the selected line for every month. Other lines remain at two shifts.
4. Open **Growth map** and select a cell to see how demand changes the result. Choose **Annual** to net the months using the FY27.4 planning rules. Individual months can still have shortfalls.
5. Choose **Present charts** to hide the editing controls. Use the left and right arrow keys to move between views. Escape restores the overview.

## Rebuild

The development machine uses PowerShell 7, .NET Framework and the existing WebView2 1.0.3537.50 SDK archive. The packager checks the archive hash. It writes the EXE, required DLLs and notices to releases/OverviewPreview and the transfer ZIP to releases/Packages.

```powershell
./prototype/package.ps1 -Sdk C:\Downloads\microsoft.web.webview2.1.0.3537.50.nupkg
```

Extract the package to an empty writable folder. Run `OverviewPreview.exe --check --gallery` there to check the scenarios, render the charts at six widths and write the generated Capacity-Studio.html and preview images. The editable HTML template in this directory receives its data from Overview.cs at runtime.
