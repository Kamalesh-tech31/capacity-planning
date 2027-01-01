# Engine Planner | Demand vs capacity

Extract the folder to a writable local directory. Open Windows Command Prompt in the folder containing `Run.cmd`. Close any earlier instance of EnginePlanner-Compare.exe before rebuilding.

| Command | Result |
|---|---|
| `Run.cmd demo` | Runs seven test phases and opens an isolated synthetic example. Close the demo to finish the build. Demo changes are discarded. |
| `Run.cmd test` | Runs the same checks and builds the app without opening a planner window. |
| `Run.cmd` | Runs the checks, builds EnginePlanner-Compare.exe and starts the planner with your existing local history. |

Use 64-bit Windows with desktop .NET Framework 4.8 and Windows PowerShell. The launcher uses the Framework C# compiler. It installs no packages. A failed test stops the launch and prints the failed check. After a successful build, open EnginePlanner-Compare.exe directly for normal use.

## Check the chart

The demo opens **A North · PNR** in November with two shifts and zero growth. Scroll to **Demand vs capacity**. Compare is in the top right of that card. Try it with the sidebar expanded and collapsed.

| November synthetic example | Deep blue 6+6 | Navy 9+3 | Light blue 3+9 |
|---|---:|---:|---:|
| Local demand in A6-equivalent slots | 1,139 | 1,006 | 1,193 |
| Incoming IUT in engines | 39 | 0 | 18 |
| Installed capacity in slots | 1,100 | 1,100 | 1,100 |

Switch **Compare** off. Use the top dropdown to select **6+6**. The chart shows only that plan. Switch Compare on, tick **9+3** and apply. Choose **Edit**, tick **3+9** and apply again. Bars appear in that order. Unticking and rechecking a category sends it to the end. Each plan keeps its own shade of blue when the baseline or selection order changes. The purple line marks the shared capacity. The selected month, cards, coverage and inference continue to describe the baseline. Changing the baseline clears comparisons.

Red shows unmet demand after transfers, including shortfalls below 10%. Light green shows unused capacity after transfers. Yellow shows modelled inter-unit transfer (IUT). Incoming work covers part of local demand. Outgoing work sits above local demand and uses the sender's capacity. The printed number always represents local demand. Hover for actual or projection status and transfer quantities. Zero transfers have no yellow segment. A-Series bar heights use equivalent slots and tooltips give transfers in engines. The annual chart adds the two directions independently. It never adds transfers to the displayed annual demand.

The annual bar uses the same net balance as the annual cards. The November demo shows a 94-slot surplus for 9+3 and a 75-slot shortfall for 3+9. In the supplied annual H North example, 31,752 local engines (light blue for 3+9) + 16,959 incoming (yellow) + 21,974 shortfall (red) = 70,685 demand. The capacity line stays at 31,752.

## Import and history

- Both **Import demand** and **Update capacity** accept Excel or editable PowerPoint tables. Use the files under `tests\Samples` for the exact headers. Import capacity first on a new PC. Review the values before accepting.
- For demand, choose the category and use a complete April 2026 through March 2027 plan. The first 3, 6 or 9 months of 3+9, 6+6 or 9+3 are actuals from that file. Actuals are locked. Growth only affects projections. An ambiguous filename requires the planner to select the correct category. Demand, Rolling, MPB and Corporate use the existing 12-month projection format.
- The selector lists the newest classified import per category. Earlier imports and unclassified files remain in **Revision History**. Identify an old plan there to add it to the selector. The application leaves historical files intact. Legacy standalone actuals are excluded from the interface.
- The demand presentation can contain one editable monthly table or the existing supported planning deck. Capacity presentations use the five practice headers on every table. Use unmerged cells. A picture of a table cannot supply values. Standard files are .xlsx and .pptx. Legacy .ppt conversion requires local LibreOffice and .xls uses the existing 32-bit Jet provider. Field mapping and combined workbook mode require .xlsx.
- Use trusted local files under 25 MB. The planner retains the existing Windows-user local storage and access model. Practice data is synthetic. Confirm plant dispatch rules before operational use.

## Test coverage

| Phase | Automated Windows checks |
|---|---|
| 1. Capacity | Existing planner checks, formula catalogue, Excel and PowerPoint parity, wrong deck rejection |
| 2. Demand | Three cutoffs, duplicate period rejection, file-based category suggestions and cross-format parity |
| 3. Baseline | Restart, duplicate data, old and unclassified imports, locked actuals and editable projections |
| 4. Transfers | July South 5,306 + 2,119 = 7,425. August South 5,109 + 2,316 = 7,425. February North 7,254 − 1,890 − 172 = 5,192 uncovered. Checks also cover yellow segments and unchanged saved inputs. |
| 5. Comparison | Selection order, three additional categories, changes staged until Apply, unchanged cards, inference and donut |
| 6. Layout | Four widths, one row of 12 monthly groups, capacity line spans, fixed category colours, the H North reference, small shortfalls, annual net totals and unknown capacity |
| 7. Regression | Growth, shifts, 15 resource routes, audit, reset, toggle and rendered transfer segments |

For a numerical cross-check, choose **A6 machining · SPU**, October, two shifts. With 6+6, 9+3 and 3+9 in that order, the bars read 1,536 / 1,350 / 1,626 against capacity 1,600. At 10% growth the values are 1,690 / 1,350 / 1,789. Annual totals at zero growth are 17,111 / 16,150 / 18,413.

## Verification at packaging

The Linux checks covered source references, XAML structure, formula links, Office samples, synthetic totals and rounding. Independent calculations and translated portions of the selection and transfer code checked the example values. The Windows build, WPF test suite, visual rendering and legacy conversion providers remain unverified here.
