# Engine Planner · Phase 1 calculation guide

**Internal use only · Fluent desktop edition · April 2026 to March 2027**

The supplied forecast contains **286,406 engines for capacity planning**. Route each engine once to its assembly category and check its machining requirement independently. Never add the two operations to measure engine volume.

This guide supersedes the preliminary routing assumptions in the earlier PDF. In particular, PSB describes a source of demand. Only an operation marked BOF is bought outside.

## 1. Run a plan

1. Start `EnginePlanner-Fluent.exe` beside `Volume inputs.xlsx`. The existing workbook supplies a starting plan. Its A6, P15 and ZD30 figures already combine sources.
2. Choose **Import files** or press **Ctrl+O** and open `Engine FY27 volumes.pptx`. This replaces demand while retaining capacity. Use the PPTX to see separate source quantities and SPD reference values.
3. In **Monthly totals**, compare the three routed categories with the control totals below. Use **Edit demand** and **Edit capacity** to change a scenario. Hover over an input for the normalized original. Amber cells identify changes. The preview recomputes totals as edits are made.
4. Set the PSB order. Check the Auto H and A-series orders. **Apply plan** accepts the preview. **Cancel** leaves the prior plan and priorities in place.
5. To change capacity independently, choose the **Capacity sheet (Excel)** file filter or drop an XLSX file. Choose capacity when prompted for an XLS file. The existing demand is retained. The **Full legacy workbook** filter reloads both sides from the original four-sheet layout.
6. Review **Breakdown** for physical quantities, allocations and supply risks. **Annual heatmap** and **Compare plans** show when capacity runs out. Clear **Auto planning** for the baseline without optional shifts or transfers.
7. Use **Edit inputs** for month-specific changes. Priorities apply to the entire year. **Reset month** restores the last applied values for that month. Changes are local to this session. Closing the app discards them.

If there is no startup workbook, load capacity first and then demand. A capacity-only start contains zero demand until demand is imported. The preview requires a PSB order before applying. The startup dashboard can display a pooled PSB gap before an order is chosen.

## 2. Reconcile the forecast before planning

The presentation uses MHCV, LCV and PSB to describe the source of demand. The factory uses LCV, Auto and PSB to describe the destination. Keep these two views distinct so rerouting never duplicates an engine.

| Source from slides 1 and 2 | To LCV | To Auto | To PSB | Source total |
|---|---:|---:|---:|---:|
| MHCV | 278 | 159,563 | 0 | 159,841 |
| LCV | 86,565 | 0 | 0 | 86,565 |
| PSB | 2,622 | 457 | 36,921 | 40,000 |
| **Routed total** | **89,465** | **160,020** | **36,921** | **286,406** |

- Move the 278 MHCV ZD30 engines to LCV. Route every ZD30 and P15 through LCV for both operations.
- Route 2,622 PSB P15 to LCV and 457 PSB A6 to Auto A-series assembly. PSB H2, H4 and H6 2V remain on the dedicated H1 PSB line.
- Slide 3 adds **4,350 SPD engines** to give **290,756**. Show SPD separately. The **9,600 SPD cylinder blocks** are parts. Both SPD quantities stay outside every shift, utilization and shortage calculation.

### Engine-level routing

| Engine | FY quantity | Machining or supply check | Assembly destination |
|---|---:|---|---|
| P15 | 82,883 | H1 L1 + L2, direct | LCV H1, direct |
| ZD30 | 6,582 | H1, direct | LCV H1, direct |
| H2 | 3,793 | BOF, limit initially unspecified | PSB H1 |
| H4 | 63,677 | BOF, combined requirement | Auto 50,419 and PSB 13,258 |
| H6 2V | 75,144 | Shared 2V machining | Auto 55,274 and PSB 19,870 |
| H6 4V | 35,672 | Shared 4V machining | Auto 35,672 |
| A4 | 4,590 | BOF, physical units | Auto A-series |
| A6 | 14,065 | SPU, physical Auto + PSB | Auto A-series, including PSB 457 |
| **Total** | **286,406** | | |

## 3. Demand input contract

### PowerPoint

Read native PowerPoint tables in slide order. Join text runs, normalize punctuation and spacing, and identify months by their headers. The FY27 template has an engine label, 12 month columns and an annual control total. Image-only tables are unsupported.

| Source | Treatment |
|---|---|
| Slide 1, MHCV | Read H4 Total. Validate against the H4 detail. Read H6 Total. Identify 4V from the known H6 F25 and F28 Denso variants, including labels without the parenthetical valve suffix. Ignore highlighting. |
| Slide 2, continuing MHCV | Read A4 directly. Check A6 Total against its detail. Keep MHCV ZD30 separate until routing. |
| Slide 2, LCV | Read P15 and ZD30 directly. |
| Slide 2, PSB | Read P15, H2, H4, H6 and A6. Treat PSB H6 as 2V. The reader also accepts a PSB ZD30 row and routes it to LCV. |
| Slide 3 | Check each engine family, both SPD reference rows and the grand total. Never add a summary row as new demand. |

For each month, calculate Auto H6 4V as the sum of its two identified variants. Subtract that result from Auto H6 Total to obtain Auto H6 2V. Independently check the remaining recognized 2V variants, including the HA57 row.

- Annual Auto H6 4V = 25,751 + 9,921 = **35,672**.
- Annual Auto H6 2V = 90,946 − 35,672 = **55,274**.
- Annual shared H6 2V machining = 55,274 + 19,870 = **75,144**.
- Total H6 across both operations, counted once per engine, is 110,816.

Every monthly source subtotal and family control must reconcile. Annual values must equal the twelve months. Unknown variants, missing required rows, duplicate labels, inconsistent totals or malformed month headers stop the import and show an explanation. A new engine requires a reviewed mapping. The app will not classify an unfamiliar H6 as 2V automatically.

### Excel

**Demand XLS is supported.** Use the `Demand` worksheet with one row per period from `2026-04` to `2027-03`. The following headers match the original sample.

```text
Period, AutoH4, AutoH6_2V, AutoH6_4V, A4, A6, PSB_H2, PSB_H4, PSB_H6, P15, ZD30
```

Optional headers allow a richer source split.

```text
PSB_A6, PSB_P15, MHCV_ZD30, SPD_Eng, SPD_Blocks, PSB_ZD30
```

If optional columns are absent, their values start at zero. When adding source-specific columns, remove those amounts from the corresponding base column first. For example, use either 625 A6 alone in April or 590 A6 plus 35 PSB_A6. Entering 625 plus 35 would overstate demand. An XLS file has no presentation control totals to detect that error.

**XLSX** supports the separate Capacity sheet and the original full workbook. The standalone Demand template is XLS. Reading legacy XLS uses Microsoft Jet 4.0 in the x86 process. PPTX and XLSX use local .NET ZIP and XML readers. Neither needs Office automation.

## 4. Capacity and shifts

Use the **Capacity** worksheet. Match engine activity and plant together. Recognize both `Capcity/month` and `Capacity/month` headers. Read monthly 2S and 3S values, including stored numeric formula results. If a required formula lacks a usable cached value, correct the workbook before importing. Ignore annual columns and explanatory machining calculations.

| Activity | Site | 2S | 3S or supplier limit |
|---|---|---:|---:|
| H6 2V machining | All units | — | 8,200 |
| H6 4V machining | All units | — | 5,000 |
| H4 machining | BOF | — | 4,250 |
| H assembly + test | PNR | 1,890 | 2,646 |
| H assembly + test | H1 | 3,600 | 5,040 |
| H assembly + test | Ennore | 3,825 | 5,355 |
| PSB H assembly | H1 | 3,150 | 4,410 |
| A assembly + test | PNR | 1,449 | 2,028 |
| A assembly + test | Ennore | 990 | 1,386 |
| A6 machining | SPU | — | 1,600 |
| A4 machining | BOF | — | 1,550 |
| P15 machining | H1 L1 + L2 | — | 9,009 |
| P15 assembly | H1 L1 + L2 | 10,530 | 14,742 |
| ZD30 machining | H1 | — | 945 |
| ZD30 assembly | H1 | 1,575 | 2,205 |
| H2 machining | BOF | — | Unspecified |

A dash means the shift limit is unavailable. The SPU input comes from **Capacity G13** in the supplied workbook. The explanatory A6 example does not override it. Normalize tiny Excel floating-point artifacts before rounding capacity down. PNR A-series 2,028.6 provides 2,028 whole equivalent slots.

- With both limits, start at 2S each month. Use the supplied 3S value only when local demand exceeds 2S. A line at exactly 2S stays there.
- With only 3S, use that value in both plans. With only 2S, use that fixed value. Never derive a missing shift limit by multiplying or dividing by 1.4.
- A 3S limit below 2S is invalid. A known zero is a real limit. Blank H2 BOF means supplier capacity is unknown. Show its demand and omit its shortage until a limit is entered.
- BOF means bought outside for that operation. Supplier limits do not receive production shifts. Assembly remains in-house. Show supply constraints independently because the model has no stock or delivery timing.
- A positive gap is spare capacity. Shortage is the greater of zero and demand minus capacity. Check each month independently. Do not offset a March shortage with unused April capacity.

## 5. Dispatch rules

### Auto H assembly and test

1. Split Auto H demand equally between North and South. Assign odd units alternately across H4, H6 2V and H6 4V, starting with North. The two regional quantities always sum to the original. Editing production priority leaves the demand split unchanged.
2. Allocate by **H4 → H6 2V → H6 4V** unless the planner changes the order.
3. PNR serves North. When short, try its third shift first. South serves its local requirement with H1 and Ennore pooled.
4. If South is locally short, prefer the smallest single shift increase that covers it. Use both eligible increases if neither one suffices. Never add a South shift solely to supply North.
5. Transfer the smaller of the remaining North shortage and unused South capacity. Allocate transfers by the same Auto H priority. Charge the work to South once and keep the original regional demand visible.
6. Report any remaining shortage by engine. This is the only transfer route. There are no reverse transfers, transfers between months or day-level shift estimates.

### A-series assembly

Apply the same North 60% and South 40% split to A4 and the combined Auto and PSB A6 requirement. Round the North physical quantity to the nearest whole engine for each family. South receives the exact remainder.

```text
North A6-equivalent slots = North A6 + ceiling(North A4 / 1.24)
South A6-equivalent slots = South A6 + ceiling(South A4 / 1.42)
```

The factors apply **only to assembly**. A4 machining is BOF. SPU receives actual A6 units. Default assembly priority is **A4 → A6**. With A4 first, a plant can build at most floor(available slots × regional factor) A4 engines, capped by demand. Deduct the whole slots consumed and assign the remaining slots to A6. With A6 first, reserve one slot per A6 before allocating A4.

### PSB and LCV

PSB H1 handles H2, H4 and H6 2V together. The planner chooses the order. There is no assumed PSB preference. Use 3,150 engines at 2S or 4,410 at 3S when needed. Allocate the available capacity in order until each requirement is covered or the limit is reached.

P15 and ZD30 each use their own direct machining and assembly limits at H1. Their demand stays in physical engines. Capacity cannot move between these lines or to the PSB line.

## 6. Worked example · April 2026

| Check | Calculation | Result |
|---|---|---:|
| LCV | 5,696 P15 + 117 PSB P15 + 488 ZD30 + 11 MHCV ZD30 | 6,312 |
| Auto | 3,480 H4 + 5,707 H6 + 474 A4 + 590 A6 + 35 PSB A6 | 10,286 |
| PSB | 159 H2 + 1,022 H4 + 1,480 H6 2V | 2,661 |
| Planned engines | 6,312 + 10,286 + 2,661 | 19,259 |
| Deck grand total | 19,259 + 350 SPD engines | 19,609 |
| Shared H4 BOF | 4,502 required against 4,250 | 252 short |
| Shared H6 2V machining | 5,707 − 1,821 − 401 + 1,480 | 4,965 |
| A North slots | 375 + ceiling(284 / 1.24) | 605 |
| A South slots | 250 + ceiling(190 / 1.42) | 384 |

North needs 4,594 Auto H engines. PNR at 3S covers 2,646, leaving 1,948. South needs 4,593 and has 7,425 at 2S. It covers 1,948 for North and retains 884 spare. The assembly gap closes. The H4 supplier shortfall of 252 still requires attention.

## 7. Monthly acceptance figures

| Month | LCV | Auto | PSB | Planned | SPD engines | Deck grand total |
|---|---:|---:|---:|---:|---:|---:|
| Apr | 6,312 | 10,286 | 2,661 | 19,259 | 350 | 19,609 |
| May | 6,811 | 10,374 | 2,542 | 19,727 | 350 | 20,077 |
| Jun | 6,921 | 10,473 | 3,070 | 20,464 | 350 | 20,814 |
| Jul | 6,496 | 11,718 | 2,698 | 20,912 | 350 | 21,262 |
| Aug | 6,840 | 11,352 | 2,866 | 21,058 | 350 | 21,408 |
| Sep | 7,883 | 12,909 | 3,135 | 23,927 | 350 | 24,277 |
| Oct | 7,914 | 12,968 | 3,093 | 23,975 | 350 | 24,325 |
| Nov | 7,129 | 14,063 | 3,240 | 24,432 | 350 | 24,782 |
| Dec | 7,553 | 16,009 | 3,210 | 26,772 | 350 | 27,122 |
| Jan | 8,413 | 15,493 | 3,430 | 27,336 | 400 | 27,736 |
| Feb | 8,161 | 16,130 | 3,688 | 27,979 | 400 | 28,379 |
| Mar | 9,032 | 18,245 | 3,288 | 30,565 | 400 | 30,965 |
| **FY** | **89,465** | **160,020** | **36,921** | **286,406** | **4,350** | **290,756** |

The slide 3 cylinder-block reference is 800 per month. It does not enter any column in this table.

## 8. Build and verify

The app uses Microsoft C#, WPF and the installed .NET Framework compiler. Build locally from the project root in PowerShell.

```powershell
.\src\build.ps1
.\src\build.ps1 -Demo
```

For a source-only transfer, use the restoration instructions at the top of `releases/EnginePlanner-Source.txt`. Keep the approved input files separate. The source includes internal engine labels and test expectations. Follow internal transfer controls.

The internal executable exposes `Planner.Check()` for the legacy workbook and sample, and `Planner.CheckFY27(deckPath, workbookPath)` for the supplied FY27 fixtures. Run in 32-bit Windows PowerShell with STA. The FY27 checks cover 12 months × 6 Auto H orders × 6 PSB orders × 2 A orders. Fixture checks use this forecast's exact values and will need new expectations for another revision.

The app makes monthly capacity comparisons. It has no live synchronization, shared database, daily scheduling, parts inventory, supplier lead times or automatic creation of new engine routes. A valid assembly allocation is conditional on machining and supply availability.
