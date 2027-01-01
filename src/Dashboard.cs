using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Markup;
using System.Xml.Linq;

public partial class Planner {
    const string Dark=Navy,Muted="#49637B",Green=Forest,Warn=Scarlet,Pale="#E3F4EC";
    readonly Grid root;
    ScrollViewer Viewport {get{return Ui<ScrollViewer>("Viewport");}}
    T Ui<T>(string name) where T:FrameworkElement {return (T)root.FindName(name);}
    Button Btn(string name){return Ui<Button>(name);}
    TextBlock Txt(string name){return Ui<TextBlock>(name);}
    static readonly string DefaultBook=Path.Combine(Path.GetDirectoryName(typeof(Planner).Assembly.Location),"Volume inputs.xlsx");
    string book=DefaultBook;
    bool busy,dirty,compact;
#if DEMO
    readonly bool startedInDemo=true;
#else
    readonly bool startedInDemo=false;
#endif
    int tab;
    static Planner(){
        // Leave popup list scrolling to its ScrollViewer. Never cycle a focused choice.
        EventManager.RegisterClassHandler(typeof(ComboBox),Mouse.PreviewMouseWheelEvent,new MouseWheelEventHandler(delegate(object sender,MouseWheelEventArgs e){
            var box=(ComboBox)sender;
            if(box.IsDropDownOpen){
                var origin=e.OriginalSource as DependencyObject;
                while(origin is Visual&&origin!=box){
                    if(origin is ScrollViewer)return;
                    origin=VisualTreeHelper.GetParent(origin);
                }
            }
            e.Handled=true;
        }));
    }
    public Planner():this(null){}
    internal Planner(string archive){
        testArchive=archive;
        Title="Engine planner"; Width=Math.Min(1360,SystemParameters.WorkArea.Width);Height=Math.Min(920,SystemParameters.WorkArea.Height);
        MinWidth=320;MinHeight=340;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new FontFamily("Segoe UI");FontSize=16;UseLayoutRounding=true;
        using(var stream=typeof(Planner).Assembly.GetManifestResourceStream("Dashboard.xaml"))
            root=(Grid)XamlReader.Load(stream);
        Content=root;
        BuildScenario();
        BuildBreakdown();
        BuildInputs();
        Ui<CheckBox>("Filter").Click+=delegate{Draw();};
        period.SelectionChanged+=delegate{if(source!=null)ShowMonth();};
        Btn("Capacity").Click+=delegate{Pick(true);};
        Btn("Save").Click+=delegate{SaveScenario();};
        Btn("Revert").Click+=delegate{ResetTrial();};
        Btn("ShowTrial").Click+=delegate{int key=Ui<ComboBox>("ImpactLine").SelectedIndex;OpenLine(key,period.SelectedIndex);};
        Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
            if(dirty&&!DiscardTrial())e.Cancel=true;
        };
        Btn("Import").Click+=delegate{Pick();};
        Btn("Sample").Visibility=File.Exists(SamplePath)?Visibility.Visible:Visibility.Collapsed;
        Btn("Sample").Click+=delegate{ImportFile(SamplePath,false,false,true);};
        Btn("StartCapacity").Click+=delegate{Pick(true);};
        Btn("StartDemand").Click+=delegate{Pick();};
        Btn("Reset").Click+=delegate{int m=period.SelectedIndex;Reset(m);ResetMonthEvidence(m);if(scenarioValues!=null)dirty=true;Array.Copy(baseShifts,Slot(0,m),shifts,Slot(0,m),resources.Length);ShowMonth();};
        BuildNavigation();


        PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key>=Key.D1&&e.Key<=Key.D6){
                Navigate(e.Key-Key.D1);e.Handled=true;return;
            }
            if(e.Key==Key.Escape){
                if(detail!=null&&detail.IsOpen)detail.IsOpen=false;
                else if(smallWindow)ToggleRail(false);
            }
            if((e.Key==Key.PageDown||e.Key==Key.PageUp)&&Keyboard.Modifiers==ModifierKeys.None&&
                !(Keyboard.FocusedElement is TextBox)&&!(Keyboard.FocusedElement is ComboBox)){
                var scroll=Viewport.Visibility==Visibility.Visible?Viewport:Ui<ScrollViewer>("NavScroll");
                if(e.Key==Key.PageDown)scroll.PageDown();else scroll.PageUp();
                e.Handled=true;
            }
            if(e.Key==Key.O && Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Pick();}
        };
        AllowDrop=true;
        PreviewDragOver+=delegate(object sender,DragEventArgs e){
            e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
        };
        PreviewDrop+=delegate(object sender,DragEventArgs e){
            e.Handled=true;var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths!=null && paths.Length==1)ImportFile(paths[0]);else Notice("Drop one file at a time.");
        };
        try{ReadSavedCapacity();}
        catch(Exception e){Notice("Saved capacity could not be read. Import capacity again. "+e.Message);}
        Navigate(0);
    }
    int editTab;
    readonly TextBlock[] priorValues=new TextBlock[fields.Length];
    static readonly int[] inputLines={3,1,2,5,0,13,13,13,3,4,4,5,6,0,1,2,8,10,7,8,9,10,11,12,0,8,10,-1,-1,14,13,13,3,4,4,5,6,8,10,0,1,2,7,9,10};
    static readonly string[] editTitles={"Demand","Assembly","Machining","BOF & SPD"};
    void BuildInputs(){
        var line=Ui<ComboBox>("ImpactLine");
        line.ItemsSource=resources.Concat(new[]{"H2 BOF"}).ToArray();
        line.SelectedIndex=resourceBox.SelectedIndex;
        line.SelectionChanged+=delegate{if(tab==1)DrawTrial();};
        var tabs=Ui<UniformGrid>("InputTabs");
        for(int n=0;n<editTitles.Length;n++){
            int id=n;
            var button=new Button{Padding=new Thickness(3),Margin=new Thickness(2,2,2,2)};
            AutomationProperties.SetName(button,editTitles[n]);
            button.Click+=delegate{SelectEditor(id);line.SelectedIndex=new[]{resourceBox.SelectedIndex,3,0,11}[id];};
            tabs.Children.Add(button);
        }
        var panel=Ui<UniformGrid>("Fields");
        string[] sections={"Auto","LCV","PSB","H & PSB assembly","A & LCV assembly","3 shifts","2 shifts","BOF","SPD · reference only"};
        int[][] groups={new[]{0,1,2,3,4},new[]{16,17,26},new[]{5,6,7,24,25,44},new[]{8,32,9,33,10,34,30,31},new[]{11,35,12,36,19,37,21,38},
            new[]{13,14,15,18,20},new[]{39,40,41,42,43},new[]{22,23,29},new[]{27,28}};
        for(int k=0;k<groups.Length;k++){
            var box=new StackPanel();
            panel.Children.Add(new Border{Child=box,Margin=new Thickness(5,0,5,8),VerticalAlignment=VerticalAlignment.Top});
            box.Children.Add(new Border{Child=Label(sections[k],15,Ocean,true),Background=Ink("#E8F2FF"),Padding=new Thickness(10,6,10,6),CornerRadius=new CornerRadius(6)});
            foreach(int index in groups[k]){
                int i=index;
                var label=new DockPanel{Margin=new Thickness(3,7,3,3)};
                var prior=priorValues[i]=Label("",12,Muted);
                DockPanel.SetDock(prior,Dock.Right);label.Children.Add(prior);
                label.Children.Add(Label(FieldTitle(i),13,Navy,true));box.Children.Add(label);
                var row=new DockPanel();
                var input=inputs[i]=new TextBox{MinHeight=38,Padding=new Thickness(8,0,8,0),VerticalContentAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Right};
                AutomationProperties.SetName(input,sections[k]+" "+FieldTitle(i));
                input.TextChanged+=delegate{
                    if(loading||demandFields.Contains(i)&&IsActual(period.SelectedIndex))return;
                    dirty=true;
                    int month=period.SelectedIndex;
                    edits[month][i]=input.Text;
                    if(demandFields.Contains(i)&&i!=27&&i!=28){
                        overrides[month,i]=null;
                        if(Valid(input.Text)&&growth!=0){
                            decimal exact=int.Parse(input.Text)/(growth== -100?1:1+growth/100);
                            overrides[month,i]=growth== -100?-exact:exact;
                            edits[month][i]=Math.Min(9999999,decimal.Round(exact,0,MidpointRounding.AwayFromZero)).ToString();
                        }
                    }
                    RefreshView();
                    if(tab==1&&inputLines[i]>=0)line.SelectedIndex=inputLines[i];
                };
                var minus=Step(input,-1,i);var plus=Step(input,1,i);
                DockPanel.SetDock(plus,Dock.Right);
                row.Children.Add(minus);row.Children.Add(plus);row.Children.Add(input);box.Children.Add(row);
            }
        }
        SelectEditor(0);
    }
    void SelectEditor(int id){
        editTab=id;
        var tabs=Ui<UniformGrid>("InputTabs");
        for(int i=0;i<tabs.Children.Count;i++){
            var b=(Button)tabs.Children[i];string color=i==id?"White":Navy;
            b.Background=Ink(i==id?Ocean:"#E5EDF7");
            b.Content=Mark(ReportIcon(new[]{5,1,4,3}[i],color,20),editTitles[i],14,color);
            AutomationProperties.SetItemStatus(b,i==id?"Selected":"");
        }
        int j=0;
        foreach(UIElement group in Ui<UniformGrid>("Fields").Children){
            group.Visibility=(j<3?0:(j-1)/2)==id?Visibility.Visible:Visibility.Collapsed;j++;
        }
        LayoutEditor(Ui<StackPanel>("Page").ActualWidth);
        Txt("InputNote").Visibility=id==0?Visibility.Visible:Visibility.Collapsed;
        Txt("EditTitle").Text=new[]{"Monthly demand","Assembly limits","Machining limits","BOF and references"}[id];
        Txt("EditHelp").Text=new[]{"Edit adjusted units for this month. Growth applies only to projections. Actual months are locked.","2S and 3S are shift limits. Leave an unavailable shift blank.","Enter whole units. Leave an unavailable shift blank.","Leave unknown H2 supply blank. SPD values are excluded from capacity."}[id];
    }
    void LayoutEditor(double width){
        bool split=width>=838;
        var card=Ui<Border>("LiveCard");
        card.Width=split?Math.Max(304,width*.35):Double.NaN;
        card.Margin=split?new Thickness(14,0,0,14):new Thickness(0,0,0,14);
        Grid.SetColumn(card,split?1:0);Grid.SetRow(card,split?0:1);
        Ui<UniformGrid>("Fields").Columns=editTab==0&&width>=960?3:width>=490?2:1;
        Ui<UniformGrid>("InputTabs").Columns=width>=730?4:width>=480?2:1;
        DockPanel.SetDock(Ui<WrapPanel>("MonthDock"),width<580?Dock.Top:Dock.Right);
        Ui<UniformGrid>("TrialMetrics").Columns=width>=800?4:2;
        if(tab==1)DrawTrial();
    }
    static void TrialBar(StackPanel chart,string caption,decimal value,decimal max,string color){
        var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
        var label=Label(caption,13,Muted);label.Width=106;row.Children.Add(label);
        var number=Label(Num(value),13,Navy,true);number.TextAlignment=TextAlignment.Right;number.MinWidth=60;
        DockPanel.SetDock(number,Dock.Right);row.Children.Add(number);
        var track=new Grid{Background=Ink("#E2EBF6"),Height=11,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,5,0)};
        track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength((double)value,GridUnitType.Star)});
        track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength((double)(max-value),GridUnitType.Star)});
        track.Children.Add(new Border{Background=Ink(color),CornerRadius=new CornerRadius(2)});
        row.Children.Add(track);chart.Children.Add(row);
    }
    static ResourceValue TrialValue(MonthPlan p,int[] data,int key){
        decimal sent=p.Support(key);
        return key==14?new ResourceValue{Need=data[5],Cap=Math.Max(0,data[29]),Unknown=data[29]<0}:
            new ResourceValue{Need=p.Lines[key].demand+sent,Cap=p.Lines[key].capacity,Support=sent};
    }
    void DrawTrial(){
        if(source==null||period.SelectedIndex<0)return;
        Btn("ShowTrial").Content="View overview";
        var chart=Ui<StackPanel>("ImpactChart");chart.Children.Clear();
        Ui<Border>("TrialAdvice").Child=null;
        var metrics=Ui<UniformGrid>("TrialMetrics");metrics.Children.Clear();
        int m=period.SelectedIndex,key=Ui<ComboBox>("ImpactLine").SelectedIndex;
        var workingRow=Working(m);
        Txt("TrialNote").Text="Save scenario keeps a separate copy. To update the working plan, review it in Revision History.";
        for(int i=0;i<inputs.Length;i++){
            int prior=workingRow[i],now;
            bool changed=inputs[i].Text!=(prior<0?"":prior.ToString());
            var note=priorValues[i];note.Text="";
            if(changed&&int.TryParse(inputs[i].Text,out now)){
                int diff=now-Math.Max(0,prior);
                note.Foreground=Ink(diff<0?Scarlet:Forest);
                note.Text=(prior>0?(100m*diff/prior).ToString("+0.0;-0.0;0")+"% ":"Was "+(prior<0?"blank":"0")+" ")+diff.ToString("(+#,##0);(-#,##0);(0)");
            }
            inputs[i].BorderBrush=Ink(changed?Ocean:"#C4D4E3");
        }
        Txt("TrialScope").Text="";
        var impact=Txt("Impact");
        if(invalid>=0||key<0){impact.Text=Txt("Notice").Text;impact.Foreground=Ink(Scarlet);return;}
        var raw=ParseRow(edits[m]);var x=Adjusted(raw,m);var orig=Working(m);
        var plans=new[]{new MonthPlan(orig,true,BaseOrders(),baseShifts,m),new MonthPlan(x,true,orders,shifts,m)};
        var data=new[]{orig,x};
        var values=new ResourceValue[2];
        for(int i=0;i<2;i++){
            values[i]=TrialValue(plans[i],data[i],key);
        }
        var a=values[0];var b=values[1];
        RenderInference(Ui<Border>("TrialAdvice"),raw,plans[1],key,a);
        bool small=Ui<StackPanel>("Page").ActualWidth<960;
        var titles=new[]{"All engines",key==5||key==6?"Service Demand · slots":"Service Demand","Active capacity","Net "+(b.Support==0?"balance":"· IUT "+Signed(b.Support))};
        Txt("TrialScope").Text=(string)Ui<ComboBox>("ImpactLine").SelectedItem+"   ·   "+months[m]+(key<14?"   /   "+ShiftLabel(key,m):"");
        var before=new[]{Num(Lcv(orig)+AutoTotal(orig)+Psb(orig)),Num(a.Need),a.Capacity,a.Signed};
        var after=new[]{Num(Lcv(x)+AutoTotal(x)+Psb(x)),Num(b.Need),b.Capacity,b.Signed};
        for(int i=0;i<4;i++){
            bool gap=i==3&&!b.Unknown;
            var tone=gap?Tone(b.Gap,b.Cap):Ocean;
            var figure=Figure(titles[i],after[i],"Plan  "+before[i],gap?tone:Navy,small?19:24);
            metrics.Children.Add(Tile(small?(UIElement)figure:Illustrated(new[]{0,5,3,6}[i],tone,figure),gap?Shade(b.Gap,b.Cap):i==2?"#E1F1FC":"#E3EDFD",10));
        }
        var top=new[]{1m,a.Need,a.Cap,b.Need,b.Cap}.Max();
        for(int j=0;j<2;j++){
            var title=new DockPanel{Margin=new Thickness(0,10,0,4)};
            var badge=Tile(Label(values[j].Ratio+" utilization",12,values[j].Unknown?Muted:Tone(values[j].Gap,values[j].Cap),true),values[j].Unknown?"#EDF1F5":Shade(values[j].Gap,values[j].Cap),4);
            DockPanel.SetDock(badge,Dock.Right);title.Children.Add(badge);
            title.Children.Add(Label(j==0?"Working Plan":"Scenario",15,Navy,true));chart.Children.Add(title);
            var v=values[j];
            TrialBar(chart,"Service Demand",v.Need,top,j==0?"#80A8D3":Ocean);
            if(v.Unknown)chart.Children.Add(Label("Capacity unknown",13,Muted));
            else TrialBar(chart,"Capacity "+(j==1?ShiftLabel(key,m):BaseShiftLabel(key,m)),v.Cap,top,j==0?"#95C9AD":"#359759");
        }
        string units=key==5||key==6?" A6 slots":" engines";
        impact.Foreground=Ink(b.Unknown?Muted:Tone(b.Gap,b.Cap));impact.Background=Ink(b.Unknown?"#EDF1F5":Shade(b.Gap,b.Cap));impact.Padding=new Thickness(10);
        chart.Children.Add(Label("Δ Demand "+Signed(b.Need-a.Need)+(a.Unknown||b.Unknown?"":"    Δ Capacity "+Signed(b.Cap-a.Cap)),13,Navy,true));
        impact.Text=b.Unknown?"H2 supply is unknown.":b.Gap==0?"Demand fully covered":(b.Gap<0?"Shortfall ":"Surplus ")+Num(Math.Abs(b.Gap))+units;
        if(key>=3&&key<=6){
            var pair=new UniformGrid{Columns=2};
            for(int j=0;j<2;j++){
                int other=key<=4?7-key:11-key;
                var peer=TrialValue(plans[j],data[j],other);
                pair.Children.Add(Tile(Label((j==0?"Working Plan IUT":"Scenario IUT")+"\n"+plans[j].Direction(key)+"\n"+(other==3||other==5?"North":"South")+" · "+Balance(peer.Gap)+units,13,Ocean,true),"#E5F0FF",8));
            }
            chart.Children.Add(pair);
            var status=new WrapPanel();
            status.Children.Add(Pill("Before IUT   ",b.Cap-b.Need,b.Cap));
            status.Children.Add(Pill("Net   ",b.Gap,b.Cap));chart.Children.Add(status);
        }
    }
    Popup adjustment;
    Button Step(TextBox box,int delta,int index){
        var b=new Button{Content=delta==1?"+":"−",MinHeight=38,Width=40,FontSize=18,Foreground=Ink(Ocean),Padding=new Thickness(3),Background=Ink("#E5F0FF"),Margin=new Thickness(3,0,3,0)};
        AutomationProperties.SetName(b,(delta==1?"Increase ":"Decrease ")+FieldTitle(index));
        b.Click+=delegate{
            int current;
            if((!int.TryParse(box.Text,out current)&&box.Text!="")||current<0)return;
            var body=new StackPanel{Width=244};
            if(adjustment!=null)adjustment.IsOpen=false;
            var pop=adjustment=new Popup{PlacementTarget=b,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,
                Child=new Border{Background=Ink("White"),CornerRadius=new CornerRadius(10),BorderBrush=Ink("#AFC6DD"),BorderThickness=new Thickness(1),Padding=new Thickness(14),Child=body}};
            body.Children.Add(Label((delta>0?"Increase · ":"Decrease · ")+FieldTitle(index),15,Navy,true));
            var row=new WrapPanel{Margin=new Thickness(0,10,0,0)};body.Children.Add(row);
            var pct=new TextBox{IsEnabled=current>0,Text=current==0?"—":""};var units=new TextBox();
            Field(row,"Percent (%)",pct,110);Field(row,"Units (#)",units,110);
            var preview=Label("Current   "+Num(current),15,Ocean,true);body.Children.Add(preview);
            var buttons=new UniformGrid{Columns=2,Margin=new Thickness(0,10,0,0)};body.Children.Add(buttons);
            var apply=new Button{Content="Apply",IsEnabled=false,Background=Ink(Ocean),Foreground=Ink("White")};
            var cancel=new Button{Content="Cancel"};buttons.Children.Add(apply);buttons.Children.Add(cancel);
            bool busy=false;decimal next=0;
            Action<bool> sync=byPercent=>{
                if(busy)return;busy=true;
                decimal n;bool ok=decimal.TryParse(byPercent?pct.Text:units.Text,NumberStyles.AllowDecimalPoint,CultureInfo.CurrentCulture,out n)&&n>=0&&n<=2000000000&&(byPercent||n==decimal.Truncate(n));
                if(!ok)n=0;
                decimal count=byPercent?decimal.Round(current*n/100,0,MidpointRounding.AwayFromZero):n;
                if(byPercent)units.Text=ok?count.ToString():"";
                else if(current>0)pct.Text=ok?(count*100/current).ToString("0.00"):"";
                next=Math.Max(0,current+delta*count);
                apply.IsEnabled=ok&&next<=9999999;
                preview.Text=apply.IsEnabled?Num(current)+"  →  "+Num(next):"Enter a valid adjustment";
                busy=false;
            };
            pct.TextChanged+=delegate{sync(true);};units.TextChanged+=delegate{sync(false);};
            Action commit=()=>{if(apply.IsEnabled){pop.IsOpen=false;box.Text=next.ToString("0");}};
            apply.Click+=delegate{commit();};cancel.Click+=delegate{pop.IsOpen=false;};
            body.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape){pop.IsOpen=false;e.Handled=true;}
                if(e.Key==Key.Enter){commit();e.Handled=true;}
            };
            pop.Opened+=delegate{(current>0?pct:units).Focus();};pop.IsOpen=true;
        };
        return b;
    }
    void Navigate(int n){
        if(n==5){
            if(tab==5){if(smallWindow)ToggleRail(false);return;}
            CaptureReturn();
        }
        if(source==null&&n<4)n=0;
        if(invalid>=0&&n!=1&&n!=5){Notice("Correct invalid values in What-if Analysis first.");n=1;}
        if(smallWindow)ToggleRail(false);
        if(n!=2&&detail!=null)detail.IsOpen=false;
        if(n==1&&tab!=1&&tab!=5)Ui<ComboBox>("ImpactLine").SelectedIndex=FocusKey;
        tab=n;if(n==5)BuildRules();if(n==2&&source!=null)Calculate();SwitchPage();
        period.IsEnabled=Btn("Sample").IsEnabled=source!=null;
        Viewport.ScrollToTop();
        Draw();
    }
    void Notice(string message){
        var t=Txt("Notice");t.Text=message;t.Visibility=String.IsNullOrEmpty(message)?Visibility.Collapsed:Visibility.Visible;
    }
    const string PlanFilter="Excel or PowerPoint|*.xlsx;*.xls;*.pptx;*.ppt|PowerPoint (*.pptx, *.ppt)|*.pptx;*.ppt|Excel (*.xlsx, *.xls)|*.xlsx;*.xls";
    void Pick(bool capacity=false){
        if(busy)return;
        if(savedCapacity==null)capacity=true;
        string filter=PlanFilter;
        if(savedCapacity!=null)filter+="|Map selected monthly fields (Excel)|*.xlsx";
        if(capacity&&source!=null)filter+="|Full workbook (both inputs)|*.xlsx";
        var dialog=new Microsoft.Win32.OpenFileDialog{Title=capacity?"Import capacity":"Import demand",Filter=filter};
        if(dialog.ShowDialog(this)!=true)return;
        bool full=capacity&&dialog.FilterIndex==5;
        ImportFile(dialog.FileName,capacity&&!full,full,true,dialog.FilterIndex==4);
    }
    void Activate(int[][] demand,string file){
        ClearComparison();activeKind=workingKind;
        overrides=new decimal?[12,fields.Length];baseOverrides=new decimal?[12,fields.Length];legacyShift=0;scenarioEvidence=null;scenarioValues=null;baselineVersion=loadedVersion=RuleVersion;scenarioDemand=scenarioCapacity=null;sample=demand;dirty=false;trialTitle="Working plan";baseline=CopyPlan(sample??source);
        CaptureSettings();SetGrowth(0);baseShifts=Schedule(2);shifts=Schedule(2);baseGrowth=0;
        Ui<CheckBox>("Filter").IsChecked=false;
        for(int m=0;m<12;m++)Reset(m);
        Txt("Source").Text=(sample==null?file:"Demand   "+file+"     /     Capacity   "+Path.GetFileName(book));
        Txt("InputNote").Text=inputNote;
        ShowMonth();Navigate(0);
    }
    string demandName="Startup demand";
    string inputNote="Combined A6, P15 and ZD30 in base fields. Import the PPTX to see source splits and SPD.";
    // FY27 uses a fixed month and field order. Compare every accepted demand value,
    // including SPD, independently of filenames, capacity limits and scenario settings.
    static string DemandKey(int[][] rows,string kind){
        return kind+"|"+String.Join(",",rows.SelectMany(row=>demandFields.Select(i=>row[i])));
    }
    ILookup<string,XElement> SavedDemands(){
        // History is newest first. Keep every revision on disk, show one per set of values.
        var history=HistoryRows();
        var classified=new System.Collections.Generic.HashSet<string>(history.Attributes("classifiedFrom").Select(a=>a.Value));
        return history.Where(x=>(string)x.Attribute("kind")=="Demand import"&&
            !classified.Contains((string)x.Attribute("id"))&&!String.IsNullOrWhiteSpace((string)x.Attribute("demand")))
            .ToLookup(x=>DemandKey(Rows(x),x.Attribute("plan")==null?"Unclassified":SavedKind(x)),StringComparer.Ordinal);
    }
    bool ReopenDuplicate(ILookup<string,XElement> saved,int[][] rows,PlanImport plan){
        if(saved==null)return false;
        var entry=saved[DemandKey(rows,plan.Kind)].FirstOrDefault();
        if(entry==null)return false;
        parsedInputs=parsedDemand=null;
        OpenSavedDemand(entry);
        return true;
    }
    void AcceptImport(int[][] rows,string path,bool capacity,bool full,string note,PlanImport plan){
        string file=Path.GetFileName(path);
        scenarioHistory=false;
        var evidence=ImportEvidence(rows,file,capacity,full);
        if(capacity||full)SaveCapacity(rows,path,evidence);
        else baseEvidence=evidence;
        scenarioEvidence=null;parsedInputs=null;
        if(capacity&&source==null){Notice("");Record("Capacity import",file,false);Navigate(0);Btn("StartDemand").Focus();return;}
        if(savedCapacity==null)throw new InvalidDataException("Import capacity before demand.");
        if(!capacity&&!full)for(int m=0;m<12;m++)foreach(int i in capacityFields)rows[m][i]=savedCapacity[m][i];
        string diff=baseline==null?"Initial demand import":Difference(rows,Schedule(2),0,dispatch);
        if(!capacity){demandName=file;inputNote=note;workingKind=plan.Kind;}
        source=rows;
        Activate(rows,demandName);
        Record(capacity?"Capacity update":"Demand import",file+" · 12 months",true,diff);
    }
    async void ImportFile(string path,bool capacity=false,bool full=false,bool explicitKind=false,bool mapping=false){
        if(busy)return;
        if(new Uri(path).IsUnc){Notice("Choose a file on this computer.");return;}
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(ext!=".xls"&&ext!=".xlsx"&&ext!=".pptx"&&ext!=".ppt"){Notice("Choose PowerPoint or Excel.");return;}
        if(!explicitKind){
            if(savedCapacity==null)capacity=true;
            else{
                var choices=new StackPanel();
                var mode=Choice(choices,"Import as",230,new[]{"Demand plan","Capacity"},0);
                if(!Dialog("Choose input",choices,"Continue",360))return;
                capacity=mode.SelectedIndex==1;
            }
        }
        if(savedCapacity==null&&(!capacity||mapping||full)){Notice("Import capacity first.");return;}
        if((mapping||full)&&ext!=".xlsx"){Notice("Use a .xlsx workbook for field mapping or combined inputs.");return;}
        if(full&&source==null){Notice("Import demand separately using your saved capacity.");return;}
        if((dirty||trialTitle.StartsWith("Scenario")||trialTitle.StartsWith("Saved"))&&MessageBox.Show(this,"Discard the temporary scenario and import into the working plan?","Review import",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        busy=true;root.IsEnabled=false;Notice("Reading "+Path.GetFileName(path)+"…");
        try{
            if(invalid>=0&&!full)throw new InvalidDataException("Correct temporary edits in "+months[invalid]+" first.");
            await Task.Run(()=>ValidatePlanFile(path));
            var plan=capacity?null:SelectPlanType(path);
            if(!capacity&&plan==null){Notice("");return;}
            var current=source==null?savedCapacity:CopyPlan(baseline);
            if(capacity&&!full&&!mapping){
                var draft=await Task.Run(()=>ReadCapacityFile(path));
                if(draft!=null){
                    var dialog=BuildCapacityReview(draft,current==null);
                    dialog.Owner=this;
                    if(dialog.ShowDialog()!=true){Notice("Capacity import cancelled. Working plan unchanged.");return;}
                    ApplyCapacityDraft(draft,current,path);
                    return;
                }
            }
            parsedInputs=parsedDemand=null;importTrace.Clear();mappedImport=mapping;string mappedNote="";int[][] rows;
            if(mapping){
                var sheets=await Task.Run(()=>ReadMappingSheets(path));
                rows=MapFields(sheets,current,capacity,out mappedNote);
                if(rows==null){Notice("Mapping cancelled. Working plan unchanged.");return;}
            }else rows=await Task.Run(()=>{
                if(full)return ReadBookInputs(path,null,importTrace);
                if(capacity){
                    var copy=CopyPlan(current);
                    ReadCapacity(path,copy,importTrace);return copy;
                }
                if(ext==".pptx"||ext==".ppt")return ParsePowerPoint(path,current,importTrace);
                return ParseDemand(path,current,importTrace);
            });
            var saved=capacity||full?null:await Task.Run(()=>SavedDemands());
            if(ReopenDuplicate(saved,rows,plan))return;
            string note=mapping?mappedNote:full?"Legacy workbook. A6, P15 and ZD30 already contain combined volumes. Leave additional source fields at zero.":
                capacity?(current==null?"Capacity only. Import demand next.":"Capacity sheet only. Current demand retained."):
                importTrace.ContainsKey("Summary/GRANDTOTAL")?"All source totals reconciled. PSB P15 and all ZD30 sources route to LCV. PSB A6 routes to Auto.":
                "Monthly input. Omit optional split columns only if their units are included in the combined figures.";
            if(plan!=null)note=plan.Kind+"   /   "+plan.Rule+"\n"+note;
            if(!Review(rows,Path.GetFileName(path),note,mapping?3:full?0:capacity?2:1,plan==null?0:ActualMonths(plan.Kind))){Notice("Import cancelled. Current plan unchanged.");return;}
            // Review edits can turn a new file into a plan already in history.
            if(ReopenDuplicate(saved,rows,plan))return;
            AcceptImport(rows,path,capacity,full,note,plan);
        }catch(Exception e){
            Record("Import failed",Path.GetFileName(path)+" · 0 applied · "+e.Message,false);
            Notice("Import failed. "+e.Message);
            Viewport.ScrollToTop();
        }finally{busy=false;root.IsEnabled=true;}
    }
    static bool Valid(string text){
        int v;return int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out v)&&v<=9999999;
    }
    int invalid=-1;
    void RefreshView(){
        if(source==null)return;
        invalid=-1;
        for(int i=0;i<inputs.Length;i++){
            bool ok=Valid(inputs[i].Text)||(!demandFields.Contains(i)&&String.IsNullOrWhiteSpace(inputs[i].Text));
            inputs[i].Background=Ink(ok?"White":"#FFE3D9");
            inputs[i].ToolTip=ok?null:"Use whole units from 0 to 9,999,999.";
        }
        Notice("");
        for(int m=0;m<12;m++)try{ParseRow(edits[m]);}catch(InvalidDataException ex){
            invalid=m;Notice("Check "+months[m]+" in What-if Analysis. "+ex.Message);break;
        }
        Calculate();
        Btn("Save").IsEnabled=Btn("ShowTrial").IsEnabled=invalid<0;
        Ui<StackPanel>("Summary").Visibility=tab==0&&invalid<0?Visibility.Visible:Visibility.Collapsed;
        SwitchPage();Draw();
    }
}
