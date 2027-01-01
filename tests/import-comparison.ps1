param([string]$App="EnginePlanner.exe",[string]$Screens="",[string]$Inputs="$HOME/Downloads")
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
function Call-Plan($name,[object[]]$values=@()){[Planner].GetMethod($name,$flags).Invoke($p,$values)}
function Call-Static($name,[object[]]$values){[Planner].GetMethod($name,$sf).Invoke($null,$values)}
$ui=Get-Field root
$file=(Resolve-Path Practice-Capacity.xlsx).Path
$draft=Call-Static ReadCapacityFile @($file)
Call-Plan ApplyCapacityDraft @($draft,$null,$file)
$cap=[Planner].GetField("savedCapacity",$flags).GetValue($p)
foreach($kind in '6+6','9+3'){
 $name=if($kind -eq '6+6'){'FY27_6plus6_Synthetic.pptx'}else{'9+3.xlsx'}
 $method=if($kind -eq '6+6'){'ParsePowerPoint'}else{'ParseDemand'}
 $path=(Resolve-Path (Join-Path $Inputs $name)).Path
 Call-Static ValidatePlanFile @($path)
 if((Call-Static SuggestedKind @($name)) -ne $kind){throw 'Suggestion'}
 [Planner].GetField('pendingKind',$flags).SetValue($p,$kind)
 $trace=Get-Field importTrace
 $trace.Clear()
 $argsIn=[object[]]::new(3)
 $argsIn[0]=$path;$argsIn[1]=$cap;$argsIn[2]=$trace
 $data=[Planner].GetMethod($method,$sf).Invoke($null,$argsIn)
 if($kind -eq '9+3'){
  if($data[0][0] -ne 1115 -or $data[0][1] -ne 5176 -or $data[8][1] -ne 5417 -or $data[10][1] -ne 5304){throw 'Auto reconciliation'}
  if($data[0][6] -ne 873 -or $data[8][7] -ne 1772){throw 'PSB changed'}
 }
 $review=Call-Plan BuildReview @($data,$name,'Verify actuals',1)
 $tabs=$review.Content.Children | Where-Object {$_ -is [Windows.Controls.TabControl]}
 $cells=$tabs.Items[2].Content.Content.Children
 $cutoff=[int]$kind.Substring(0,1)
 if(!($cells|Where-Object Name -eq 'Field0Month0').IsReadOnly -or ($cells|Where-Object Name -eq "Field0Month$cutoff").IsReadOnly){throw 'Review lock'}
 Call-Plan AcceptImport @($data,$path,$false,$false,'Test')
 if((Get-Field activeKind) -ne $kind){throw 'Category'}
 (Get-Field period).SelectedIndex=0
 if($ui.FindName('Fields').IsEnabled){throw 'Editor lock'}
 Call-Plan ChangeGrowth @([decimal]10)
 foreach($m in 0..11){
  $x=Call-Plan Adjusted @($data[$m],$m)
  $expected=if($m -lt $cutoff){$data[$m][0]}else{[math]::Round($data[$m][0]*1.1,0,'AwayFromZero')}
  if($x[0] -ne $expected){throw "Growth $m"}
 }
 $audit=Call-Plan VerifyPlan
 $audit.Rows | Where-Object Status -eq Failed | ForEach-Object {throw "$($_.Rule.Id) $($_.Excel) $($_.Actual)"}
 if($kind -eq '9+3' -and @($audit.Rows|Where-Object {$_.Rule.Id -eq 'IMP08' -and $_.Status -eq 'Passed'}).Count -ne 36){throw 'Reconciliation audit'}
 "$kind audit passed"
 Call-Plan ChangeGrowth @([decimal]0)
}
$p=[Planner].GetConstructor($flags,$null,[type[]]@([string]),$null).Invoke(@($folder.PSObject.BaseObject))
$ui=Get-Field root
$records=Call-Plan HistoryRows
$legacy=[System.Xml.Linq.XElement]::new($records[0])
$legacy.Attribute("plan").Remove()
$legacy.SetAttributeValue("id","legacy")
$legacy.Save((Join-Path $folder "legacy.xml"))
$entries=Call-Plan PlanCategories
if($entries.Count -ne 2 -or (Call-Plan HistoryRows).Count -ne 4){throw 'Missing saved demand'}
foreach($entry in $entries){
 Call-Plan OpenSavedDemand @($entry)
 $other=Call-Plan CompareOptions
 if(!$other -or $other.Kind -eq (Get-Field activeKind)){throw 'Comparison options'}
 $chosen=[Planner].GetField("comparisons",$flags).GetValue($p)
 $available=[Planner].GetMethod("CompareOptions",$flags).Invoke($p,@())
 $picker=Call-Plan ComparisonPicker @($available,$chosen)
 $box=$picker.Children[2].Content.Children[0].Child
 if($box.IsChecked -or $chosen.Count){throw "Unexpected preselection"}
 $box.IsChecked=$true
 $box.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent))
 if($chosen.Count -ne 1 -or $chosen[0].File -ne $other.File){throw 'Picker selection'}
 Render-Panel $picker 560 315 "Plan-picker-$($other.Kind)"
 Call-Plan UpdateComparisonControls
 Call-Plan Draw
 if($ui.FindName('RingCard').Visibility -ne 'Collapsed' -or $ui.FindName('CompareSummary').Visibility -ne 'Visible'){throw 'Full width summary'}
 if($ui.FindName('CompareInsights').Children.Count -lt 6){throw 'Missing inference'}
 if(!$ui.FindName('CompareToggle').IsChecked){throw 'Toggle'}
 $insights=$ui.FindName('CompareInsights')
 $summary=($insights.Children | Where-Object {$_ -is [Windows.Controls.Border]})[-1].Child
 if($other.Kind -eq '6+6' -and ($summary.Children[5].Children[$summary.Children[5].Children.Count-1].Text -ne '36,328' -or $summary.Children[6].Children[$summary.Children[6].Children.Count-1].Text -notmatch '8,958')){throw 'Monthly gap summary'}
 $series=Call-Plan CompareSeries @($other,([Planner].GetField("baseline",$flags).GetValue($p)))
 $sum=($series.Values|Measure-Object Need -Sum).Sum
 "$($other.Kind) machining total $sum"
 if($other.Kind -eq '9+3' -and $sum -ne 274320){throw "Machining $sum"}
 if($other.Kind -eq '6+6' -and $sum -ne 287330){throw "Machining $sum"}
 if($other.Kind -eq '9+3'){
  Call-Plan ToggleRail @($true)
  Render-Panel $ui 1360 1520 'Compare-expanded'
  Call-Plan ToggleRail @($false)
  Render-Panel $ui 390 1200 'Compare-narrow'
 }
 Render-Panel $ui 1440 1530 "Compare-$($other.Kind)"
 if($Screens){
  $panel=$ui.FindName("ComparisonPanel")
  $axis=$panel.Children[1].Children[0]
  if($axis.Children[0].Tag -ne "ValueAxis" -or $axis.Children[5].Child.Text -ne "INC/DEC"){throw "Missing comparison scale or INC/DEC row"}
  if(!($axis.Children[0].Children|Where-Object Tag -eq "CapacityLabel") -or $axis.Children[1].Text -ne "Monthly Skew"){throw "Original chart scale"}
  $layer=$panel.Children[1].Children[1]
  $grid=$layer.Children[0]
  $marker=$layer.Children[1].Children[0]
  if($marker.Tag -ne 'CapacityRule' -or [Windows.Controls.Grid]::GetColumnSpan($marker) -ne 12){throw 'Expected one continuous capacity line'}
  foreach($group in $grid.Children){
   $body=$group.Children[0].Child
   if($body.Children[2].Children.Count -ne 2){throw "Skew or capacity bar missing"}
  }
  if($grid.Columns -ne 12 -or $grid.Children.Count -ne 12 -or $grid.ActualWidth -gt $panel.ActualWidth -or $panel.Children.Count -ne 2){throw "Monthly chart must fit in one row"}
 }
 (Get-Field viewBox).SelectedIndex=1
 Render-Panel $ui 860 1200 "Annual-$($other.Kind)"
 if($ui.FindName("ComparisonPanel").Children[1].Children[0].Children[2].Child.Text -ne "INC/DEC"){throw "Annual change label"}
 (Get-Field viewBox).SelectedIndex=0
 (Get-Field processBox).SelectedIndex=1
 (Get-Field familyBox).SelectedItem='H'
 (Get-Field period).SelectedIndex=9
 Render-Panel $ui 1440 1550 "H-overall-$($other.Kind)"
 (Get-Field plantBox).SelectedItem='North'
 Render-Panel $ui 1440 1540 "H-assembly-$($other.Kind)"
 (Get-Field plantBox).SelectedItem='H1'
 Call-Plan Draw
 (Get-Field familyBox).SelectedIndex=0
 (Get-Field processBox).SelectedIndex=0
 (Get-Field plantBox).SelectedIndex=0
 Call-Plan ClearComparison
 Call-Plan Draw
 if($other.Kind -eq '9+3'){
  (Get-Field processBox).SelectedIndex=1
  (Get-Field familyBox).SelectedItem='H'
  Render-Panel $ui 1440 1400 'Original-H-Assembly'
  if(!($ui.FindName('Plot').Children | Where-Object Text -eq 'Monthly Skew')){throw 'Missing original skew'}
  (Get-Field familyBox).SelectedIndex=0
  (Get-Field processBox).SelectedIndex=0
 }
 if($ui.FindName('RingCard').Visibility -ne 'Visible' -or $ui.FindName('CompareSummary').Visibility -ne 'Collapsed'){throw 'Baseline restoration'}
 if($ui.FindName('Plot').Visibility -ne 'Visible'){throw 'Restore chart'}
}
'Comparison, plan switching, grouped assembly, annual and monthly views passed'
