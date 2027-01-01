# Engine Planner · Formula handbook

**FY 2026–27 · Rule set FY27.5 · 143 formulas and checks in 23 categories**

This guide covers the offline Windows planner. Use **Ctrl+6 → Formula register** and search an ID to see the same definition in the app. Select **Calculation trace** to inspect recorded inputs, the substituted Excel expression and the C# source. **Verification report** lists exceptions and exports the review workbook and PDF.

## Start with a number

| Question | Read first |
|---|---|
| Why is North short after South sends support? | [HAS02](#has02) → [HAS03](#has03) → [TRF01](#trf01) → [TRF03](#trf03) |
| How does IUT change assigned load? | [Local utilization](#kpi04), [assigned load](#asn01), [assigned utilization](#htm01) |
| Which total excludes SPD? | [Planning total](#dem04), [with SPD](#dem05), [source reconciliation](#val06) |
| Why is the A assembly load different from the engine count? | [Regional split](#reg05) → [North slots](#aas01) or [South slots](#aas02) → [line load](#aas03) |
| Can surplus hide a shortfall? | [Gross shortfall](#brk04), [gross surplus](#brk05), [net gap](#brk06) |
| How does an edit affect a saved plan? | [Input difference](#wif01), [baseline comparison](#wif04), [revision totals](#rev02) |

## Planning rules

- Start new plans and reopen revisions at 2 Shifts wherever that option exists. Historical schedules stay intact.
- Global growth applies once per eligible field across all twelve months. The editor works in adjusted units. The popover rounds percentage changes to whole engines and clamps decreases at zero.
- Green covers demand. Yellow means a net shortfall of up to 10% of installed capacity, inclusive. Red means more than 10%. Missing limits are grey. The heatmap shows local demand and counts each red or yellow cell separately across 15 lines including Overall H Assembly and Overall A Assembly. Blank H2 limits match adjusted monthly demand.
- H-Series and A-Series assembly use local capacity first. Either region can supply unmet orders. H Auto allocates 50% to PNR, 30% to H1 and 20% to Ennore. South pools capacity for transfers. A-Series shipments use whole engines and each plant’s own A4 conversion factor.
- Sum actual IUT by direction across months. Annual net balance uses annual installed capacity plus net support less annual demand. Monthly shortfalls remain visible for scheduling.
- Monthly skew equals 100 minus monthly demand divided by the twelve-month average times 100. Round to a whole percent, with ties away from zero. Zero annual demand produces zero skew.

## Worked example · July 2026

These are verification values from the FY27 presentation and **fictional practice limits**. They are not production commitments.

| Step | Substitution | Result |
|---|---|---:|
| North local demand | 1,811 + 2,343 + 1,152 | 5,306 |
| South local demand | 1,810 + 2,344 + 1,152 | 5,306 |
| North gap at 3S | MAX(0, 5,306 − 4,480) | 826 |
| South surplus | MAX(0, 3,220 + 2,520 − 5,306) | 434 |
| IUT · South → North | MIN(826, 434) | 434 |
| North serviced | MIN(5,306, 4,480 + 434) | 4,914 |
| **North shortfall** | **MAX(0, 5,306 − 4,480 − 434)** | **392** |
| Local utilization | 5,306 ÷ 4,480 × 100 | 118.4% |
| Assigned utilization | (5,306 − 434) ÷ 4,480 × 100 | 108.8% |
| Coverage | 4,914 ÷ 5,306 × 100 | 92.6% |

Switching only North to 2S changes the installed limit to 3,200. South still has 434 surplus. The shortfall is **5,306 − 3,200 − 434 = 1,672 engines**. The [capacity target](#inf01) is **3,200 + 1,672 = 4,872**. Moving to 3S covers **1,280** of the shortfall and leaves **392** to cover. The two assigned loads still sum to 10,612 engines.

FY27 planning demand reconciles as **160,020 Auto + 89,465 LCV + 36,921 PSB = 286,406 engines**. Adding 4,350 SPD engines explains the presentation total of 290,756. SPD blocks are excluded.

## Reading the register

- The formulas use whole engines unless explicitly labelled as percentages, periods, flags or A6-equivalent slots. Installed limits are per month unless annualized. Percentages in the audit are percentage points.
- **Incoming** is work received from South by North. **Outgoing** is work shipped by South. All other lines use zero for both. **Support** is incoming minus outgoing.
- **Prior** is the cumulative Auto H demand before a family. **Pool** means the sum of the source fields assigned to an engine. **Monthly arrays** are in April–March order. A list inside SUM, MIN or MAX represents the indicated components for that check.
- **ROUND** uses nearest values with midpoint away from zero. **ROUNDUP** rounds positive values up. **INT** rounds down. **MIN** chooses the smaller bound and **MAX(0, …)** prevents negative quantities. **IF** chooses the indicated branch. **SIGN** returns −1, 0 or 1.
- Excel expressions use descriptive placeholders. The **Independent checks** worksheet replaces them with numeric values and includes working formulas. Guard conditions such as a zero denominator or unknown capacity are applied before evaluating the expression.
- **Where to look** names the component that displays or consumes a quantity. Import dialogs are available during import. Internal checks appear in the audit. Related calculations can use different scopes or signs. Source links identify the implementation in this source revision.
- **Passed** means the evaluated equation agrees with the recorded value for that case. **Failed** means a difference. **Unverifiable** means a required input or reference was missing. **Not applicable** means the branch was inactive. A successful arithmetic check alone cannot establish that an allocation policy, default priority or conversion factor has business approval.
- Review unknown limits and older revisions separately. The app recalculates under the current rules and uses retained evidence rather than reopening original documents. Checks do not independently authenticate the source files or certify every possible input. Approval and signature fields are for the planning master.

## Browse by category

- [IMP · Imports](#imp) · 8
- [DEM · Demand](#dem) · 6
- [GRW · Growth](#grw) · 2
- [RTE · Routing](#rte) · 3
- [REG · Allocation](#reg) · 8
- [CAP · Limits and shifts](#cap) · 7
- [HAS · H assembly](#has) · 6
- [TRF · Transfers](#trf) · 7
- [AAS · A assembly](#aas) · 7
- [LCV · LCV assembly](#lcv) · 2
- [PSB · PSB assembly](#psb) · 3
- [MCH · Machining](#mch) · 5
- [BOF · BOF](#bof) · 4
- [KPI · Overview metrics](#kpi) · 9
- [COV · Coverage](#cov) · 3
- [ASN · Assigned work](#asn) · 2
- [BRK · Breakdown](#brk) · 11
- [ANN · Annual totals](#ann) · 18
- [HTM · Heatmap](#htm) · 5
- [WIF · What-if](#wif) · 6
- [REV · Revisions](#rev) · 3
- [VAL · Reconciliation](#val) · 13
- [INF · Capacity advice](#inf) · 5

<a id="imp"></a>
## IMP · Imports

<a id="imp01"></a>
### IMP01 · Whole engine validation

**ROUND(Raw, 0)**

Excel demand must be a whole nonnegative engine count. Tiny numeric differences under 0.000001 from an integer are normalized. Other fractions are rejected. A replay checks the retained parsed quantity.

- **Where to look** — Import review / Source check
- **Implementation** — [Imports.cs · Units · line 44](src/Imports.cs#L44)
- **Excel** — `=ROUND(Raw,0)`

<a id="imp02"></a>
### IMP02 · Capacity rounding

**INT(Quantity)**

A fractional capacity is rounded down where the template permits fractions. A value of 2,028.6 provides 2,028 usable units. Blank limits remain unavailable.

- **Where to look** — Import review / Capacity limits
- **Implementation** — [Imports.cs · Units · line 46](src/Imports.cs#L46)
- **Excel** — `=INT(Quantity)`

<a id="imp03"></a>
### IMP03 · PPT variant totals

**SUM(Variants)**

Group each mapped MHCV variant once by family and month. The H6 four-valve group is the sum of its mapped variant rows. Variant totals also check H4, H6 two-valve and A6.

- **Where to look** — Import review / Source check
- **Implementation** — [Imports.cs · ReadSlides · line 145](src/Imports.cs#L145)
- **Excel** — `=SUM(Variants)`

<a id="imp04"></a>
### IMP04 · PPT H6 2V

**H6Total − H6FourValve**

Subtract all mapped four-valve variants from the presentation's H6 total. The remaining two-valve quantity must agree with its own mapped variants.

- **Where to look** — Import review / Source check · What-if / Monthly inputs
- **Implementation** — [Imports.cs · ReadSlides · line 156](src/Imports.cs#L156)
- **Excel** — `=H6Total-H6FourValve`
- **Depends on** — [IMP03](#imp03)

<a id="imp05"></a>
### IMP05 · PPT fiscal row total

**SUM(Months)**

Sum the twelve April–March quantities of one presentation row. Compare with its printed FY total before applying edits or growth. A mismatch blocks import.

- **Where to look** — Import review / Source check
- **Implementation** — [Imports.cs · ReadSlides · line 135](src/Imports.cs#L135)
- **Excel** — `=SUM(Months)`

<a id="imp06"></a>
### IMP06 · Legacy H variants

**SUM(Cells)**

In the combined workbook, sum sheet 4 rows 4–12 for H4, 24–25 for H6 4V and the remaining detail rows 14–32 for H6 2V. Exclude the H4 subtotal.

- **Where to look** — Import review / Source check
- **Implementation** — [Planner.cs · ReadBookInputs · line 133](src/Planner.cs#L133)
- **Excel** — `=SUM(Cells)`

<a id="imp08"></a>
### IMP08 · Reconciled H demand for Auto

**Machining − Psb**

Use machining minus PSB for each H model and month of a sectioned demand file. H6 4V has no PSB component. Keep the original Auto number and signed adjustment in source evidence.

- **Where to look** — Import review / Source check · Import review / Monthly totals · What-if / Monthly inputs
- **Implementation** — [SectionImport.cs · SectionDemand · line 127](src/SectionImport.cs#L127)
- **Excel** — `=Machining-Psb`
- **Depends on** — [IMP01](#imp01)

<a id="imp07"></a>
### IMP07 · Mapped Excel quantity

**INT(CellValue)**

Read the mapped cell for the month and field. Across advances one column and down advances one row. Demand must already be whole. Only permitted capacity fractions round down. Unmapped inputs retain their prior values.

- **Where to look** — Import review / Source check · Import review / Capacity limits
- **Implementation** — [Mapping.cs · MapMonthly · line 77](src/Mapping.cs#L77)
- **Excel** — `=INT(CellValue)`
- **Depends on** — [IMP01](#imp01) · [IMP02](#imp02)

<a id="dem"></a>
## DEM · Demand

<a id="dem01"></a>
### DEM01 · Auto engines

**AutoH4 + AutoTwoValve + AutoFourValve + AutoA4 + BaseA6 + PsbA6**

Count the three Auto H families, A4 and pooled A6. PSB A6 is part of Auto once, including when the legacy A6 field already contains that volume.

- **Where to look** — Import review / Demand overview · Revision History / Import totals · What-if / All engines
- **Implementation** — [Monthly.cs · AutoTotal · line 14](src/Monthly.cs#L14)
- **Excel** — `=AutoH4+AutoTwoValve+AutoFourValve+AutoA4+BaseA6+PsbA6`
- **Depends on** — [GRW01](#grw01) · [RTE01](#rte01)

<a id="dem02"></a>
### DEM02 · LCV engines

**P15Pool + ZD30Pool**

Combine the P15 and ZD30 pools. Do not add machining volumes a second time.

- **Where to look** — Import review / Demand overview · Revision History / Import totals · What-if / All engines
- **Implementation** — [Monthly.cs · Lcv · line 13](src/Monthly.cs#L13)
- **Excel** — `=P15Pool+ZD30Pool`
- **Depends on** — [RTE02](#rte02) · [RTE03](#rte03)

<a id="dem03"></a>
### DEM03 · PSB engines

**PsbH2 + PsbH4 + PsbH6**

Count only PSB H2, H4 and H6. The other PSB inputs have already moved into the Auto or LCV pools.

- **Where to look** — Import review / Demand overview · Revision History / Import totals · What-if / All engines
- **Implementation** — [Monthly.cs · Psb · line 15](src/Monthly.cs#L15)
- **Excel** — `=PsbH2+PsbH4+PsbH6`
- **Depends on** — [GRW01](#grw01)

<a id="dem04"></a>
### DEM04 · Planning engines excluding SPD

**Auto + LCV + PSB**

Add Auto, LCV and PSB once. This is the planning volume in engines. Regional splits, capacity slots, machining and supplier loads never increase it.

- **Where to look** — Import review / Demand overview · What-if / All engines · Revision History / Import totals
- **Implementation** — [Review.cs · PreviewValues · line 35](src/Review.cs#L35)
- **Excel** — `=Auto+LCV+PSB`
- **Depends on** — [DEM01](#dem01) · [DEM02](#dem02) · [DEM03](#dem03)

<a id="dem05"></a>
### DEM05 · With SPD engines, blocks excluded

**Planning + SpdEngines**

Add SPD engines to the planning total to explain the presentation's grand total. SPD cylinder blocks are a separate reference. Reconcile the presentation using the original parsed quantities.

- **Where to look** — Import review / Source check · Import review / Demand overview
- **Implementation** — [Imports.cs · ReadSlides · line 168](src/Imports.cs#L168)
- **Excel** — `=Planning+SpdEngines`
- **Depends on** — [DEM04](#dem04)

<a id="dem06"></a>
### DEM06 · Fiscal mix share (%)

**ROUND(CategoryTotal ÷ PlanningTotal × 100, 1)**

Divide one planning category's annual engines by all annual planning engines. Round the percentage to one decimal. Zero total has no share. Rounded shares may total slightly above or below 100%.

- **Where to look** — Import review / Demand overview
- **Implementation** — [Review.cs · BuildReview · line 123](src/Review.cs#L123)
- **Excel** — `=ROUND(CategoryTotal/PlanningTotal*100,1)`
- **Depends on** — [ANN01](#ann01)

<a id="grw"></a>
## GRW · Growth

<a id="grw01"></a>
### GRW01 · Growth per eligible field

**ROUND(Input × (1 + Growth ÷ 100), 0)**

MPB actual months use 0% growth. Apply the growth percentage to each eligible source quantity before routing. Round each result independently, with halfway values away from zero. For example, 15 with 10% growth becomes 17.

- **Where to look** — What-if / Monthly inputs · Overview / Demand increase · What-if / All engines
- **Implementation** — [Scenario.cs · Scaled · line 188](src/Scenario.cs#L188)
- **Excel** — `=ROUND(Input*(1+Growth/100),0)`
- **Depends on** — [IMP01](#imp01)

<a id="grw02"></a>
### GRW02 · SPD engines and blocks unchanged

**Original**

Preserve both SPD fields exactly through growth and exclude them from all production requirements.

- **Where to look** — What-if / Monthly inputs · Import review / Demand overview
- **Implementation** — [Scenario.cs · Scaled · line 187](src/Scenario.cs#L187)
- **Excel** — `=Original`

<a id="rte"></a>
## RTE · Routing

<a id="rte01"></a>
### RTE01 · Pooled A6

**BaseA6 + PsbA6**

Add base A6 and PSB A6 before splitting A assembly or checking SPU machining. A combined legacy quantity already includes its routed contribution.

- **Where to look** — Import review / Monthly totals · What-if / Monthly inputs
- **Implementation** — [Monthly.cs · MonthPlan · line 116](src/Monthly.cs#L116)
- **Excel** — `=BaseA6+PsbA6`
- **Depends on** — [GRW01](#grw01)

<a id="rte02"></a>
### RTE02 · Pooled P15

**BaseP15 + PsbP15**

Add base P15 and PSB P15 before checking machining and assembly at H1.

- **Where to look** — Import review / Monthly totals · What-if / Monthly inputs
- **Implementation** — [Monthly.cs · MonthPlan · line 112](src/Monthly.cs#L112)
- **Excel** — `=BaseP15+PsbP15`
- **Depends on** — [GRW01](#grw01)

<a id="rte03"></a>
### RTE03 · Pooled ZD30

**BaseZD30 + MhcvZD30 + PsbZD30**

Combine base, MHCV and PSB ZD30 exactly once. All three feed the LCV route.

- **Where to look** — Import review / Monthly totals · What-if / Monthly inputs
- **Implementation** — [Monthly.cs · Zd · line 12](src/Monthly.cs#L12)
- **Excel** — `=BaseZD30+MhcvZD30+PsbZD30`
- **Depends on** — [GRW01](#grw01)

<a id="reg"></a>
## REG · Allocation

<a id="reg01"></a>
### REG01 · Default North H by family

**ROUNDUP((Prior + Family) ÷ 2, 0) − ROUNDUP(Prior ÷ 2, 0)**

Process H4, H6 2V and H6 4V in that fixed sequence. Prior is the sum before this family. Subtract the previous rounded-up half from the new rounded-up half so North does not receive every odd unit.

- **Where to look** — Logic & Rules / Calculation trace · Import review / Monthly totals
- **Implementation** — [Planner.cs · Split · line 158](src/Planner.cs#L158)
- **Excel** — `=ROUNDUP((Prior+Family)/2,0)-ROUNDUP(Prior/2,0)`
- **Depends on** — [GRW01](#grw01)

<a id="reg02"></a>
### REG02 · South H by family

**Family − North**

South receives the exact remainder of each H family. It can receive the extra unit even when North received the previous family's extra unit.

- **Where to look** — Logic & Rules / Calculation trace · Import review / Monthly totals
- **Implementation** — [Monthly.cs · MonthPlan · line 91](src/Monthly.cs#L91)
- **Excel** — `=Family-North`
- **Depends on** — [REG01](#reg01)

<a id="reg03"></a>
### REG03 · Default North H total

**ROUNDUP(TotalH ÷ 2, 0)**

Add the three North family shares. This equals half the total Auto H volume rounded up. PNR's local demand is measured before supply from South.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · Overview / Monthly demand bar · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Scenario.cs · At · line 213](src/Scenario.cs#L213)
- **Excel** — `=ROUNDUP(TotalH/2,0)`
- **Depends on** — [REG01](#reg01)

<a id="reg04"></a>
### REG04 · Default South H total

**INT(TotalH ÷ 2)**

Add the South family remainders. This equals half the total Auto H volume rounded down. Outgoing work is added later.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · Overview / Monthly demand bar · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Scenario.cs · At · line 213](src/Scenario.cs#L213)
- **Excel** — `=INT(TotalH/2)`
- **Depends on** — [REG02](#reg02)

<a id="reg05"></a>
### REG05 · Default North A4 or pooled A6

**INT((3 × Quantity + 2) ÷ 5)**

Allocate A4 and pooled A6 separately. The integer expression rounds 60% to the nearest whole engine. A total of 7 produces 4 North engines.

- **Where to look** — Logic & Rules / Calculation trace · Import review / Monthly totals
- **Implementation** — [Monthly.cs · AShare · line 17](src/Monthly.cs#L17)
- **Excel** — `=INT((3*Quantity+2)/5)`
- **Depends on** — [GRW01](#grw01) · [RTE01](#rte01)

<a id="reg07"></a>
### REG07 · Custom plant allocation

**INT((2 × Quantity × Weight + TotalWeight) ÷ (2 × TotalWeight)) − INT((2 × Quantity × Prior + TotalWeight) ÷ (2 × TotalWeight))**

Round cumulative shares to whole units, then subtract the preceding rounded share. Weight includes the current plant. Prior excludes it. This preserves each model total when demand growth changes.

- **Where to look** — Logic & Rules / Calculation trace · What-if / Line demand
- **Implementation** — [DemandScenario.cs · Apportion · line 24](src/DemandScenario.cs#L24)
- **Excel** — `=INT((2*Quantity*Weight+TotalWeight)/(2*TotalWeight))-INT((2*Quantity*Prior+TotalWeight)/(2*TotalWeight))`
- **Depends on** — [GRW01](#grw01)

<a id="reg08"></a>
### REG08 · Custom H regional demand

**SUM(PlantOrders)**

North uses PNR orders. South combines H1 and Ennore orders before transfers.

- **Where to look** — Logic & Rules / Calculation trace · What-if / Line demand
- **Implementation** — [Monthly.cs · MonthPlan · line 90](src/Monthly.cs#L90)
- **Excel** — `=SUM(PlantOrders)`
- **Depends on** — [REG07](#reg07)

<a id="reg06"></a>
### REG06 · South A4 or pooled A6

**Quantity − North**

Subtract the North share from each original pool. This conserves every engine without rounding the South share independently.

- **Where to look** — Logic & Rules / Calculation trace · Import review / Monthly totals
- **Implementation** — [Monthly.cs · AShare · line 18](src/Monthly.cs#L18)
- **Excel** — `=Quantity-North`
- **Depends on** — [REG05](#reg05)

<a id="cap"></a>
## CAP · Limits and shifts

<a id="cap01"></a>
### CAP01 · Linked 3S monthly limit

**INT(TwoShift × 1.4)**

Use this only for an explicitly linked workbook formula. Multiply the reviewed 2S value by 1.4 and discard any fractional unit. Explicit 3S inputs keep their own values.

- **Where to look** — Import review / Capacity limits · What-if / Monthly inputs
- **Implementation** — [Capacity.cs · ThreeValue · line 81](src/Capacity.cs#L81)
- **Excel** — `=INT(TwoShift*1.4)`

<a id="cap02"></a>
### CAP02 · Annualized monthly limit

**MonthlyLimit × 12**

The capacity review projects one monthly limit over 12 identical months. A changing monthly schedule instead requires summing each selected limit.

- **Where to look** — Import review / Capacity limits
- **Implementation** — [Capacity.cs · AnnualizedLimit · line 71](src/Capacity.cs#L71)
- **Excel** — `=MonthlyLimit*12`

<a id="cap03"></a>
### CAP03 · Monthly shift selection

**IF(Shift=3, ThreeShift, TwoShift)**

Resolve each line's shift for the selected month. When both limits exist, 3 selects the three-shift limit and 2 selects the two-shift limit. New and reopened plans use 2 Shifts wherever available. Saved history retains the original schedule.

- **Where to look** — Overview / Capacity · Overview / Month shift control · What-if / Line capacity · Breakdown / Monthly calculation details · Heatmap / Resource × month
- **Implementation** — [Monthly.cs · MonthPlan · line 85](src/Monthly.cs#L85)
- **Excel** — `=IF(Shift=3,ThreeShift,TwoShift)`
- **Depends on** — [CAP01](#cap01)

<a id="cap04"></a>
### CAP04 · Single available limit

**OnlyLimit**

When only one limit exists it is used for either shift. A BOF supplier has one reference limit. A blank H2 limit equals adjusted demand. An explicit zero is a known limit.

- **Where to look** — Overview / Capacity · Overview / Month shift control · What-if / Line capacity · Breakdown / Monthly calculation details · Heatmap / Resource × month
- **Implementation** — [Monthly.cs · Base · line 71](src/Monthly.cs#L71)
- **Excel** — `=OnlyLimit`

<a id="cap05"></a>
### CAP05 · South H installed capacity

**H1Limit + EnnoreLimit**

H1 and Ennore share the South schedule. Resolve each site's own available limit before adding them. A fixed site stays fixed.

- **Where to look** — Overview / Capacity · Overview / Month shift control · Overview / H assembly balance · What-if / Line capacity · Breakdown / Monthly calculation details · Heatmap / Resource × month
- **Implementation** — [Monthly.cs · MonthPlan · line 119](src/Monthly.cs#L119)
- **Excel** — `=H1Limit+EnnoreLimit`
- **Depends on** — [CAP03](#cap03) · [CAP04](#cap04)

<a id="cap06"></a>
### CAP06 · Monthly schedule index (zero based)

**MonthIndex × LineCount + LineIndex**

The schedule stores 14 line choices per month, with April at index 0. July PNR is at 3 × 14 + 3 = 45. The optional H2 supplier has no schedule slot.

- **Where to look** — Overview / Month shift control · Revision History / Saved scenario details
- **Implementation** — [Scenario.cs · Slot · line 16](src/Scenario.cs#L16)
- **Excel** — `=MonthIndex*LineCount+LineIndex`

<a id="cap07"></a>
### CAP07 · Single available configuration

**IF(SelectableSites=0, 1, 0)**

A line is fixed when none of its sites can switch. South can switch if either H1 or Ennore has both limits. A fixed month has no shift toggle.

- **Where to look** — Overview / Month shift control
- **Implementation** — [Scenario.cs · FixedLimit · line 225](src/Scenario.cs#L225)
- **Excel** — `=IF(SelectableSites=0,1,0)`
- **Depends on** — [CAP04](#cap04)

<a id="has"></a>
## HAS · H assembly

<a id="has01"></a>
### HAS01 · Local H production by priority

**MIN(FamilyDemand, RemainingLimit)**

Each H family takes the smaller of its local demand and unused site capacity. Subtract the built quantity before the next family. Dispatch follows the saved priority, independently of the regional split.

- **Where to look** — Logic & Rules / Calculation trace · Overview / H assembly balance
- **Implementation** — [Planner.cs · Allocate · line 163](src/Planner.cs#L163)
- **Excel** — `=MIN(FamilyDemand,RemainingLimit)`
- **Depends on** — [REG01](#reg01) · [REG02](#reg02) · [CAP03](#cap03) · [CAP05](#cap05)

<a id="has02"></a>
### HAS02 · North Shortfall

**MAX(0, NorthDemand − PNR)**

Calculate the positive difference between North local demand and PNR's installed limit before any supply arrives. A surplus produces zero shortfall.

- **Where to look** — Overview / H assembly balance · Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · MonthPlan · line 93](src/Monthly.cs#L93)
- **Excel** — `=MAX(0,NorthDemand-PNR)`
- **Depends on** — [REG03](#reg03) · [CAP03](#cap03)

<a id="has03"></a>
### HAS03 · South Surplus before IUT

**MAX(0, SouthLimit − SouthDemand)**

Subtract local South demand from combined H1 and Ennore capacity. Only positive surplus may be sent to North.

- **Where to look** — Overview / H assembly balance · Logic & Rules / Calculation trace
- **Implementation** — [Inference.cs · TransferSummary · line 125](src/Inference.cs#L125)
- **Excel** — `=MAX(0,SouthLimit-SouthDemand)`
- **Depends on** — [CAP05](#cap05) · [REG04](#reg04)

<a id="has04"></a>
### HAS04 · South local shortfall

**MAX(0, SouthDemand − SouthLimit)**

If local South demand exceeds its own limit, report that shortfall. South cannot send units in this case and North does not supply South.

- **Where to look** — Overview / H assembly balance · Breakdown / Key insights · What-if / IUT
- **Implementation** — [Inference.cs · TransferSummary · line 125](src/Inference.cs#L125)
- **Excel** — `=MAX(0,SouthDemand-SouthLimit)`
- **Depends on** — [REG04](#reg04) · [CAP05](#cap05)

<a id="has05"></a>
### HAS05 · H family serviced

**LocalBuilt + Support**

Add PNR production and South support for one North family. Family service cannot exceed the family's allocated demand.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Planner.cs · Calculate · line 216](src/Planner.cs#L216)
- **Excel** — `=LocalBuilt+Support`
- **Depends on** — [HAS01](#has01) · [TRF02](#trf02)

<a id="has06"></a>
### HAS06 · H family unmet

**FamilyDemand − Serviced**

Subtract service from the family requirement. Both regions include incoming IUT in serviced demand.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Planner.cs · Calculate · line 216](src/Planner.cs#L216)
- **Excel** — `=FamilyDemand-Serviced`
- **Depends on** — [HAS05](#has05)

<a id="trf"></a>
## TRF · Transfers

<a id="trf01"></a>
### TRF01 · IUT (South to North)

**MIN(NorthGap, SouthSurplus)**

Limit support to the smaller of North's gap and South's available surplus. The production model sums actual family shipments. A zero on either side means no transfer.

- **Where to look** — Overview / IUT · Overview / Monthly chart and tooltip · Overview / Demand coverage ring · What-if / IUT · Breakdown / Monthly calculation details · Breakdown / Key insights · Revision History / Saved scenario details
- **Implementation** — [Monthly.cs · MonthPlan · line 108](src/Monthly.cs#L108)
- **Excel** — `=MIN(NorthGap,SouthSurplus)`
- **Depends on** — [HAS02](#has02) · [HAS03](#has03) · [TRF02](#trf02)

<a id="trf02"></a>
### TRF02 · Support by family priority

**MIN(FamilyDemand − LocalBuilt, SurplusRemaining)**

For each family in dispatch order, subtract PNR production from North demand. Send up to the remaining South surplus, then reduce the surplus before processing the next family.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · MonthPlan · line 107](src/Monthly.cs#L107)
- **Excel** — `=MIN(FamilyDemand-LocalBuilt,SurplusRemaining)`
- **Depends on** — [HAS01](#has01) · [HAS03](#has03)

<a id="trf03"></a>
### TRF03 · North shortfall post IUT

**MAX(0, NorthDemand − PNR − Received)**

Subtract installed PNR capacity and received support from North demand. Clamp the result at zero. Classify the remaining shortfall against installed capacity.

- **Where to look** — Overview / Shortfall · Overview / H assembly balance · Overview / Monthly chart and tooltip · Breakdown / Monthly calculation details · Breakdown / Key insights
- **Implementation** — [Monthly.cs · NorthShort · line 66](src/Monthly.cs#L66)
- **Excel** — `=MAX(0,NorthDemand-PNR-Received)`
- **Depends on** — [HAS02](#has02) · [TRF01](#trf01)

<a id="trf04"></a>
### TRF04 · South retained surplus

**MAX(0, SouthLimit − SouthDemand − Sent)**

Deduct South's own demand and its exports from South capacity. Only unused capacity after both commitments counts as surplus.

- **Where to look** — Overview / Surplus · Overview / H assembly balance · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · SouthSpare · line 67](src/Monthly.cs#L67)
- **Excel** — `=MAX(0,SouthLimit-SouthDemand-Sent)`
- **Depends on** — [HAS03](#has03) · [TRF01](#trf01)

<a id="trf05"></a>
### TRF05 · H-Series North to South

**MIN(MAX(0, SouthDemand − SouthCapacity), MAX(0, NorthCapacity − NorthDemand))**

Supply the unmet South engine orders with PNR surplus in dispatch priority order.

- **Where to look** — Overview / IUT · Heatmap / Resource × month · What-if / IUT
- **Implementation** — [Monthly.cs · MonthPlan · line 110](src/Monthly.cs#L110)
- **Excel** — `=MIN(MAX(0,SouthDemand-SouthCapacity),MAX(0,NorthCapacity-NorthDemand))`
- **Depends on** — [REG03](#reg03) · [REG04](#reg04)

<a id="trf06"></a>
### TRF06 · A-Series sending slots

**ROUNDUP(A4 × 100 ÷ Factor, 0) + A6**

Transfer whole engines in priority order. The sender uses factor 124 at PNR and 142 at Ennore.

- **Where to look** — What-if / IUT · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · RouteA · line 56](src/Monthly.cs#L56)
- **Excel** — `=ROUNDUP(A4*100/Factor,0)+A6`
- **Depends on** — [AAS04](#aas04) · [AAS05](#aas05)

<a id="trf07"></a>
### TRF07 · A-Series receiving slots

**ROUNDUP(Total × 100 ÷ Factor, 0) − ROUNDUP((Total − Sent) × 100 ÷ Factor, 0) + Six**

Recalculate the receiving plant’s slots after imported A4 and A6 engines leave its production queue.

- **Where to look** — Breakdown / Monthly calculation details · What-if / IUT
- **Implementation** — [Monthly.cs · RouteA · line 58](src/Monthly.cs#L58)
- **Excel** — `=ROUNDUP(Total*100/Factor,0)-ROUNDUP((Total-Sent)*100/Factor,0)+Six`
- **Depends on** — [TRF06](#trf06)

<a id="aas"></a>
## AAS · A assembly

<a id="aas01"></a>
### AAS01 · North A4 slots

**ROUNDUP(NorthA4 × 100 ÷ 124, 0)**

Convert North A4 engines into A6-equivalent slots. The model uses 124 A4 per 100 slots. Round up once for the regional batch.

- **Where to look** — Import review / Monthly totals · Logic & Rules / Calculation trace · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · Slots · line 20](src/Monthly.cs#L20)
- **Excel** — `=ROUNDUP(NorthA4*100/124,0)`
- **Depends on** — [REG05](#reg05)

<a id="aas02"></a>
### AAS02 · South A4 slots

**ROUNDUP(SouthA4 × 100 ÷ 142, 0)**

Convert South A4 engines at 142 A4 per 100 slots. Round up once for the regional batch. The factor differs from North's.

- **Where to look** — Import review / Monthly totals · Logic & Rules / Calculation trace · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · Slots · line 20](src/Monthly.cs#L20)
- **Excel** — `=ROUNDUP(SouthA4*100/142,0)`
- **Depends on** — [REG06](#reg06)

<a id="aas03"></a>
### AAS03 · A6-equivalent demand

**RegionalA6 + A4Slots**

Each regional A6 consumes one slot. Add converted A4 slots. The result is an assembly load expressed in slots, not a headcount of engines.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · Overview / Monthly demand bar · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · Equivalent · line 22](src/Monthly.cs#L22)
- **Excel** — `=RegionalA6+A4Slots`
- **Depends on** — [AAS01](#aas01) · [AAS02](#aas02) · [REG05](#reg05) · [REG06](#reg06)

<a id="aas04"></a>
### AAS04 · A4 built after A6 reservation

**MIN(A4Demand, INT((Limit − Reserved) × Factor ÷ 100))**

After reserving any A6 capacity, convert the remaining slots back into whole A4 engines using 124 in North or 142 in South. Cap production at A4 demand.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · AAllocation · line 30](src/Monthly.cs#L30)
- **Excel** — `=MIN(A4Demand,INT((Limit-Reserved)*Factor/100))`
- **Depends on** — [AAS06](#aas06)

<a id="aas05"></a>
### AAS05 · A6 built after A4 work

**MIN(A6Demand, Limit − ROUNDUP(BuiltA4 × 100 ÷ Factor, 0))**

Deduct the slots consumed by A4 units actually built. Allocate up to the remaining A6 demand, with one slot per engine.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · AAllocation · line 31](src/Monthly.cs#L31)
- **Excel** — `=MIN(A6Demand,Limit-ROUNDUP(BuiltA4*100/Factor,0))`
- **Depends on** — [AAS04](#aas04)

<a id="aas06"></a>
### AAS06 · A6 reservation by priority

**IF(A4First=1, 0, MIN(A6Demand, Limit))**

When A4 has priority, reserve zero slots for A6. With A6 first, reserve up to the smaller of A6 demand and installed capacity.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · AAllocation · line 29](src/Monthly.cs#L29)
- **Excel** — `=IF(A4First=1,0,MIN(A6Demand,Limit))`
- **Depends on** — [REG05](#reg05) · [REG06](#reg06)

<a id="aas07"></a>
### AAS07 · A4 and A6 unmet engines

**Required − Covered**

Subtract actual engines built from each family's own engine requirement. This family result uses engines even though the assembly line gap is expressed in slots.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Planner.cs · Calculate · line 235](src/Planner.cs#L235)
- **Excel** — `=Required-Covered`
- **Depends on** — [AAS04](#aas04) · [AAS05](#aas05)

<a id="lcv"></a>
## LCV · LCV assembly

<a id="lcv01"></a>
### LCV01 · P15 assembly

**P15Pool**

P15 assembly at H1 receives the entire P15 pool. It has a separate capacity check from P15 machining.

- **Where to look** — Overview / Monthly chart and tooltip · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · MonthPlan · line 123](src/Monthly.cs#L123)
- **Excel** — `=P15Pool`
- **Depends on** — [RTE02](#rte02)

<a id="lcv02"></a>
### LCV02 · ZD30 assembly

**ZD30Pool**

ZD30 assembly at H1 receives the entire ZD30 pool. Do not count assembly and machining together as extra demand.

- **Where to look** — Overview / Monthly chart and tooltip · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · MonthPlan · line 125](src/Monthly.cs#L125)
- **Excel** — `=ZD30Pool`
- **Depends on** — [RTE03](#rte03)

<a id="psb"></a>
## PSB · PSB assembly

<a id="psb01"></a>
### PSB01 · Shared H1 assembly

**PsbH2 + PsbH4 + PsbH6**

Apply the single H1 PSB assembly limit to the combined PSB H-family demand. A pooled plan does not assign service to individual families.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · MonthPlan · line 126](src/Monthly.cs#L126)
- **Excel** — `=PsbH2+PsbH4+PsbH6`
- **Depends on** — [DEM03](#dem03)

<a id="psb02"></a>
### PSB02 · PSB built by saved priority

**MIN(FamilyDemand, RemainingLimit)**

Only a saved explicit PSB priority produces a family allocation. Serve each family from capacity left by earlier families. Pooled mode has no such result.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · MonthPlan · line 114](src/Monthly.cs#L114)
- **Excel** — `=MIN(FamilyDemand,RemainingLimit)`
- **Depends on** — [PSB01](#psb01)

<a id="psb03"></a>
### PSB03 · PSB family shortfall with saved priorities

**FamilyDemand − Built**

When an explicit allocation exists, subtract built units from the PSB family requirement. A pooled result cannot establish which family has a shortfall.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Planner.cs · Calculate · line 245](src/Planner.cs#L245)
- **Excel** — `=FamilyDemand-Built`
- **Depends on** — [PSB02](#psb02)

<a id="mch"></a>
## MCH · Machining

<a id="mch01"></a>
### MCH01 · A6 machining at SPU

**BaseA6 + PsbA6**

SPU machining requires all A6 engines before regional allocation. A4 slot conversions do not affect this count.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · MonthPlan · line 116](src/Monthly.cs#L116)
- **Excel** — `=BaseA6+PsbA6`
- **Depends on** — [RTE01](#rte01)

<a id="mch02"></a>
### MCH02 · H6 2V machining

**AutoTwoValve + PsbH6**

Combine Auto H6 two-valve and PSB H6 for the pooled machining line. PSB H6 assembly remains in the PSB pool.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · MonthPlan · line 117](src/Monthly.cs#L117)
- **Excel** — `=AutoTwoValve+PsbH6`
- **Depends on** — [GRW01](#grw01)

<a id="mch03"></a>
### MCH03 · H6 4V machining

**AutoFourValve**

The four-valve machining line receives only Auto H6 4V. The two-valve and PSB volumes are excluded.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · MonthPlan · line 118](src/Monthly.cs#L118)
- **Excel** — `=AutoFourValve`
- **Depends on** — [GRW01](#grw01)

<a id="mch04"></a>
### MCH04 · P15 machining

**BaseP15 + PsbP15**

P15 machining checks the full base and PSB pool against the machining limit at H1.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · MonthPlan · line 122](src/Monthly.cs#L122)
- **Excel** — `=BaseP15+PsbP15`
- **Depends on** — [RTE02](#rte02)

<a id="mch05"></a>
### MCH05 · ZD30 machining

**BaseZD30 + MhcvZD30 + PsbZD30**

ZD30 machining checks all three source streams against the machining limit at H1.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · MonthPlan · line 124](src/Monthly.cs#L124)
- **Excel** — `=BaseZD30+MhcvZD30+PsbZD30`
- **Depends on** — [RTE03](#rte03)

<a id="bof"></a>
## BOF · BOF

<a id="bof01"></a>
### BOF01 · H4 external machining

**AutoH4 + PsbH4**

Outside H4 supply covers Auto H4 and PSB H4 together. A supplier warning does not automatically lower the assembly result.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · MonthPlan · line 126](src/Monthly.cs#L126)
- **Excel** — `=AutoH4+PsbH4`
- **Depends on** — [GRW01](#grw01)

<a id="bof02"></a>
### BOF02 · A4 external machining

**AutoA4**

Compare all Auto A4 engines with the outside supply limit before converting assembly work into slots.

- **Where to look** — Import review / Monthly totals · Overview / Monthly chart and tooltip · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Monthly.cs · MonthPlan · line 126](src/Monthly.cs#L126)
- **Excel** — `=AutoA4`
- **Depends on** — [GRW01](#grw01)

<a id="bof03"></a>
### BOF03 · H2 outside requirement

**PsbH2**

The external H2 requirement equals PSB H2 even when its supplier capacity is missing.

- **Where to look** — Import review / Monthly totals · Overview / All lines · assigned load · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Scenario.cs · At · line 209](src/Scenario.cs#L209)
- **Excel** — `=PsbH2`
- **Depends on** — [GRW01](#grw01)

<a id="bof04"></a>
### BOF04 · H2 supplier shortfall

**MAX(0, PsbH2 − SupplierLimit)**

A known supplier limit permits a shortfall check. A blank limit matches adjusted demand. Zero means all positive requirements are short.

- **Where to look** — Overview / All lines · assigned load · Breakdown / Monthly calculation details · What-if / Net gap
- **Implementation** — [Monthly.cs · MonthPlan · line 132](src/Monthly.cs#L132)
- **Excel** — `=MAX(0,PsbH2-SupplierLimit)`
- **Depends on** — [BOF03](#bof03)

<a id="kpi"></a>
## KPI · Overview metrics

<a id="kpi01"></a>
### KPI01 · Original demand before growth

**UnscaledLineDemand**

Reapply the selected line's routing, regional allocation and slot conversion to the current inputs before growth. Temporary edits are included, so this may differ from the imported source.

- **Where to look** — Overview / Original demand · Overview / Monthly chart and tooltip
- **Implementation** — [Scenario.cs · At · line 214](src/Scenario.cs#L214)
- **Excel** — `=UnscaledLineDemand`

<a id="kpi02"></a>
### KPI02 · Installed capacity

**SelectedLimit**

Use the selected monthly limit in the line's own units. The Overview chart marker stays at installed capacity even when support is received or sent.

- **Where to look** — Overview / Capacity · Overview / Monthly chart and tooltip · Overview / All lines · assigned load · Breakdown / Monthly calculation details · What-if / Line capacity · Heatmap / Resource × month
- **Implementation** — [Scenario.cs · At · line 215](src/Scenario.cs#L215)
- **Excel** — `=SelectedLimit`
- **Depends on** — [CAP03](#cap03) · [CAP04](#cap04) · [CAP05](#cap05)

<a id="kpi03"></a>
### KPI03 · Serviced local demand

**MIN(Demand, Capacity + Incoming − Outgoing)**

Local service cannot exceed either demand or capacity available after dispatch. South exports do not count as local service.

- **Where to look** — Overview / Serviced demand · Overview / Monthly chart and tooltip · Overview / Demand coverage ring · Breakdown / Monthly calculation details · Breakdown / Load by line
- **Implementation** — [Scenario.cs · Service · line 220](src/Scenario.cs#L220)
- **Excel** — `=MIN(Demand,Capacity+Incoming-Outgoing)`
- **Depends on** — [KPI02](#kpi02) · [TRF01](#trf01) · [KPI07](#kpi07) · [KPI08](#kpi08)

<a id="kpi04"></a>
### KPI04 · Local utilization (%)

**ROUND(Demand ÷ Capacity × 100, 1)**

Divide local demand by installed capacity. This ratio can exceed 100%. A zero limit has no ratio. Overview shows up to one decimal percentage point.

- **Where to look** — Overview / Utilization · Overview / Monthly chart and tooltip
- **Implementation** — [Scenario.cs · PointValue.Util · line 194](src/Scenario.cs#L194)
- **Excel** — `=ROUND(Demand/Capacity*100,1)`
- **Depends on** — [KPI02](#kpi02) · [KPI07](#kpi07)

<a id="kpi05"></a>
### KPI05 · Surplus

**MAX(0, Capacity + Incoming − Outgoing − Demand)**

Positive effective capacity left after serving local demand. Incoming and outgoing are zero for every line except H assembly.

- **Where to look** — Overview / Surplus · Overview / Monthly chart and tooltip · Breakdown / Load by line · Overview / Capacity analysis outcome · What-if / Capacity analysis outcome · Breakdown / Capacity analysis outcome
- **Implementation** — [Scenario.cs · Service · line 221](src/Scenario.cs#L221)
- **Excel** — `=MAX(0,Capacity+Incoming-Outgoing-Demand)`
- **Depends on** — [KPI02](#kpi02) · [TRF01](#trf01) · [KPI07](#kpi07) · [KPI08](#kpi08)

<a id="kpi06"></a>
### KPI06 · Shortfall

**MAX(0, Demand − Capacity − Incoming + Outgoing)**

Positive local demand left after effective capacity. Incoming adds support. Outgoing reserves capacity for the other region. The result cannot be negative.

- **Where to look** — Overview / Shortfall · Overview / Monthly chart and tooltip · Overview / Demand coverage ring · Breakdown / Load by line · Breakdown / Monthly calculation details · Overview / Months with shortfalls · Overview / Capacity analysis outcome · What-if / Capacity analysis outcome · Breakdown / Capacity analysis outcome
- **Implementation** — [Scenario.cs · Service · line 221](src/Scenario.cs#L221)
- **Excel** — `=MAX(0,Demand-Capacity-Incoming+Outgoing)`
- **Depends on** — [KPI02](#kpi02) · [TRF01](#trf01) · [KPI07](#kpi07) · [KPI08](#kpi08)

<a id="kpi07"></a>
### KPI07 · Local demand after growth

**Assigned + Incoming − Outgoing**

Local demand is the requirement after field-level growth and routing. The audit reverses dispatch from assigned work to recover the same quantity.

- **Where to look** — Overview / Monthly chart and tooltip · Overview / Demand coverage ring · What-if / Line demand · Breakdown / Monthly calculation details
- **Implementation** — [Scenario.cs · At · line 213](src/Scenario.cs#L213)
- **Excel** — `=Assigned+Incoming-Outgoing`
- **Depends on** — [GRW01](#grw01) · [REG03](#reg03) · [REG04](#reg04) · [AAS03](#aas03) · [PSB01](#psb01) · [LCV01](#lcv01) · [LCV02](#lcv02) · [MCH01](#mch01) · [MCH02](#mch02) · [MCH03](#mch03) · [MCH04](#mch04) · [MCH05](#mch05) · [BOF01](#bof01) · [BOF02](#bof02) · [BOF03](#bof03)

<a id="kpi08"></a>
### KPI08 · Effective service limit

**Capacity + Incoming − Outgoing**

Add imports and subtract exports from installed capacity. This is the limit available for local service. The audit compares it with service plus remaining surplus.

- **Where to look** — Overview / Serviced demand · Overview / Shortfall · Overview / Surplus · Breakdown / Monthly calculation details
- **Implementation** — [Scenario.cs · Service · line 219](src/Scenario.cs#L219)
- **Excel** — `=Capacity+Incoming-Outgoing`
- **Depends on** — [KPI02](#kpi02) · [TRF01](#trf01)

<a id="kpi09"></a>
### KPI09 · Chart balance label (negative = parenthesized shortfall)

**Surplus − Shortfall**

Display an unmet quantity in parentheses, surplus as a green positive value and no label at exact balance. The audit uses a negative sign for parenthesized shortfalls.

- **Where to look** — Overview / Monthly chart and tooltip
- **Implementation** — [Charts.cs · Chart · line 329](src/Charts.cs#L329)
- **Excel** — `=Surplus-Shortfall`
- **Depends on** — [KPI05](#kpi05) · [KPI06](#kpi06)

<a id="cov"></a>
## COV · Coverage

<a id="cov01"></a>
### COV01 · Demand coverage (%)

**ROUND(Serviced ÷ Demand × 100, 1)**

Divide serviced demand by local demand. With no demand, coverage is undefined. This measures demand met, while utilization measures load against capacity.

- **Where to look** — Overview / Demand coverage ring
- **Implementation** — [Charts.cs · CoverageText · line 176](src/Charts.cs#L176)
- **Excel** — `=ROUND(Serviced/Demand*100,1)`
- **Depends on** — [KPI03](#kpi03) · [KPI07](#kpi07)

<a id="cov02"></a>
### COV02 · Local portion served

**Serviced − Incoming**

Remove incoming support from service to isolate local production for local customers. The ring shows the received part separately.

- **Where to look** — Overview / Demand coverage ring · Breakdown / Load by line · Overview / Monthly chart and tooltip
- **Implementation** — [Charts.cs · Ring · line 179](src/Charts.cs#L179)
- **Excel** — `=Serviced-Incoming`
- **Depends on** — [KPI03](#kpi03) · [TRF01](#trf01)

<a id="cov03"></a>
### COV03 · Coverage ring segment (%)

**Segment ÷ Demand × 100**

Each segment represents its share of local demand. The three quantities are local service, incoming support and unmet demand. Omit zero incoming support. No segments are required for zero demand.

- **Where to look** — Overview / Demand coverage ring
- **Implementation** — [Charts.cs · Ring · line 192](src/Charts.cs#L192)
- **Excel** — `=Segment/Demand*100`
- **Depends on** — [COV02](#cov02) · [TRF01](#trf01) · [KPI06](#kpi06)

<a id="asn"></a>
## ASN · Assigned work

<a id="asn01"></a>
### ASN01 · Assigned production load

**Demand − Incoming + Outgoing**

Work assigned to a site excludes orders another site serves for it and includes orders it handles for the other site. H and A assembly transfers change assigned load.

- **Where to look** — Overview / All lines · assigned load · Heatmap / Resource × month
- **Implementation** — [Monthly.cs · MonthPlan · line 119](src/Monthly.cs#L119)
- **Excel** — `=Demand-Incoming+Outgoing`
- **Depends on** — [TRF01](#trf01) · [KPI07](#kpi07)

<a id="asn02"></a>
### ASN02 · Assigned balance

**Capacity − Assigned**

Subtract assigned work from installed capacity. Negative means shortfall, positive means surplus and zero means exactly balanced.

- **Where to look** — Overview / All lines · assigned load · Heatmap / Resource × month
- **Implementation** — [Charts.cs · Load.Gap · line 15](src/Charts.cs#L15)
- **Excel** — `=Capacity-Assigned`
- **Depends on** — [KPI02](#kpi02) · [ASN01](#asn01)

<a id="brk"></a>
## BRK · Breakdown

<a id="brk01"></a>
### BRK01 · Group demand

**SUM(LineDemands)**

Sum local requirements across the displayed group. Use the same plant filter and unit for all rows. Never add machining and assembly group totals into an engine count.

- **Where to look** — Breakdown / Group metrics · Breakdown / Line table
- **Implementation** — [Breakdown.cs · ResourceValue.Sum · line 90](src/Breakdown.cs#L90)
- **Excel** — `=SUM(LineDemands)`
- **Depends on** — [KPI07](#kpi07)

<a id="brk02"></a>
### BRK02 · Group capacity

**SUM(LineLimits)**

Sum the group's installed limits. If a required supplier limit is unknown, the group capacity is unavailable.

- **Where to look** — Breakdown / Group metrics · Breakdown / Line table
- **Implementation** — [Breakdown.cs · ResourceValue.Sum · line 90](src/Breakdown.cs#L90)
- **Excel** — `=SUM(LineLimits)`
- **Depends on** — [KPI02](#kpi02)

<a id="brk03"></a>
### BRK03 · Net support

**SUM(SignedTransfers)**

Add incoming support as positive and outgoing as negative. The two H sites together have zero net support when both are displayed.

- **Where to look** — Breakdown / Group metrics · Breakdown / Line table
- **Implementation** — [Breakdown.cs · ResourceValue.Sum · line 91](src/Breakdown.cs#L91)
- **Excel** — `=SUM(SignedTransfers)`
- **Depends on** — [TRF01](#trf01)

<a id="brk04"></a>
### BRK04 · Gross shortfalls

**SUM(LineShortfalls)**

Add positive shortfalls individually, excluding unknown limits. Surplus on another line cannot cancel this total.

- **Where to look** — Breakdown / Group metrics · Breakdown / Key insights
- **Implementation** — [Breakdown.cs · ResourceValue.Sum · line 91](src/Breakdown.cs#L91)
- **Excel** — `=SUM(LineShortfalls)`
- **Depends on** — [KPI06](#kpi06)

<a id="brk05"></a>
### BRK05 · Gross surplus

**SUM(LineSurpluses)**

Add positive surplus individually, excluding unknown limits. A group can show both gross surplus and gross shortfall.

- **Where to look** — Breakdown / Group metrics
- **Implementation** — [Breakdown.cs · ResourceValue.Sum · line 91](src/Breakdown.cs#L91)
- **Excel** — `=SUM(LineSurpluses)`
- **Depends on** — [KPI05](#kpi05)

<a id="brk06"></a>
### BRK06 · Signed net gap

**Capacity + NetSupport − Demand**

Subtract demand from capacity adjusted by signed support. A negative value indicates shortfall. For known groups this equals gross surplus minus gross shortfall.

- **Where to look** — Breakdown / Group metrics · Breakdown / Line table · Breakdown / Monthly calculation details · What-if / Net gap
- **Implementation** — [Breakdown.cs · ResourceValue.Gap · line 84](src/Breakdown.cs#L84)
- **Excel** — `=Capacity+NetSupport-Demand`
- **Depends on** — [BRK01](#brk01) · [BRK02](#brk02) · [BRK03](#brk03)

<a id="brk07"></a>
### BRK07 · Breakdown utilization (%)

**ROUND(Demand ÷ Capacity × 100, 0)**

Divide total local demand by total installed capacity. Display a whole percentage. This is a weighted ratio rather than the average of percentages. Unknown or zero capacity has no ratio.

- **Where to look** — Breakdown / Line table
- **Implementation** — [Breakdown.cs · ResourceValue.Ratio · line 85](src/Breakdown.cs#L85)
- **Excel** — `=ROUND(Demand/Capacity*100,0)`
- **Depends on** — [BRK01](#brk01) · [BRK02](#brk02)

<a id="brk08"></a>
### BRK08 · Serviced line or group

**Demand − GrossShortfall**

Subtract gross shortfall from local demand for the selected group or line. If capacity is unknown the result is unavailable.

- **Where to look** — Breakdown / Focus cards · Breakdown / Monthly calculation details
- **Implementation** — [Breakdown.cs · DrawBreakdown · line 124](src/Breakdown.cs#L124)
- **Excel** — `=Demand-GrossShortfall`
- **Depends on** — [BRK01](#brk01) · [BRK04](#brk04)

<a id="brk09"></a>
### BRK09 · Local bar before incoming work

**Demand − Shortfall − MAX(0, Support)**

For a known limit, remove shortfall and any positive incoming support from local demand. The amber segment represents supported or shipped units. Unknown limits use a neutral bar.

- **Where to look** — Breakdown / Load by line
- **Implementation** — [Breakdown.cs · DrawBars · line 288](src/Breakdown.cs#L288)
- **Excel** — `=Demand-Shortfall-MAX(0,Support)`
- **Depends on** — [KPI06](#kpi06) · [TRF01](#trf01)

<a id="brk10"></a>
### BRK10 · Largest line shortfall in group

**MAX(LineShortfalls)**

Rank by shortfall descending, then unknown limits first, then higher demand. With any known shortfall, show the largest one. A focused line overrides the group headline.

- **Where to look** — Breakdown / Focus cards
- **Implementation** — [Breakdown.cs · DrawBreakdown · line 109](src/Breakdown.cs#L109)
- **Excel** — `=MAX(LineShortfalls)`
- **Depends on** — [KPI06](#kpi06)

<a id="brk11"></a>
### BRK11 · Highest demand when no risk

**MAX(LineDemands)**

Without a shortfall, an unknown limit takes precedence. Otherwise show the highest-demand line. Exact ties preserve the original group order.

- **Where to look** — Breakdown / Focus cards
- **Implementation** — [Breakdown.cs · DrawBreakdown · line 109](src/Breakdown.cs#L109)
- **Excel** — `=MAX(LineDemands)`
- **Depends on** — [KPI07](#kpi07)

<a id="ann"></a>
## ANN · Annual totals

<a id="ann01"></a>
### ANN01 · Annual planning volume

**SUM(Months)**

Sum April through March by planning category and total. Growth, when active, is applied to source fields before summation. The import review uses its proposed inputs before scenario growth.

- **Where to look** — Import review / Demand overview · Revision History / Import totals · Logic & Rules / Calculation trace
- **Implementation** — [Review.cs · Totals · line 26](src/Review.cs#L26)
- **Excel** — `=SUM(Months)`
- **Depends on** — [DEM04](#dem04) · [KPI02](#kpi02)

<a id="ann02"></a>
### ANN02 · Sum of monthly shortfalls

**SUM(Shortfalls)**

Sum monthly gross shortfalls. A later surplus does not erase an earlier shortfall. The result follows the selected line or group.

- **Where to look** — Breakdown / Key insights
- **Implementation** — [Breakdown.cs · DrawInsights · line 344](src/Breakdown.cs#L344)
- **Excel** — `=SUM(Shortfalls)`
- **Depends on** — [BRK04](#brk04)

<a id="ann03"></a>
### ANN03 · Months over capacity

**SUM(ShortFlags)**

Count months with positive shortfall, one per affected month. Overview uses the selected line. Breakdown can use a line or group.

- **Where to look** — Breakdown / Key insights · Overview / Months with shortfalls
- **Implementation** — [Breakdown.cs · DrawInsights · line 340](src/Breakdown.cs#L340)
- **Excel** — `=SUM(ShortFlags)`
- **Depends on** — [KPI06](#kpi06)

<a id="ann04"></a>
### ANN04 · Peak monthly shortfall

**MAX(Shortfalls)**

Select the maximum monthly gross shortfall. A zero maximum means no known peak shortfall.

- **Where to look** — Breakdown / Focus cards
- **Implementation** — [Breakdown.cs · DrawBreakdown · line 122](src/Breakdown.cs#L122)
- **Excel** — `=MAX(Shortfalls)`
- **Depends on** — [BRK04](#brk04)

<a id="ann05"></a>
### ANN05 · First shortfall period (April = 1)

**MIN(AffectedPeriods)**

Select the earliest month with positive shortfall. April has index 1 and March has index 12. If none have a shortfall, no month is reported.

- **Where to look** — Breakdown / Key insights
- **Implementation** — [Breakdown.cs · DrawInsights · line 338](src/Breakdown.cs#L338)
- **Excel** — `=MIN(AffectedPeriods)`
- **Depends on** — [BRK04](#brk04)

<a id="ann06"></a>
### ANN06 · First peak period (April = 1)

**MIN(PeakPeriods)**

Choose the earliest occurrence of the largest positive shortfall. Ties go to the earlier fiscal month.

- **Where to look** — Breakdown / Focus cards
- **Implementation** — [Breakdown.cs · DrawBreakdown · line 122](src/Breakdown.cs#L122)
- **Excel** — `=MIN(PeakPeriods)`
- **Depends on** — [ANN04](#ann04)

<a id="ann07"></a>
### ANN07 · Annual SPU net gap

**AnnualCapacity − AnnualDemand**

Subtract total annual SPU demand from annual capacity. A positive net balance can coexist with shortfalls in individual months.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Planner.cs · Calculate · line 266](src/Planner.cs#L266)
- **Excel** — `=AnnualCapacity-AnnualDemand`
- **Depends on** — [ANN01](#ann01)

<a id="ann08"></a>
### ANN08 · Annual SPU installed capacity

**SUM(Months)**

Sum actual scheduled A6 machining limits at SPU across all twelve months. This can differ from multiplying one limit by twelve.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Planner.cs · Calculate · line 264](src/Planner.cs#L264)
- **Excel** — `=SUM(Months)`
- **Depends on** — [KPI02](#kpi02)

<a id="ann09"></a>
### ANN09 · Annual SPU assigned load

**SUM(Months)**

Sum monthly SPU requirements for base and PSB A6. No regional slot conversion applies to machining.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Planner.cs · Calculate · line 264](src/Planner.cs#L264)
- **Excel** — `=SUM(Months)`
- **Depends on** — [MCH01](#mch01)

<a id="ann10"></a>
### ANN10 · Annual adjusted demand

**SUM(MonthlyDemand)**

Sum April through March after growth and monthly rounding. A assembly uses slots.

- **Where to look** — Overview / Annual view
- **Implementation** — [Scenario.cs · PointValue.Sum · line 197](src/Scenario.cs#L197)
- **Excel** — `=SUM(MonthlyDemand)`
- **Depends on** — [KPI07](#kpi07)

<a id="ann11"></a>
### ANN11 · Annual installed capacity

**SUM(MonthlyCapacity)**

Add each month’s selected limit across all twelve months.

- **Where to look** — Overview / Annual view
- **Implementation** — [Scenario.cs · PointValue.Sum · line 197](src/Scenario.cs#L197)
- **Excel** — `=SUM(MonthlyCapacity)`
- **Depends on** — [KPI02](#kpi02)

<a id="ann12"></a>
### ANN12 · Annual serviced demand

**MIN(Demand, Capacity + Support)**

Use the consolidated annual limit after net monthly IUT.

- **Where to look** — Overview / Annual view
- **Implementation** — [Scenario.cs · PointValue.Sum · line 197](src/Scenario.cs#L197)
- **Excel** — `=MIN(Demand,Capacity+Support)`
- **Depends on** — [KPI03](#kpi03)

<a id="ann13"></a>
### ANN13 · Annual surplus

**MAX(0, Capacity + Support − Demand)**

Surplus and shortfall offset across months on the same resource.

- **Where to look** — Overview / Annual view
- **Implementation** — [Scenario.cs · PointValue.Sum · line 197](src/Scenario.cs#L197)
- **Excel** — `=MAX(0,Capacity+Support-Demand)`
- **Depends on** — [KPI05](#kpi05)

<a id="ann14"></a>
### ANN14 · Annual utilization (%)

**ROUND(AnnualDemand ÷ AnnualCapacity × 100, 1)**

Divide annual adjusted demand by installed capacity for the same year. Zero capacity has no percentage.

- **Where to look** — Overview / Annual view
- **Implementation** — [Scenario.cs · PointValue.Util · line 194](src/Scenario.cs#L194)
- **Excel** — `=ROUND(AnnualDemand/AnnualCapacity*100,1)`
- **Depends on** — [ANN10](#ann10) · [ANN11](#ann11)

<a id="ann15"></a>
### ANN15 · Annual coverage (%)

**ROUND(AnnualService ÷ AnnualDemand × 100, 1)**

Divide annual serviced demand by annual adjusted demand. Zero demand has no percentage.

- **Where to look** — Overview / Annual view
- **Implementation** — [Charts.cs · CoverageText · line 176](src/Charts.cs#L176)
- **Excel** — `=ROUND(AnnualService/AnnualDemand*100,1)`
- **Depends on** — [ANN12](#ann12) · [ANN10](#ann10)

<a id="ann16"></a>
### ANN16 · Annual original demand

**SUM(OriginalDemand)**

Add the twelve monthly requirements before growth.

- **Where to look** — Overview / Annual view
- **Implementation** — [Scenario.cs · PointValue.Sum · line 197](src/Scenario.cs#L197)
- **Excel** — `=SUM(OriginalDemand)`
- **Depends on** — [KPI01](#kpi01)

<a id="ann17"></a>
### ANN17 · Annual net shortfall

**MAX(0, Demand − Capacity − Support)**

Offset monthly surpluses against monthly gaps. Keep monthly dispatch unchanged.

- **Where to look** — Overview / Annual view
- **Implementation** — [Scenario.cs · PointValue.Sum · line 197](src/Scenario.cs#L197)
- **Excel** — `=MAX(0,Demand-Capacity-Support)`
- **Depends on** — [ANN10](#ann10) · [ANN11](#ann11)

<a id="ann18"></a>
### ANN18 · Monthly Skew (%)

**IF(Annual=0, 0, ROUND(100 − Monthly × 1200 ÷ MAX(1, Annual), 0))**

Compare monthly demand with the annual total divided by twelve. Above-average months have negative skew. A zero total returns zero.

- **Where to look** — Overview / Monthly chart and tooltip
- **Implementation** — [Charts.cs · Skew · line 312](src/Charts.cs#L312)
- **Excel** — `=IF(Annual=0,0,ROUND(100-Monthly*1200/MAX(1,Annual),0))`
- **Depends on** — [ANN10](#ann10)

<a id="htm"></a>
## HTM · Heatmap

<a id="htm01"></a>
### HTM01 · Assigned utilization (%)

**ROUND(Assigned ÷ Capacity × 100, 1)**

Divide assigned work by installed capacity. The heatmap tooltip uses local demand instead. A zero limit uses a status in place of a percentage.

- **Where to look** — Heatmap / Resource × month · Overview / All lines · assigned load
- **Implementation** — [Charts.cs · Load.Use · line 17](src/Charts.cs#L17)
- **Excel** — `=ROUND(Assigned/Capacity*100,1)`
- **Depends on** — [KPI02](#kpi02) · [ASN01](#asn01)

<a id="htm02"></a>
### HTM02 · Capacity status (0 green, 1 yellow, 2 red)

**IF(Capacity>=Assigned, 0, IF(Capacity × 11>=Assigned × 10, 1, 2))**

Cells display local demand. Use the gap after IUT. Exactly 10% shortfall remains yellow. Unavailable capacity is grey.

- **Where to look** — Heatmap / Resource × month · Overview / All lines · assigned load
- **Implementation** — [Inference.cs · Tier · line 98](src/Inference.cs#L98)
- **Excel** — `=IF(Capacity>=Assigned,0,IF(Capacity*11>=Assigned*10,1,2))`
- **Depends on** — [ASN02](#asn02)

<a id="htm03"></a>
### HTM03 · Total Shortfalls

**SUM(RiskFlags)**

Count every red cell across all 15 displayed lines and 12 months.

- **Where to look** — Heatmap / Summary
- **Implementation** — [Workspace.cs · HeatCounts · line 244](src/Workspace.cs#L244)
- **Excel** — `=SUM(RiskFlags)`
- **Depends on** — [HTM02](#htm02)

<a id="htm04"></a>
### HTM04 · Marginal Shortfalls

**SUM(RiskFlags)**

Count every yellow cell across all 15 displayed lines and 12 months.

- **Where to look** — Heatmap / Summary
- **Implementation** — [Workspace.cs · HeatCounts · line 245](src/Workspace.cs#L245)
- **Excel** — `=SUM(RiskFlags)`
- **Depends on** — [HTM02](#htm02)

<a id="htm05"></a>
### HTM05 · Cell with zero limit (1 = shortfall, 0 = idle)

**IF(Assigned=0, 0, 1)**

With zero capacity, zero assigned work is balanced and positive work is a red shortfall.

- **Where to look** — Heatmap / Resource × month
- **Implementation** — [Workspace.cs · Heatmap · line 296](src/Workspace.cs#L296)
- **Excel** — `=IF(Assigned=0,0,1)`
- **Depends on** — [ASN01](#asn01)

<a id="wif"></a>
## WIF · What-if

<a id="wif01"></a>
### WIF01 · Input difference

**Current − Baseline**

Subtract the working value from the temporary value of the same input and month. Blank versus known limits are shown as a change of availability.

- **Where to look** — What-if / Monthly inputs
- **Implementation** — [Dashboard.cs · DrawTrial · line 238](src/Dashboard.cs#L238)
- **Excel** — `=Current-Baseline`

<a id="wif02"></a>
### WIF02 · What-if line demand

**Assigned + Incoming − Outgoing**

Reverse the scenario's dispatch to show local demand on its comparison card. Use adjusted H2 demand directly for the supplier row.

- **Where to look** — What-if / Line demand · What-if / IUT
- **Implementation** — [Dashboard.cs · TrialValue · line 222](src/Dashboard.cs#L222)
- **Excel** — `=Assigned+Incoming-Outgoing`
- **Depends on** — [ASN01](#asn01) · [TRF01](#trf01)

<a id="wif03"></a>
### WIF03 · What-if net gap

**Capacity + Incoming − Outgoing − Demand**

Compare scenario demand against its own capacity and signed support. The card shows a signed gap. The accompanying message describes the magnitude as shortfall or surplus.

- **Where to look** — What-if / Net gap · What-if / IUT
- **Implementation** — [Breakdown.cs · ResourceValue.Gap · line 84](src/Breakdown.cs#L84)
- **Excel** — `=Capacity+Incoming-Outgoing-Demand`
- **Depends on** — [WIF02](#wif02) · [KPI02](#kpi02)

<a id="wif04"></a>
### WIF04 · Working plan demand before comparison

**Assigned + Incoming − Outgoing**

Use the working plan's own growth, priorities, shifts and inputs to obtain baseline local demand for comparison.

- **Where to look** — What-if / Line demand
- **Implementation** — [Dashboard.cs · TrialValue · line 222](src/Dashboard.cs#L222)
- **Excel** — `=Assigned+Incoming-Outgoing`
- **Depends on** — [GRW01](#grw01) · [ASN01](#asn01)

<a id="wif05"></a>
### WIF05 · Working plan net gap

**Capacity + Incoming − Outgoing − Demand**

Evaluate the baseline gap using the baseline's own transfer and capacity. The comparison does not apply the scenario's shift changes to the working plan.

- **Where to look** — What-if / Net gap
- **Implementation** — [Breakdown.cs · ResourceValue.Gap · line 84](src/Breakdown.cs#L84)
- **Excel** — `=Capacity+Incoming-Outgoing-Demand`
- **Depends on** — [WIF04](#wif04)

<a id="wif06"></a>
### WIF06 · Working plan total engines

**SUM(EligibleInputs)**

Sum eligible working quantities after baseline growth, excluding SPD. This is the comparison value beside the scenario's all-engine total.

- **Where to look** — What-if / All engines
- **Implementation** — [Dashboard.cs · DrawTrial · line 267](src/Dashboard.cs#L267)
- **Excel** — `=SUM(EligibleInputs)`
- **Depends on** — [DEM04](#dem04)

<a id="rev"></a>
## REV · Revisions

<a id="rev01"></a>
### REV01 · Annual IUT volume

**SUM(Transfers)**

Sum actual monthly engine shipments in both directions for the selected H-Series or A-Series assembly line.

- **Where to look** — Revision History / Saved scenario details · Overview / Annual view
- **Implementation** — [History.cs · Record · line 98](src/History.cs#L98)
- **Excel** — `=SUM(Transfers)`
- **Depends on** — [TRF01](#trf01)

<a id="rev02"></a>
### REV02 · Annual adjusted plan comparison

**SUM(PlanningMonths)**

Compare the full-year adjusted planning totals of the working and saved scenarios. Promotion applies the complete saved plan after confirmation.

- **Where to look** — Revision History / Saved scenario details
- **Implementation** — [History.cs · ReviewRevision · line 211](src/History.cs#L211)
- **Excel** — `=SUM(PlanningMonths)`
- **Depends on** — [DEM04](#dem04)

<a id="rev03"></a>
### REV03 · Restore legacy single shift

**SavedShift**

Older snapshots store one shift. Expand that shift across 12 × 14 schedule entries when the monthly schedule is missing. Reopening starts at 2 Shifts wherever available.

- **Where to look** — Revision History / Saved scenario details · Overview / Month shift control
- **Implementation** — [History.cs · SavedSchedule · line 130](src/History.cs#L130)
- **Excel** — `=SavedShift`

<a id="val"></a>
## VAL · Reconciliation

<a id="val01"></a>
### VAL01 · H regions conserve demand

**North + South**

Verify that the North and South H allocations together equal the three Auto H families before dispatch.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · MonthPlan · line 92](src/Monthly.cs#L92)
- **Excel** — `=North+South`
- **Depends on** — [REG03](#reg03) · [REG04](#reg04)

<a id="val02"></a>
### VAL02 · A regions conserve each pool

**North + South**

Check conservation separately for A4 and pooled A6 before converting either regional load to slots.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · AShare · line 18](src/Monthly.cs#L18)
- **Excel** — `=North+South`
- **Depends on** — [REG05](#reg05) · [REG06](#reg06)

<a id="val03"></a>
### VAL03 · Transfers balance

**NorthReceived − SouthSent**

Compare the reduction in North assigned work with the increase in South assigned work. The difference must be zero.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · MonthPlan · line 119](src/Monthly.cs#L119)
- **Excel** — `=NorthReceived-SouthSent`
- **Depends on** — [ASN01](#asn01)

<a id="val04"></a>
### VAL04 · Demand reconciles

**Serviced + Shortfall**

Service plus unmet demand must recover the local requirement. Blank H2 limits match demand.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Scenario.cs · Service · line 221](src/Scenario.cs#L221)
- **Excel** — `=Serviced+Shortfall`
- **Depends on** — [KPI03](#kpi03) · [KPI06](#kpi06)

<a id="val05"></a>
### VAL05 · Installed capacity reconciles

**LocalProduction + Exports + Surplus**

Local production for local demand, outgoing production and remaining surplus must account for the installed limit. Incoming work is not local production.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Scenario.cs · Service · line 221](src/Scenario.cs#L221)
- **Excel** — `=LocalProduction+Exports+Surplus`
- **Depends on** — [COV02](#cov02) · [KPI05](#kpi05)

<a id="val06"></a>
### VAL06 · Source quantities counted once

**SUM(EligibleInputs)**

Sum all eligible adjusted source fields once. This independent sum should equal the three planning categories combined.

- **Where to look** — Import review / Demand overview · Logic & Rules / Calculation trace
- **Implementation** — [Review.cs · PreviewValues · line 35](src/Review.cs#L35)
- **Excel** — `=SUM(EligibleInputs)`
- **Depends on** — [DEM04](#dem04)

<a id="val07"></a>
### VAL07 · PPT section and summary checks

**SUM(Components)**

Compare retained presentation section totals and summary rows against their component sums. Include SPD engines only for the grand total. Use the original parsed snapshot.

- **Where to look** — Import review / Source check
- **Implementation** — [Imports.cs · ReadSlides · line 155](src/Imports.cs#L155)
- **Excel** — `=SUM(Components)`
- **Depends on** — [IMP03](#imp03) · [IMP04](#imp04)

<a id="val08"></a>
### VAL08 · Supply and machining warning count

**SUM(RiskFlags)**

Count internal machining and outside-supply shortfalls. These warnings are separate from assembly service.

- **Where to look** — Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · MonthPlan · line 131](src/Monthly.cs#L131)
- **Excel** — `=SUM(RiskFlags)`
- **Depends on** — [ASN02](#asn02) · [BOF04](#bof04)

<a id="val09"></a>
### VAL09 · Shift order (1 = valid)

**IF(ThreeShift>=TwoShift, 1, 0)**

Where both shift values exist, confirm that the 3S limit is at least the 2S limit. A lower 3S value blocks acceptance.

- **Where to look** — Import review / Capacity limits · What-if / Monthly inputs
- **Implementation** — [Imports.cs · ValidateLimits · line 338](src/Imports.cs#L338)
- **Excel** — `=IF(ThreeShift>=TwoShift,1,0)`
- **Depends on** — [CAP03](#cap03)

<a id="val10"></a>
### VAL10 · Overview vs Breakdown local demand

**BreakdownDemand**

Compare the local requirement sent to Overview with the matching Breakdown line. The two views should use the same demand basis.

- **Where to look** — Breakdown / Monthly calculation details · Overview / Monthly chart and tooltip
- **Implementation** — [Breakdown.cs · ResourceAt · line 97](src/Breakdown.cs#L97)
- **Excel** — `=BreakdownDemand`
- **Depends on** — [KPI07](#kpi07)

<a id="val11"></a>
### VAL11 · What-if vs heatmap signed balance

**AssignedGap**

Compare What-if's signed scenario gap with the corresponding assigned-load heatmap balance. They should agree even when local and assigned utilization differ.

- **Where to look** — What-if / Net gap · Heatmap / Resource × month
- **Implementation** — [Charts.cs · Load.Gap · line 15](src/Charts.cs#L15)
- **Excel** — `=AssignedGap`
- **Depends on** — [ASN02](#asn02) · [WIF03](#wif03)

<a id="val12"></a>
### VAL12 · Imported section totals vs line demand

**PreviewQuantity**

Compare the pre-growth monthly review calculation with the original demand KPI for the same current raw inputs. Combined and split routes must use the same field interpretation.

- **Where to look** — Import review / Monthly totals · Breakdown / Monthly calculation details
- **Implementation** — [Review.cs · PreviewValues · line 37](src/Review.cs#L37)
- **Excel** — `=PreviewQuantity`
- **Depends on** — [KPI01](#kpi01)

<a id="val13"></a>
### VAL13 · H support cannot exceed either limit

**MIN(NorthUnmet, SouthSurplus)**

Support must equal the smaller of unmet North orders and unused South capacity after local production. North also supplies South when their positions reverse.

- **Where to look** — Overview / IUT · Logic & Rules / Calculation trace
- **Implementation** — [Monthly.cs · MonthPlan · line 107](src/Monthly.cs#L107)
- **Excel** — `=MIN(NorthUnmet,SouthSurplus)`
- **Depends on** — [HAS02](#has02) · [HAS03](#has03)

<a id="inf"></a>
## INF · Capacity advice

<a id="inf01"></a>
### INF01 · Capacity target at current support

**Capacity + Shortfall**

Add the uncovered demand to the current monthly limit. Keep current transfers. Use A6-equivalent slots for A assembly and engines elsewhere. A covered line retains its current limit. Unknown supplier limits have no target.

- **Where to look** — Overview / Capacity analysis outcome · What-if / Capacity analysis outcome · Breakdown / Capacity analysis outcome
- **Implementation** — [Inference.cs · Target · line 15](src/Inference.cs#L15)
- **Excel** — `=Capacity+Shortfall`
- **Depends on** — [KPI02](#kpi02) · [KPI06](#kpi06)

<a id="inf02"></a>
### INF02 · Alternative shift

**5 − SelectedShift**

Compare 2S with 3S for this line and month only. Skip fixed limits. The saved schedule stays unchanged.

- **Where to look** — Overview / Capacity analysis outcome · What-if / Capacity analysis outcome · Breakdown / Capacity analysis outcome
- **Implementation** — [Inference.cs · AssessLine · line 57](src/Inference.cs#L57)
- **Excel** — `=5-SelectedShift`
- **Depends on** — [CAP03](#cap03)

<a id="inf03"></a>
### INF03 · Shortfall at alternative shift

**MAX(0, Demand − OtherCapacity − OtherSupport)**

Recalculate the month at the alternative shift. Support received is positive and dispatched support is negative. Any remaining shortfall is the additional capacity still required.

- **Where to look** — Overview / Capacity analysis outcome · What-if / Capacity analysis outcome · Breakdown / Capacity analysis outcome
- **Implementation** — [Inference.cs · AssessLine · line 60](src/Inference.cs#L60)
- **Excel** — `=MAX(0,Demand-OtherCapacity-OtherSupport)`
- **Depends on** — [INF02](#inf02) · [KPI06](#kpi06) · [TRF01](#trf01)

<a id="inf04"></a>
### INF04 · Shortfall reduction

**CurrentShortfall − OtherShortfall**

A positive result measures how much of the current shortfall a shift change covers. A negative result indicates a larger shortfall.

- **Where to look** — Overview / Capacity analysis outcome · What-if / Capacity analysis outcome · Breakdown / Capacity analysis outcome
- **Implementation** — [Inference.cs · Reduction · line 16](src/Inference.cs#L16)
- **Excel** — `=CurrentShortfall-OtherShortfall`
- **Depends on** — [KPI06](#kpi06) · [INF03](#inf03)

<a id="inf05"></a>
### INF05 · Effect of South shift on North

**OtherNorthShortfall − CurrentNorthShortfall**

Only for South H assembly. A positive value warns against lowering South capacity even when South demand is covered. A negative value shows how much more demand North can serve.

- **Where to look** — Overview / Capacity analysis outcome · What-if / Capacity analysis outcome · Breakdown / Capacity analysis outcome
- **Implementation** — [Inference.cs · AssessLine · line 66](src/Inference.cs#L66)
- **Excel** — `=OtherNorthShortfall-CurrentNorthShortfall`
- **Depends on** — [INF02](#inf02) · [TRF03](#trf03)
