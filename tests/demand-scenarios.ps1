param([string]$App="EnginePlanner.exe",[string]$Screens="",[string]$Deck="")
$ErrorActionPreference="Stop"
Add-Type -AssemblyName PresentationFramework
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$sf=[Reflection.BindingFlags]'Static,NonPublic'
[void][Reflection.Assembly]::LoadFrom((Resolve-Path $App))
$folder=Join-Path ([IO.Path]::GetTempPath()) ('EnginePlannerTest-'+[guid]::NewGuid().ToString('N'))
$p=[Planner].GetConstructor($flags,$null,[type[]]@([string]),$null).Invoke(@($folder.PSObject.BaseObject))
function Get-Field($name){[Planner].GetField($name,$flags).GetValue($p)}
function Render-Panel($root,$w,$h,$name){
 if(!$Screens){return}
 $size=[Windows.Size]::new($w,$h)
 1..3 | ForEach-Object {$root.Measure($size); $root.Arrange([Windows.Rect]::new($size));$root.UpdateLayout()}
 $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($w,$h,96,96,[Windows.Media.PixelFormats]::Pbgra32)
 $bitmap.Render($root)
 $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
 $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
 $f=[IO.File]::Create((Join-Path (Resolve-Path $Screens) "$name-$w.png"))
 try{$encoder.Save($f)}finally{$f.Dispose()}
}
function Invoke-PlannerMethod($name,[object[]]$arguments=@()){[Planner].GetMethod($name,$flags).Invoke($p,$arguments)}
function Press-Calculation($b){$b.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
$ui=Get-Field root
$data=[Planner].GetMethod('ReadBook',$sf).Invoke($null,@((Resolve-Path 'Volume inputs.xlsx').Path))
[Planner].GetField('source',$flags).SetValue($p,$data)
Invoke-PlannerMethod Activate @($null,'FY27 workbook')
(Get-Field period).SelectedIndex=0
Invoke-PlannerMethod Navigate @(1)
$panel=$ui.FindName('DemandTools')
function Open-Editor($id){Press-Calculation $ui.FindName('InputTabs').Children[$id]}
function Get-Sites { $row=[Planner].GetMethod('ParseRow',$sf).Invoke($null,(,((Get-Field edits)[0])));(Invoke-PlannerMethod Plan @($row,0)).Sites }
function Apply-Quantity($value){
 $bar=$panel.Children[1]
 $box=($bar.Children | Where-Object {$_ -is [Windows.Controls.StackPanel] -and $_.Children[1] -is [Windows.Controls.TextBox]}).Children[1]
 $box.Text="$value"
 if(!$bar.Children[$bar.Children.Count-1].IsEnabled){throw $panel.Children[2].Child.Text}
 Press-Calculation $bar.Children[$bar.Children.Count-1]
}
$savedShifts=(Get-Field shifts) -join ','
$boxes=Get-Field inputs
function Set-ByPopup($field,$value,$kind){
 Press-Calculation $boxes[$field].Parent.Children[1]
 $popup=(Get-Field adjustment).Child.Child
 $popup.Children[1].Children[$kind].Children[1].Text="$value"
 Press-Calculation $popup.Children[3].Children[0]
}
if($Deck){
 $rows=[Planner].GetMethod('ReadPowerPoint',$sf).Invoke($null,@((Resolve-Path $Deck).Path,$data))
 Invoke-PlannerMethod Activate @($rows,'Engine FY27 volumes.pptx')
 (Get-Field period).SelectedIndex=9
 Invoke-PlannerMethod Navigate @(1)
 $ui.FindName('ImpactLine').SelectedIndex=10
 Render-Panel $ui 1360 1260 'monthly-demand'
 $tabs=$ui.FindName('InputTabs')
 if($Screens -and ([Math]::Abs($tabs.Children[0].ActualWidth-$tabs.Children[1].ActualWidth) -gt 1 -or $tabs.ActualWidth -lt $ui.FindName('InputCard').ActualWidth-40)){throw 'Uneven or narrow tabs'}
 if($boxes[17].Text -ne '591' -or $boxes[44].Text -ne '0' -or (Get-Field zdSources).Text -ne '566 base + 25 MHCV'){throw 'LCV display'}
 if(((Get-Field sectionTotals) | ForEach-Object { [int]$_.Text.Replace(',','') } | Measure-Object -Sum).Sum -ne 27336){throw 'Source group totals'}
 $boxes[17].Text='-1'
 if($ui.FindName('Save').IsEnabled){throw 'Invalid ZD30'}
 $boxes[17].Text='0'
 $boxes[17].Text='1182'
 $jan=(Get-Field edits)[9]
 if($jan[17] -ne '1132' -or $jan[26] -ne '50' -or $jan[44] -ne '0'){throw 'Source mix'}
 $boxes[44].Text='11'
 Set-ByPopup 17 10 0
 if($boxes[17].Text -ne '650' -or $jan[44] -ne '11'){throw 'LCV baseline or PSB isolation'}
 Invoke-PlannerMethod ChangeGrowth @([decimal]10)
 Invoke-PlannerMethod Navigate @(0)
 Invoke-PlannerMethod Navigate @(1)
 if([int]$boxes[17].Text -ne 715){throw 'Growth on combined LCV'}
 $check=Invoke-PlannerMethod VerifyPlan
 if(@($check.Rows | Where-Object Status -eq Failed).Count){throw 'LCV audit'}
 $ui.FindName('Reset').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
 Invoke-PlannerMethod ChangeGrowth @([decimal]0)
 if($boxes[17].Text -ne '591' -or $boxes[44].Text -ne '0'){throw 'LCV reset'}
 Render-Panel $ui 850 1120 'monthly-small'
 Invoke-PlannerMethod Activate @($null,'FY27 workbook')
 (Get-Field period).SelectedIndex=0
 Invoke-PlannerMethod Navigate @(1)
 'January totals, pooled LCV edit, growth, audit and reset passed'
}
Set-ByPopup 0 10 0
Set-ByPopup 0 5 0
if([int]$boxes[0].Text -ne [Math]::Round(1.05*$data[0][0],[MidpointRounding]::AwayFromZero)){throw 'Demand percentage'}
Set-ByPopup 0 73 1
if([int]$boxes[0].Text -ne ($data[0][0]+73)){throw 'Demand units'}
Set-ByPopup 24 50 1
if($boxes[24].Text -ne '50'){throw 'Zero baseline'}
Press-Calculation $ui.FindName('Reset')
Open-Editor 1
Render-Panel $ui 1360 1040 'plant-edit'
$before=Get-Sites
$total=$before[0]+$before[3]+$before[6]
Apply-Quantity ($total+200)
$after=Get-Sites
if(($after | Measure-Object -Sum).Sum -ne ($before | Measure-Object -Sum).Sum+200 -or $after[1] -ne $before[1]){throw 'Plant edit'}
if($ui.FindName('InputTabs').Children.Count -ne 2){throw 'Tab count'}
if((Get-Field period).Parent.Parent -ne $ui.FindName('Tuning') -or $ui.FindName('Tuning').Parent -ne $ui.FindName('TrialOptions')){throw 'Month placement'}
$panel.Children[1].Children[0].Children[1].SelectedIndex=1
Apply-Quantity 10
Apply-Quantity 5
$five=Get-Sites
if(($five[0]+$five[3]+$five[6]) -ne [Math]::Round(1.05*$total,[MidpointRounding]::AwayFromZero)){throw 'Compounded percentage'}
Render-Panel $ui 1360 1080 'plant-percent'
$panel.Children[1].Children[0].Children[1].SelectedIndex=2
$panel.Children[0].Children[2].Children[1].SelectedIndex=1
Apply-Quantity 100
Apply-Quantity 73
$final=Get-Sites
if($final[0] -ne $before[0]+73){throw 'Compounded units'}
if($panel.Children[3].Children[5].Content.Children[1].Text -notmatch '73.*%'){throw 'Cell change'}
Render-Panel $ui 1360 1100 'plant-units'
Render-Panel $ui 860 1020 'plant-small'
Render-Panel $ui 1360 1100 'plant-wide'
$ui.FindName('Viewport').ScrollToEnd()
Render-Panel $ui 1360 890 'plant-advice'
$panel.Children[1].Children[1].Children[1].Text='-999999'
if($panel.Children[1].Children[3].IsEnabled){throw 'Negative demand enabled'}
$run=Invoke-PlannerMethod VerifyPlan
$fail=@($run.Rows | Where-Object Status -eq Failed)
if($fail.Count){$fail | Select-Object -First 5 Scope,Excel,Actual,Expected;throw 'audit'}
"Passed $($run.Rows.Count) checks"
if(!(Invoke-PlannerMethod Record @('Scenario','Test',$true,$null))){throw 'save'}
$entry=[System.Xml.Linq.XElement]::Load((Get-ChildItem $folder -Filter '*.xml' | Select-Object -First 1).FullName)
Invoke-PlannerMethod Reset @(0)
if(((Get-Sites) -join ',') -ne ($before -join ',')){throw 'reset'}
Invoke-PlannerMethod LoadRevision @($entry,$false)
if(((Get-Sites) -join ',') -ne ($final -join ',')){throw 'restore'}
Invoke-PlannerMethod Navigate @(1)
Open-Editor 1
$panel.Children[0].Children[2].Children[1].SelectedIndex=0
$panel.Children[1].Children[0].Children[1].SelectedIndex=1
$panel.Children[1].Children[2].IsChecked=$true
Apply-Quantity -10
$reduced=Get-Sites
if(($reduced[0]+$reduced[3]+$reduced[6]) -ne [Math]::Round(0.9*$total,[MidpointRounding]::AwayFromZero)){throw 'Percentage reduction'}
foreach($m in 0..11){
 if(!(Get-Field siteWeights)[$m]){throw "Month $m"}
 foreach($i in [Planner].GetProperty('capacityFields',$sf).GetValue($null,$null)){
   $v=(Get-Field edits)[$m][$i]
   if($v -ne $(if($data[$m][$i] -lt 0){''}else{"$($data[$m][$i])"})){throw 'Limit changed'}
 }
}
if($savedShifts -ne ((Get-Field shifts) -join ',')){throw 'Shift changed'}
$os=Get-Field operatingShifts
Press-Calculation $os.Children[1]
$sh=Get-Field shifts
if(($sh[0..13] -notcontains 3) -or ($sh[14..167] -contains 3)){throw 'Monthly scope'}
$os.Children[2].IsChecked=$true
Press-Calculation $os.Children[2]
Press-Calculation $os.Children[1]
if(((Get-Field shifts)[154..167] -notcontains 3)){throw 'Annual scope'}
Press-Calculation $os.Children[0]
if((Get-Field shifts) -contains 3){throw 'Shift reset'}
Invoke-PlannerMethod ChangeGrowth @([decimal]10)
$run=Invoke-PlannerMethod VerifyPlan
$fail=@($run.Rows | Where-Object Status -eq Failed)
if($fail.Count){$fail | Select-Object -First 5 Scope,Excel,Actual,Expected;throw 'growth audit'}
"Growth and 12 monthly reductions passed $($run.Rows.Count) checks"
[Planner]::CheckAudit()
if($Deck){[Planner]::CheckFY27((Resolve-Path $Deck).Path,(Resolve-Path 'Volume inputs.xlsx').Path)}
[Planner]::Check()
