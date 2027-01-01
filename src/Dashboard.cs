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
    static readonly string[] editTitles={"Demand","Plant-wise"};
    readonly TextBlock[] sectionTotals=new TextBlock[3];
    readonly TextBlock zdSources=Label("",12,Muted);
    static int EditorUnits(int[] row,int i){return i==17?row[17]+row[26]:row[i];}
    static string EditorName(int i){return fields[i].Replace("PSB ","");}
    void SetLcvZd(int month,int total){
        // Preserve the working mix through repeated edits, including a temporary zero.
        var basis=Working(month);
        int[] weights={basis[17],basis[26]};
        if(weights.Sum()==0)weights[0]=1;
        var parts=Apportion(total,weights);
        SetDemand(month,17,parts[0]);SetDemand(month,26,parts[1]);
        loading=true;
        inputs[26].Text=parts[1].ToString();
        loading=false;
    }
    void BuildInputs(){
        var line=Ui<ComboBox>("ImpactLine");
        line.ItemsSource=resources.Concat(new[]{"H2 BOF"}).ToArray();
        line.SelectedIndex=resourceBox.SelectedIndex;
        line.SelectionChanged+=delegate{if(tab==1)DrawTrial();};
        var tabs=Ui<UniformGrid>("InputTabs");
        for(int n=0;n<editTitles.Length;n++){
            int id=n;
            var button=new Button{Padding=new Thickness(5,3,5,3),Margin=new Thickness(2,2,2,2)};
            AutomationProperties.SetName(button,editTitles[n]);
            button.Click+=delegate{SelectEditor(id);if(id!=0&&invalid<0)line.SelectedIndex=ImpactKey();};
            tabs.Children.Add(button);
        }
        var panel=Ui<UniformGrid>("Fields");
        string[] sections={"Auto","LCV","PSB","Auto and PSB Assembly","A Engine and LCV Assembly","3 shifts","2 shifts","BOF","SPD · reference only"};
        int[][] groups={new[]{0,1,2,3,4},new[]{16,17},new[]{5,6,7,24,25,44},new[]{8,32,9,33,10,34,30,31},new[]{11,35,12,36,19,37,21,38},
            new[]{13,14,15,18,20},new[]{39,40,41,42,43},new[]{22,23,29},new[]{26,27,28}};
        for(int k=0;k<groups.Length;k++){
            var box=new StackPanel();
            if(k<3)panel.Children.Add(new Border{Child=box,Margin=new Thickness(5,0,5,8),VerticalAlignment=VerticalAlignment.Top});
            if(k<3){
                var heading=new DockPanel();
                var amount=sectionTotals[k]=Label("",14,Ocean,true);
                DockPanel.SetDock(amount,Dock.Right);heading.Children.Add(amount);
                heading.Children.Add(Label(sections[k],15,Ocean,true));
                box.Children.Add(new Border{Child=heading,Background=Ink("#E8F2FF"),Padding=new Thickness(10,6,10,6),CornerRadius=new CornerRadius(6)});
            }
            foreach(int index in groups[k]){
                int i=index;
                var label=new DockPanel{Margin=new Thickness(3,7,3,3)};
                var prior=priorValues[i]=Label("",12,Muted);
                DockPanel.SetDock(prior,Dock.Right);label.Children.Add(prior);
                label.Children.Add(Label(EditorName(i),14,Navy,true));box.Children.Add(label);
                var row=new DockPanel();
                var input=inputs[i]=new TextBox{IsReadOnly=k>=3,MinHeight=38,Padding=new Thickness(8,0,8,0),VerticalContentAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Right};
                AutomationProperties.SetName(input,sections[k]+" "+EditorName(i));
                input.TextChanged+=delegate{
                    if(loading||IsActual(period.SelectedIndex))return;
                    dirty=true;
                    int month=period.SelectedIndex;
                    if(i==17&&Valid(input.Text))SetLcvZd(month,int.Parse(input.Text));
                    else{
                        edits[month][i]=input.Text;
                        if(demandFields.Contains(i)&&i!=27&&i!=28){
                            overrides[month,i]=null;
                            if(Valid(input.Text)&&growth!=0)SetDemand(month,i,int.Parse(input.Text));
                        }
                    }
                    RefreshView();
                    if(tab==1&&inputLines[i]>=0)line.SelectedIndex=inputLines[i];
                };
                if(input.IsReadOnly)continue;
                var minus=Step(input,-1,i);var plus=Step(input,1,i);
                DockPanel.SetDock(plus,Dock.Right);
                row.Children.Add(minus);row.Children.Add(plus);row.Children.Add(input);box.Children.Add(row);
                if(i==17){zdSources.Margin=new Thickness(3,5,0,0);box.Children.Add(zdSources);}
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
            b.Content=Mark(ReportIcon(new[]{5,3}[i],color,20),editTitles[i],14,color);
            AutomationProperties.SetItemStatus(b,i==id?"Selected":"");
        }
        Ui<UniformGrid>("Fields").Visibility=id==0?Visibility.Visible:Visibility.Collapsed;
        LayoutEditor(Ui<StackPanel>("Page").ActualWidth);
        BuildDemandTools();
        Ui<UniformGrid>("Fields").ToolTip=Txt("InputNote").Text;
        Txt("EditHelp").Visibility=id==0?Visibility.Collapsed:Visibility.Visible;
        Txt("EditHelp").Text="Select a cell or a plant total. Changes use the original working plan each time.";
    }
    void LayoutEditor(double width){
        bool split=width>=838;
        var card=Ui<Border>("LiveCard");
        card.Width=split?Math.Max(304,width*.35):Double.NaN;
        card.Margin=split?new Thickness(14,0,0,14):new Thickness(0,0,0,14);
        Grid.SetColumn(card,split?1:0);Grid.SetRow(card,split?0:1);
        Ui<UniformGrid>("Fields").Columns=(split?width-card.Width-14:width)>=575?3:width>=490?2:1;
        Ui<UniformGrid>("InputTabs").Columns=width>=300?2:1;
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
        return key==14?new ResourceValue{Need=data[5],Cap=data[29]<0?data[5]:data[29]}:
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
        Txt("TrialNote").Text=IsActual(m)?"Actual month · Demand is locked. Growth applies to projections only.":"Save scenario keeps a separate copy in Revision History.";
        for(int i=0;i<inputs.Length;i++){
            int prior=EditorUnits(workingRow,i),now;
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
        foreach(var total in sectionTotals)total.Text="";
        zdSources.Text="";
        EnsureDemandTools();
        if(invalid>=0||key<0){impact.Text=Txt("Notice").Text;impact.Foreground=Ink(Scarlet);return;}
        var raw=ParseRow(edits[m]);var x=Adjusted(raw,m);var orig=Working(m);
        sectionTotals[0].Text=Num(x.Take(5).Sum());
        sectionTotals[1].Text=Num(x[16]+EditorUnits(x,17));
        sectionTotals[2].Text=Num(Psb(x)+x[24]+x[25]+x[44]);
        zdSources.Text=Num(x[17])+" base + "+Num(x[26])+" MHCV";
        var plans=new[]{new MonthPlan(orig,true,BaseOrders(),baseShifts,m,baseSites[m]),new MonthPlan(x,true,orders,shifts,m,siteWeights[m])};
        var data=new[]{orig,x};
        var values=new ResourceValue[2];
        for(int i=0;i<2;i++){
            values[i]=TrialValue(plans[i],data[i],key);
        }
        var a=values[0];var b=values[1];
        RenderInference(Ui<Border>("TrialAdvice"),raw,plans[1],key,a);
        bool small=Ui<StackPanel>("Page").ActualWidth<960;
        var titles=new[]{"All engines",key==5||key==6?"Demand · A6 slots":"Line demand","Active capacity","Net "+(b.Support==0?"balance":"· IUT "+Signed(b.Support))};
        string shift=ShiftLabel(key,m);
        Txt("TrialScope").Text=months[m]+(shift==""?"":"   ·   "+shift);
        var before=new[]{Num(Lcv(orig)+AutoTotal(orig)+Psb(orig)),Num(a.Need),a.Capacity,Signed(a.Gap)};
        var after=new[]{Num(Lcv(x)+AutoTotal(x)+Psb(x)),Num(b.Need),b.Capacity,Signed(b.Gap)};
        for(int i=0;i<4;i++){
            bool gap=i==3&&!b.Unknown;
            var tone=gap?(b.Gap<0?Scarlet:Forest):Ocean;
            var figure=Figure(titles[i],after[i],"Plan  "+before[i],gap?tone:Navy,small?19:24);
            metrics.Children.Add(Tile(small?(UIElement)figure:Illustrated(new[]{0,5,3,6}[i],tone,figure),gap?(b.Gap<0?"#FFE1E1":"#DAF5E8"):i==2?"#E1F1FC":"#E3EDFD",10));
        }
        var top=new[]{1m,a.Need,a.Cap,b.Need,b.Cap}.Max();
        for(int j=0;j<2;j++){
            var title=new DockPanel{Margin=new Thickness(0,10,0,4)};
            var badge=Tile(Label(values[j].Ratio+" utilization",12,values[j].Unknown?Muted:(values[j].Gap<0?Scarlet:Forest),true),values[j].Unknown?"#EDF1F5":(values[j].Gap<0?"#FFE1E1":"#DAF5E8"),4);
            DockPanel.SetDock(badge,Dock.Right);title.Children.Add(badge);
            title.Children.Add(Label(j==0?"Working Plan":"Scenario",15,Navy,true));chart.Children.Add(title);
            var v=values[j];
            TrialBar(chart,"Demand",v.Need,top,j==0?"#80A8D3":Ocean);
            if(v.Unknown)chart.Children.Add(Label("Capacity unknown",13,Muted));
            else TrialBar(chart,"Capacity",v.Cap,top,j==0?"#95C9AD":"#359759");
        }
        string units=key==5||key==6?" A6 slots":" engines";
        impact.Foreground=Ink(b.Unknown?Muted:(b.Gap<0?Scarlet:Forest));impact.Background=Ink(b.Unknown?"#EDF1F5":(b.Gap<0?"#FFE1E1":"#DAF5E8"));impact.Padding=new Thickness(10);
        chart.Children.Add(Label("Demand change   "+ChangeLabel(a.Need,b.Need),14,Navy,true));
        if(!a.Unknown&&!b.Unknown&&a.Cap!=b.Cap)chart.Children.Add(Label("Capacity change   "+ChangeLabel(a.Cap,b.Cap),14,Navy,true));
        impact.Text=b.Unknown?"H2 supply is unknown.":b.Gap==0?"Demand fully covered":(b.Gap<0?"Shortfall ":"Surplus ")+Num(Math.Abs(b.Gap))+units;
        if(key>=3&&key<=6){
            var route=new StackPanel();
            route.Children.Add(Label("Inter-unit transfers (IUT)",14,Navy,true));
            route.Children.Add(Label("Plan   "+plans[0].Direction(key).Replace("IUT · ",""),13,Muted));
            route.Children.Add(Label("Scenario   "+plans[1].Direction(key).Replace("IUT · ",""),14,Ocean,true));
            chart.Children.Add(Tile(route,"#E5F0FF",9));
            impact.Text+=" after IUT";
        }
    }
    Popup adjustment;
    Button Step(TextBox box,int delta,int index){
        var b=new Button{Content=delta==1?"+":"−",MinHeight=38,Width=34,FontSize=18,Foreground=Ink(Ocean),Padding=new Thickness(3),Background=Ink("#E5F0FF"),Margin=new Thickness(3,0,3,0)};
        AutomationProperties.SetName(b,(delta==1?"Increase ":"Decrease ")+FieldTitle(index));
        b.Click+=delegate{
            int current;
            if((!int.TryParse(box.Text,out current)&&box.Text!="")||current<0)return;
            current=EditorUnits(Working(period.SelectedIndex),index);
            var body=new StackPanel{Width=244};
            if(adjustment!=null)adjustment.IsOpen=false;
            var pop=adjustment=new Popup{PlacementTarget=b,Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,
                Child=new Border{Background=Ink("White"),CornerRadius=new CornerRadius(10),BorderBrush=Ink("#AFC6DD"),BorderThickness=new Thickness(1),Padding=new Thickness(14),Child=body}};
            body.Children.Add(Label((delta>0?"Increase · ":"Decrease · ")+AutomationProperties.GetName(box),15,Navy,true));
            var row=new WrapPanel{Margin=new Thickness(0,10,0,0)};body.Children.Add(row);
            var pct=new TextBox{IsEnabled=current>0,Text=current==0?"—":""};var units=new TextBox();
            Field(row,"Percent (%)",pct,110);Field(row,"Units (#)",units,110);
            var preview=Label("Working plan   "+Num(current),15,Ocean,true);body.Children.Add(preview);
            var buttons=new UniformGrid{Columns=2,Margin=new Thickness(0,10,0,0)};body.Children.Add(buttons);
            var apply=new Button{Content="Apply",IsEnabled=false,Background=Ink(Ocean),Foreground=Ink("White")};
            var cancel=new Button{Content="Cancel"};buttons.Children.Add(apply);buttons.Children.Add(cancel);
            bool busy=false;decimal next=0;
            Action<bool> sync=byPercent=>{
                if(busy)return;busy=true;
                decimal n;bool ok=decimal.TryParse(byPercent?pct.Text:units.Text,NumberStyles.AllowDecimalPoint,CultureInfo.CurrentCulture,out n)&&n>=0&&n<=2000000000&&(byPercent||n==decimal.Truncate(n));
                if(!ok)n=0;
                if(byPercent&&delta<0&&n>100)ok=false;
                decimal count=byPercent?Math.Abs(decimal.Round(current*(1+delta*n/100),0,MidpointRounding.AwayFromZero)-current):n;
                if(byPercent)units.Text=ok?count.ToString():"";
                else if(current>0)pct.Text=ok?(count*100/current).ToString("0.00"):"";
                next=current+delta*count;
                apply.IsEnabled=ok&&next>=0&&next<=9999999;
                preview.Text=apply.IsEnabled?"Plan "+Num(current)+"  →  "+Num(next)+"\n"+ChangeLabel(current,next):"Enter a valid adjustment";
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
        if(savedCapacity!=null)filter+="|Map monthly fields (Excel or PowerPoint)|*.xlsx;*.pptx;*.ppt";
        if(capacity&&source!=null)filter+="|Full workbook (both inputs)|*.xlsx";
        var dialog=new Microsoft.Win32.OpenFileDialog{Title=capacity?"Import capacity":"Import demand",Filter=filter};
        if(dialog.ShowDialog(this)!=true)return;
        bool full=capacity&&dialog.FilterIndex==5;
        ImportFile(dialog.FileName,capacity&&!full,full,true,dialog.FilterIndex==4);
    }
    void Activate(int[][] demand,string file){
        activeKind=workingKind;ClearComparison();
        siteWeights=new int[12][];baseSites=new int[12][];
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
    void AcceptImport(int[][] rows,string path,bool capacity,bool full,string note){
        string file=Path.GetFileName(path);
        scenarioHistory=false;
        var evidence=ImportEvidence(rows,file,capacity,full);
        if(capacity||full)SaveCapacity(rows,path,evidence);
        else baseEvidence=evidence;
        scenarioEvidence=null;parsedInputs=null;
        if(capacity&&source==null){Notice("");Record("Capacity import",file,false);Navigate(0);Btn("StartDemand").Focus();return;}
        if(savedCapacity==null)throw new InvalidDataException("Import capacity before demand.");
        if(!capacity&&!full)for(int m=0;m<12;m++)foreach(int i in capacityFields)rows[m][i]=savedCapacity[m][i];
        string diff=baseline==null?"Initial demand import":Difference(rows,Schedule(2),0,dispatch,capacity?baseSites:new int[12][],new decimal?[12,fields.Length]);
        if(!capacity){demandName=file;inputNote=note;workingKind=pendingKind;}
        var retainedSites=baseSites;
        source=rows;
        Activate(rows,demandName);
        if(capacity){baseSites=retainedSites;siteWeights=(int[][])baseSites.Clone();ShowMonth();}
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
                if(!Dialog("Choose input",choices,"Continue"))return;
                capacity=mode.SelectedIndex==1;
            }
        }
        if(savedCapacity==null&&(!capacity||mapping||full)){Notice("Import capacity first.");return;}
        if((mapping&&ext==".xls")||full&&ext!=".xlsx"){Notice("Use .xlsx for combined inputs or .xlsx / .pptx for mapping.");return;}
        if(full&&source==null){Notice("Import demand separately using your saved capacity.");return;}
        if((dirty||trialTitle.StartsWith("Scenario")||trialTitle.StartsWith("Saved"))&&MessageBox.Show(this,"Discard the temporary scenario and import into the working plan?","Review import",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        busy=true;root.IsEnabled=false;Notice("Reading "+Path.GetFileName(path)+"…");
        try{
            if(invalid>=0&&!full)throw new InvalidDataException("Correct temporary edits in "+months[invalid]+" first.");
            await Task.Run(()=>ValidatePlanFile(path));
            pendingKind=capacity?workingKind:SelectPlanType(path);
            if(pendingKind==null){Notice("");return;}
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
                var sheets=await Task.Run(()=>ext==".xlsx"?ReadMappingSheets(path):SlideSheets(path));
                rows=MapFields(sheets,!capacity&&ActualMonths(pendingKind)>0?CopyPlan(current,true):current,capacity,out mappedNote);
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
            string note=mapping?mappedNote:full?"Legacy workbook. A6, P15 and ZD30 already contain combined volumes. Leave additional source fields at zero.":
                capacity?(current==null?"Capacity only. Import demand next.":"Capacity sheet only. Current demand retained."):
                importTrace.ContainsKey("Summary/GRANDTOTAL")?"All source totals reconciled. PSB P15 and all ZD30 sources route to LCV. PSB A6 routes to Auto.":
                "Demand sheet. Missing optional source columns start at zero. Check combined quantities before applying.";
            if(!capacity){
                if(mapping&&ActualMonths(pendingKind)>0&&demandFields.Take(10).Any(i=>!importTrace.ContainsKey(i+"@0")))
                    throw new InvalidDataException("MPB requires all ten core demand fields. Map every field before locking actuals.");
                if(mapping&&ActualMonths(pendingKind)>0)
                    foreach(int i in demandFields.Where(i=>!importTrace.ContainsKey(i+"@0")))importTrace[i.ToString()]="Optional split absent · zero";
                if(importTrace.ContainsKey("section"))note=importTrace["section"];
                note=PlanTitle(pendingKind)+"   ·   "+PeriodRule(pendingKind)+"\n"+note;
            }
            if(!Review(rows,Path.GetFileName(path),note,mapping?3:full?0:capacity?2:1)){Notice("Import cancelled. Current plan unchanged.");return;}
            if(!capacity&&!full){
                var duplicate=HistoryRows().FirstOrDefault(e=>{
                    if((string)e.Attribute("kind")!="Demand import"||SavedKind(e)!=pendingKind)return false;
                    var saved=Rows(e);
                    return Enumerable.Range(0,12).All(m=>demandFields.All(i=>rows[m][i]==saved[m][i]));
                });
                if(duplicate!=null){
                    var text="Same demand as "+(string)duplicate.Attribute("demand")+" ("+(string)duplicate.Attribute("when")+"). Save a new revision with this file’s source evidence?";
                    if(MessageBox.Show(this,text,"Matching plan",MessageBoxButton.OKCancel)!=MessageBoxResult.OK){Notice("Import cancelled.");return;}
                }
            }
            AcceptImport(rows,path,capacity,full,note);
        }catch(Exception e){
            Record("Import failed",Path.GetFileName(path)+" · 0 applied · "+e.Message,false);
            Notice("Import failed. "+e.Message+(!capacity&&!mapping?" For different labels or layouts, choose Map monthly fields in the file type list.":""));
            Viewport.ScrollToTop();
        }finally{pendingKind=GenericPlan;busy=false;root.IsEnabled=true;}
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
