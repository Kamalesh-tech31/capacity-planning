# Engine Planner · Fluent

Internal FY27 capacity planner for Windows. The application checks monthly machining, supplier limits and assembly capacity for LCV, Auto and PSB demand. It runs offline and keeps changes in memory.

**Confidential.** The source, tests and planning guide contain internal model names, business rules and forecast figures. Keep the repository private. Store operational workbooks and presentations outside version control.

## Build and run

Use Windows PowerShell on an approved Windows PC with the .NET Framework 4.x compiler and WPF. The build uses the installed Microsoft compiler and does not restore packages. The x86 application uses Microsoft Jet 4.0 for legacy XLS imports.

From the repository root, run the following commands for a demo with synthetic data.

```powershell
New-Item -ItemType Directory -Force -Path .\releases\Demo | Out-Null
Copy-Item -LiteralPath .\Sample-Demand.xls -Destination .\releases\Demo
.\src\build.ps1 -Demo
.\releases\Demo\EnginePlanner-Fluent-Demo.exe
```

For the internal edition, keep the same folder structure and place the approved `Volume inputs.xlsx` in the repository root. Run the following commands.

```powershell
.\src\build.ps1
.\EnginePlanner-Fluent.exe
```

Use **Import files** to select the FY27 demand PPTX. Review the category totals, choose a PSB priority and apply the plan. Import a separate Excel Capacity sheet to replace limits while keeping demand. Only the synthetic demand sample is included here.

## Project files

- [Calculation guide](docs/plans/2026-12-30-fy27-engine-logic.md) covers input formats, routing, priorities, shifts and monthly acceptance figures.
- [Source](src/) contains the C# planner, importers, WPF interface and build script.
- [Single-file source export](releases/EnginePlanner-Source.txt) includes PowerShell restoration instructions for an authorized offline PC.
