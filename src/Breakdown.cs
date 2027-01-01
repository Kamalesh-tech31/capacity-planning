using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

public partial class Planner {
    const string Ocean="#054D95",Navy="#092848",Forest="#126636",Scarlet="#AC2529",Divider="#DAE5F0";
    static readonly string[] categoryNames={"Auto Engines","H Engines","PSB","BOF","Machining"};
    static readonly string[] reportTitles={"Auto Engines · Internal machining","H Engines · Assembly & test","PSB · H1 assembly","BOF · External machining","Machining · All internal lines","Auto Engines · A assembly","LCV · H1 assembly"};
    static readonly int[][] groupKeys={new[]{0,1,2},new[]{3,4},new[]{13},new[]{14,11,12},new[]{0,1,2,7,9},new[]{5,6},new[]{8,10}};
    static readonly string[] lineNames={"A6 / SPU","H6 2V / Pooled","H6 4V / Pooled","H / PNR","H / H1 + Ennore","A / PNR","A / Ennore","P15 / H1","P15 / H1","ZD30 / H1","ZD30 / H1","H4 / BOF","A4 / BOF","PSB / H1","H2 / BOF"};
    static readonly string[] plants={"SPU","Pooled","Pooled","PNR","H1 + Ennore","PNR","Ennore","H1","H1","H1","H1","External","External","H1","External"};
    static readonly string[] reportIcons={
        "M1,8 H5 L8,4 H16 L19,8 H23 V18 H18 L15,21 H7 L4,17 H1 Z M8,1 H16 M12,1 V4 M1,12 H-2 M-2,9 V16",
        "M12,2 A10,10 0 1 1 11.99,2 M12,7 A5,5 0 1 1 11.99,7 M12,0 V4 M12,20 V24 M0,12 H4 M20,12 H24",
        "M1,7 L12,1 23,7 12,13 Z M1,12 L12,18 23,12 M1,17 L12,23 23,17",
        "M1,21 V5 H5 L7,13 14,8 V13 L22,8 V21 Z M6,17 H8 M12,17 H14 M18,17 H20",
        "M16,1 A7,7 0 0 0 10,10 L1,19 5,23 14,14 A7,7 0 0 0 23,7 L19,11 13,5 Z",
        "M12,2 A10,10 0 1 0 22,12 M12,7 A5,5 0 1 0 17,12 M12,12 L23,1 M18,6 V1 M18,6 H23",
        "M2,19 L9,12 13,16 22,5 M14,5 H22 V13",
        "M12,2 L23,22 H1 Z M12,9 V14 M12,18 V18.5",
        "M12,2 A10,10 0 1 0 12.01,2 M7,12 L11,16 17,9"
    };
    static UIElement ReportIcon(int id,string color,int size=24){
        return new Viewbox{Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center,
            Child=new Path{Stroke=Ink(color),Data=Geometry.Parse(reportIcons[id]),StrokeThickness=2,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round}};
    }
    static StackPanel Mark(UIElement icon,string label,int size,string color){
        var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        row.Children.Add(icon);var t=Label(label,size,color,true);t.Margin=new Thickness(10,0,0,0);row.Children.Add(t);return row;
    }
    int breakTab,focusKey=-1;
    bool reporting,changingReport;
    ComboBox breakPlant,breakMonth;
    readonly StackPanel breakHeader=new StackPanel{Margin=new Thickness(0,0,14,8),VerticalAlignment=VerticalAlignment.Center};
    readonly WrapPanel breakFilters=new WrapPanel();
    void BuildBreakdown(){
        breakHeader.Children.Add(Mark(ReportIcon(2,Ocean,33),"Breakdown",27,Navy));
        var sub=Label("Capacity vs demand analysis",14,Muted);sub.Margin=new Thickness(0,4,0,0);breakHeader.Children.Add(sub);
        breakMonth=Choice(breakFilters,"Month",126,months,11);
        breakPlant=Choice(breakFilters,"Plant",134,new[]{"All plants"},0);
        breakMonth.SelectionChanged+=delegate{if(!changingReport)period.SelectedIndex=breakMonth.SelectedIndex;};
        breakPlant.SelectionChanged+=delegate{if(!changingReport){focusKey=-1;DrawBreakdown();}};
        ChooseGroup(0);
    }
    void ChooseGroup(int group){
        focusKey=-1;breakTab=group;changingReport=true;
        UpdatePlants();
        if(tab==2){Calculate();DrawBreakdown();}
    }
    IEnumerable<int> EngineKeys(){
        return groupKeys[breakTab];
    }
    void UpdatePlants(){
        changingReport=true;
        string last=(string)breakPlant.SelectedItem;
        var choices=new[]{"All plants"}.Concat(EngineKeys().Select(k=>plants[k]).Distinct()).ToArray();
        breakPlant.ItemsSource=choices;breakPlant.SelectedIndex=Math.Max(0,Array.IndexOf(choices,last));
        changingReport=false;
    }
    void BreakdownMode(bool on){
        if(reporting!=on){
            reporting=on;
            var dock=Ui<WrapPanel>("TuningDock");
            if(on){dock.Children.Insert(0,breakHeader);dock.Children.Insert(1,breakFilters);}
            else{dock.Children.Remove(breakHeader);dock.Children.Remove(breakFilters);}
        }
        if(!on)return;
        changingReport=true;
        breakMonth.SelectedIndex=period.SelectedIndex;
        changingReport=false;
    }
    class ResourceValue{
        public int Key;
        public string Name;
        public decimal Need,Cap,Short,Surplus,Support;
        public bool Unknown;
        public decimal Gap{get{return Cap+Support-Need;}}
        public string Ratio{get{return Unknown||Cap==0?"—":(Need/Cap).ToString("0%");}}
        public string Signed{get{return Unknown?"—":Gap.ToString("#,##0;(#,##0);0");}}
        public string Capacity{get{return Unknown?"Unknown":Num(Cap);}}
        public static ResourceValue Sum(IEnumerable<ResourceValue> set,string title,int key=-1){
            var values=set.ToArray();
            return new ResourceValue{Key=key,Name=title,Need=values.Sum(v=>v.Need),Cap=values.Sum(v=>v.Cap),
                Support=values.Sum(v=>v.Support),Short=values.Sum(v=>v.Short),Surplus=values.Sum(v=>v.Surplus),Unknown=values.Any(v=>v.Unknown)};
        }
    }
    ResourceValue ResourceAt(int key,int[] raw,MonthPlan plan){
        if(key==14&&raw[29]<0)return new ResourceValue{Key=key,Name=lineNames[key],Need=Adjusted(raw,plan.Month)[5],Unknown=true};
        var point=At(raw,plan,key);
        decimal support=point.Support;
        return new ResourceValue{Key=key,Name=lineNames[key],Need=point.Need,Cap=point.Cap,Support=support,Short=point.Short,Surplus=point.Surplus};
    }
    void DrawBreakdown(){
        if(tab!=2||source==null||invalid>=0||changingReport||edits[11]==null)return;
        var w=Ui<StackPanel>("Page").ActualWidth;
        if(w<=0)return;
        bool wide=w>=1000,medium=w>=700;
        var keys=EngineKeys().Where(k=>breakPlant.SelectedIndex==0||plants[k]==(string)breakPlant.SelectedItem).ToArray();
        int month=period.SelectedIndex;
        var rows=edits.Select(ParseRow).ToArray();
        var plans=rows.Select(Plan).ToArray();
        var yearly=plans.Select((p,i)=>keys.Select(k=>ResourceAt(k,rows[i],p)).ToArray()).ToArray();
        var displayed=yearly[month].OrderByDescending(v=>v.Short).ThenByDescending(v=>v.Unknown).ThenByDescending(v=>v.Need).ToArray();
        var total=ResourceValue.Sum(displayed,"Total");
        var chosen=displayed.FirstOrDefault(x=>x.Key==focusKey)??total;
        string units=breakTab==5?"A6 slots":"Engines";
        ReportLayout(w,wide,medium);
        ReportCards(total,chosen,units,w);
        ReportNavigation(w);
        DrawResources(displayed,total,w);
        DrawBars(displayed,w);
        var monthRisk=yearly.Select(a=>a.Where(v=>focusKey<0||v.Key==focusKey).Sum(v=>v.Short)).ToArray();
        DrawInsights(monthRisk,plans,chosen,units,yearly);
        var focus=Ui<UniformGrid>("ReportFocus");focus.Children.Clear();
        var lead=focusKey<0?displayed[0]:chosen;
        var peak=Array.IndexOf(monthRisk,monthRisk.Max());
        focus.Children.Add(Tile(Figure(focusKey>=0?"Selected line":lead.Short>0?"Largest shortfall":lead.Unknown?"Missing limit":"Highest demand",lead.Name,lead.Unknown?"Check supplier":lead.Short>0?"Shortfall "+Num(lead.Short):Num(lead.Need)+" required",Navy,17),"#E6EFFF"));
        focus.Children.Add(Tile(Figure("Serviced demand",chosen.Unknown?"—":Num(chosen.Need-chosen.Short),units,Ocean,20),"#ECF3FA"));
        focus.Children.Add(Tile(Figure("Peak shortfall",monthRisk.Max()>0?months[peak]:"None known",Num(monthRisk.Max())+" "+units.ToLowerInvariant(),monthRisk.Max()>0?Scarlet:Forest,18),monthRisk.Max()>0?"#FFF0F2":"#E4F5EB"));
        Txt("ReportNotes").Text=months[month]+"   /   "+ScenarioTitle+"   ·   Utilization = demand ÷ installed capacity. "+
            (total.Unknown?"Unknown limits are excluded from shortfalls.":breakTab==1||breakTab==5?"Balances include IUT after local demand.":"Select a line to inspect its year and calculation.");
        var advice=Ui<Border>("ReportAdvice");
        if(focusKey>=0||displayed.Length==1)RenderInference(advice,rows[month],plans[month],focusKey>=0?focusKey:displayed[0].Key);
        else RenderGroupInference(advice,rows[month],plans[month],displayed);
        CalculationDetails(displayed,Adjusted(rows[month],month),plans[month],month);
    }
    void ReportLayout(double w,bool wide,bool medium){
        var tune=Ui<WrapPanel>("Tuning");
        double side=w>=840?Math.Max(220,w-620):w;
        breakHeader.Width=side;
        breakFilters.MaxWidth=Math.Min(560,w);
        for(int j=0;j<2;j++)((FrameworkElement)breakFilters.Children[j]).Width=w<330?Math.Floor(w/2)-11:148;
        tune.MaxWidth=Math.Min(286,w);
        var grid=Ui<Grid>("ReportGrid");
        grid.ColumnDefinitions[0].Width=new GridLength(1.10,GridUnitType.Star);
        grid.ColumnDefinitions[1].Width=new GridLength(medium?1:0,GridUnitType.Star);
        grid.ColumnDefinitions[2].Width=new GridLength(wide?.66:0,GridUnitType.Star);
        var chart=Ui<Border>("GraphBox");var table=Ui<Border>("TableBox");var notes=Ui<Border>("InsightBox");
        var focus=Ui<UniformGrid>("ReportFocus");
        Grid.SetColumnSpan(focus,medium?2:1);focus.Columns=w>=505?3:1;
        Grid.SetColumn(table,medium?1:0);Grid.SetRow(table,medium?1:2);
        Grid.SetRow(notes,wide?0:3);Grid.SetRowSpan(notes,wide?2:1);
        Grid.SetColumn(notes,wide?2:0);Grid.SetColumnSpan(notes,!wide&&medium?2:1);
        focus.Margin=new Thickness(0,0,wide?10:0,10);
        chart.Margin=new Thickness(0,0,medium?10:0,medium?0:10);
        table.Margin=new Thickness(0,0,wide?10:0,0);
        notes.Margin=new Thickness(0,wide?0:10,0,0);
        Ui<UniformGrid>("ReportMetrics").Columns=w>=980?4:w>=530?2:1;
        Ui<UniformGrid>("ReportTabs").Columns=w>=800?5:w>=510?3:w>=320?2:1;
    }
    static StackPanel Figure(string title,string number,string units,string color,int size){
        var p=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        p.Children.Add(Label(title,14,Navy,true));
        var t=Label(number,size,color,true);t.Margin=new Thickness(0,2,0,1);p.Children.Add(t);
        if(units!="")p.Children.Add(Label(units,13,Muted));
        return p;
    }
    static Border Tile(UIElement child,string fill,int padding=12){
        return new Border{Child=child,CornerRadius=new CornerRadius(10),Padding=new Thickness(padding,11,padding,11),
            Background=Ink(fill),BorderThickness=new Thickness(1),BorderBrush=Ink(Divider),Margin=new Thickness(4,3,4,3)};
    }
    static DockPanel Illustrated(int icon,string color,UIElement child){
        var dock=new DockPanel();var mark=(FrameworkElement)ReportIcon(icon,color,28);
        mark.Margin=new Thickness(3,0,14,0);dock.Children.Add(mark);dock.Children.Add(child);return dock;
    }
    void ReportCards(ResourceValue total,ResourceValue chosen,string units,double w){
        var panel=Ui<UniformGrid>("ReportMetrics");panel.Children.Clear();
        int size=w>=1090?26:22;
        panel.Children.Add(Tile(Illustrated(5,Ocean,Figure("Total demand",Num(total.Need),units,Navy,size)),"#E3EDFD"));
        panel.Children.Add(Tile(Illustrated(3,Ocean,Figure("Total capacity",total.Capacity,units,Navy,size)),"#E1F1FC"));
        bool loss=total.Gap<0&&!total.Unknown;
        panel.Children.Add(Tile(Illustrated(6,loss?Scarlet:Forest,Figure("Net gap",total.Signed,units,loss?Scarlet:Forest,size)),loss?"#FFF0F0":"#E3F4EC"));
        var split=new UniformGrid{Columns=2};
        var left=Figure("Shortfall",total.Unknown&&total.Cap==0?"—":Num(total.Short),"",Scarlet,size-3);
        var right=Figure("Surplus",total.Unknown&&total.Cap==0?"—":Num(total.Surplus),"",Forest,size-3);
        split.Children.Add(new Border{Child=left,Padding=new Thickness(10,0,2,0),Background=Ink("#FFF0F2"),CornerRadius=new CornerRadius(10,0,0,10)});
        split.Children.Add(new Border{Child=right,Padding=new Thickness(10,0,2,0),Background=Ink("#ECF7F2"),CornerRadius=new CornerRadius(0,10,10,0)});
        var pair=Tile(split,"White");pair.Padding=new Thickness(0);panel.Children.Add(pair);
    }
    void ReportNavigation(double w){
        var bar=Ui<UniformGrid>("ReportTabs");
        int active=breakTab>=5?0:breakTab;
        if(bar.Children.Count==0){
            for(int i=0;i<5;i++){
                int key=i;
                var b=new Button{MinHeight=52,Margin=new Thickness(2),Padding=new Thickness(5,6,5,6)};
                b.Click+=delegate{ChooseGroup(key);};bar.Children.Add(b);
            }
        }
        for(int i=0;i<5;i++){
            var b=(Button)bar.Children[i];string color=i==active?"White":Navy;
            b.Background=Ink(i==active?Ocean:"#E9EFF6");
            string text=w>=1150&&i==1?"H Engines · Assembly":w>=1150&&i==3?"BOF · External":categoryNames[i];
            b.Content=Mark(ReportIcon(i,color,21),text,w>=1000?16:14,color);
            AutomationProperties.SetName(b,categoryNames[i]);AutomationProperties.SetItemStatus(b,i==active?"Selected":"");
        }
        var heading=Ui<WrapPanel>("ReportCaption");heading.Children.Clear();
        var title=Mark(ReportIcon(active,Ocean,26),reportTitles[breakTab],w<700?17:21,Navy);
        ((TextBlock)title.Children[1]).MaxWidth=Math.Max(136,w-86);
        title.Margin=new Thickness(2,0,20,0);heading.Children.Add(title);
        if(active==0){
            var options=new[]{"Machining","A assembly","LCV assembly"};
            for(int j=0;j<3;j++){
                int key=j==0?0:j+4;
                var b=new Button{Content=options[j],FontSize=13,Padding=new Thickness(9,4,9,4),
                    Foreground=Ink(Ocean),Background=Ink(key==breakTab?"#DEEBFC":"White")};
                b.Click+=delegate{ChooseGroup(key);};heading.Children.Add(b);
            }
        }
        if(focusKey>=0){
            var clear=new Button{Content=lineNames[focusKey]+"  ×",FontSize=14,Foreground=Ink(Ocean),Background=Ink("#E4EEFA")};
            clear.Click+=delegate{FocusReport(-1);};heading.Children.Add(clear);
        }
    }
    void FocusReport(int key){
        focusKey=focusKey==key?-1:key;DrawBreakdown();
    }
    static string Readout(ResourceValue value){
        return value.Name+"\nDemand   "+Num(value.Need)+"\nCapacity   "+value.Capacity+"\nGap   "+value.Signed+"\nUtilization   "+value.Ratio;
    }
    Button LineAction(ResourceValue item,FrameworkElement content,string fill){
        var button=new Button{Background=Ink(fill),Tag=item.Key,Content=content,HorizontalContentAlignment=HorizontalAlignment.Stretch,
            Padding=new Thickness(0),ToolTip=Readout(item),MinHeight=46};
        AutomationProperties.SetName(button,Readout(item));
        button.Click+=delegate{
            bool keyboard=button.IsKeyboardFocused;FocusReport(item.Key);
            if(keyboard){
                var next=Ui<StackPanel>("ReportTable").Children.OfType<Button>().FirstOrDefault(b=>AutomationProperties.GetName(b)==Readout(item));
                if(next!=null)next.Focus();
            }
        };
        return button;
    }
    void DrawResources(ResourceValue[] values,ResourceValue total,double width){
        var list=Ui<StackPanel>("ReportTable");list.Children.Clear();
        bool tiny=width<484;
        foreach(var item in new ResourceValue[]{null}.Concat(values).Concat(new[]{total})){
            bool header=item==null,summary=item==total;
            string[] cells=header?new[]{"Resource","Demand","Capacity","Gap","Util."}:
                new[]{item.Name,Num(item.Need),item.Capacity,item.Signed,item.Ratio};
            var row=new Grid{MinHeight=43,Margin=new Thickness(4,0,4,0)};
            if(tiny){
                if(header)continue;
                var col=new StackPanel();
                col.Children.Add(Label(cells[0]+"   /   "+cells[3]+" gap",14,item.Unknown?Muted:item.Gap<0?Scarlet:Forest,true));
                col.Children.Add(Label("Demand "+cells[1]+"  ·  Capacity "+cells[2]+"  ·  "+cells[4],13,Muted));
                row.Children.Add(col);
            }else{
                foreach(int col in new[]{28,17,19,16,20})row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(col,GridUnitType.Star)});
                for(int i=0;i<5;i++){
                    string color=header||i<3||item.Unknown?Navy:item.Gap<0?Scarlet:Forest;
                    var text=Label(cells[i],width>=1250?14:12,color,summary||header||i==0||i>=3);
                    text.TextAlignment=i==0?TextAlignment.Left:TextAlignment.Center;
                    var cell=new Border{Child=text,Margin=new Thickness(1,4,1,4),CornerRadius=new CornerRadius(5),VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(1,4,1,4)};
                    if(!header&&i==4&&item.Ratio!="—")cell.Background=Ink(item.Gap<0?"#FFE0E0":"#D3F0DB");
                    Grid.SetColumn(cell,i);row.Children.Add(cell);
                }
            }
            if(header)list.Children.Add(new Border{Child=row,Background=Ink("#F1F6FD"),CornerRadius=new CornerRadius(10,10,0,0)});
            else list.Children.Add(LineAction(item,row,summary?"#D6E8FF":focusKey==item.Key?"#E4F1FF":"White"));
            list.Children.Add(new Border{Height=1,Background=Ink(Divider)});
        }
    }
    void DrawBars(ResourceValue[] values,double width){
        var list=Ui<StackPanel>("ReportGraph");list.Children.Clear();
        list.Children.Add(Label("Load by line",16,Navy,true));
        var legend=new WrapPanel{Margin=new Thickness(0,5,0,8)};
        var names=new[]{"Local","Surplus","Shortfall","Limit","South supply"};
        var colors=new[]{PlanColor(activeKind),BarGreen,BarRed,Navy,IutYellow};
        for(int i=0;i<(breakTab==1?5:4);i++){
            legend.Children.Add(new Border{Width=i==3?3:9,Height=11,Background=Ink(colors[i]),Margin=new Thickness(0,0,4,0)});
            legend.Children.Add(Label(names[i]+"   ",12,Muted,true));
        }
        list.Children.Add(legend);
        decimal max=Math.Max(1,values.Max(v=>Math.Max(v.Cap,v.Need)));
        foreach(var item in values){
            var body=new StackPanel{Margin=new Thickness(6,6,6,8)};
            var head=new DockPanel();
            var number=Label(item.Unknown?"No limit":item.Short>0?"("+Num(item.Short)+")":item.Surplus>0?Num(item.Surplus):"Met",13,item.Unknown?Muted:item.Short>0?Scarlet:Forest,true);
            DockPanel.SetDock(number,Dock.Right);head.Children.Add(number);head.Children.Add(Label(item.Name,13,Navy,true));body.Children.Add(head);
            var track=new Grid{Height=15,Background=Ink("#EAF0F7"),Margin=new Thickness(0,6,0,0)};
            decimal local=item.Unknown?item.Need:item.Need-item.Short-Math.Max(0,item.Support);
            var parts=new[]{local,Math.Abs(item.Support),item.Surplus,item.Short,max-Math.Max(item.Need,item.Cap)};
            var fills=new[]{item.Unknown?"#9DAFC0":PlanColor(activeKind),IutYellow,BarGreen,BarRed,"Transparent"};
            for(int j=0;j<parts.Length;j++){
                track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength((double)parts[j],GridUnitType.Star)});
                var section=new Border{Background=Ink(fills[j])};Grid.SetColumn(section,j);track.Children.Add(section);
            }
            if(!item.Unknown){
                var tick=new Border{Width=3,Margin=new Thickness(0,-3,0,-3),HorizontalAlignment=HorizontalAlignment.Right,Background=Ink(Navy)};
                Grid.SetColumnSpan(tick,item.Support>0?1:3);track.Children.Add(tick);
            }
            body.Children.Add(track);list.Children.Add(LineAction(item,body,item.Key==focusKey?"#E4F1FF":"White"));
        }
    }
    static string RouteText(int k,int[] x,MonthPlan plan){
        if(k==3||k==4){
            var parts=k==3?plan.North:plan.South;
            return "H4 "+Num(parts[0])+" + H6 2V "+Num(parts[1])+" + H6 4V "+Num(parts[2]);
        }
        if(k==5||k==6)return "A6 "+Num(AShare(x[4]+x[24],k==5))+" + A4 slots "+Num(Slots(AShare(x[3],k==5),k==5?124:142));
        if(k==7||k==8)return "P15 "+Num(x[16])+" + PSB "+Num(x[25]);
        if(k==9||k==10)return "ZD30 "+Num(x[17])+" + MHCV "+Num(x[26])+" + PSB "+Num(x[44]);
        if(k==13)return "H2 "+Num(x[5])+" + H4 "+Num(x[6])+" + H6 "+Num(x[7]);
        if(k==14)return "PSB H2 "+Num(x[5]);
        if(k==11)return "H4 "+Num(x[0])+" + PSB "+Num(x[6]);
        if(k==12)return "Auto A4 "+Num(x[3]);
        if(k==0)return "A6 "+Num(x[4])+" + PSB "+Num(x[24]);
        return k==1?"H6 2V "+Num(x[1])+" + PSB "+Num(x[7]):"Auto H6 4V "+Num(x[2]);
    }
    void CalculationDetails(ResourceValue[] values,int[] x,MonthPlan plan,int m){
        var expander=Ui<Expander>("ReportRaw");
        expander.Header="Monthly calculation details   /   "+months[m]+"   /   "+(focusKey<0?categoryNames[breakTab>=5?0:breakTab]:lineNames[focusKey]);
        var table=new StackPanel{MinWidth=820,Margin=new Thickness(0,10,0,0)};
        int[] widths={16,34,12,12,14,12};
        table.Children.Add(DetailLine(new[]{"Line","Demand calculation","Demand","Capacity","Serviced","Gap"},widths,true));
        int n=0;
        foreach(var v in values.Where(a=>focusKey<0||focusKey==a.Key)){
            table.Children.Add(DetailLine(new[]{v.Name,RouteText(v.Key,x,plan),Num(v.Need),v.Capacity,v.Unknown?"—":Num(v.Need-v.Short),v.Signed},widths,false,n++%2==0));
            var action=CalculationButton(v.Key,RuleFor(v.Key),v.Name);
            rowButtons[v.Key]=action;
            action.HorizontalAlignment=HorizontalAlignment.Left;
            table.Children.Add(action);
        }
        if(breakTab==1)table.Children.Add(Tile(Label(plan.Direction(3)+"   /   South demand "+Num(plan.South.Sum())+"   /   H1 "+Num(plan.H1)+" + Ennore "+Num(plan.Ennore)+"   /   North shortfall "+Num(plan.NorthShort),14,"White",true),Navy));
        if(breakTab==5)table.Children.Add(Tile(Label(plan.Direction(5)+"   /   A4 "+Num(Math.Abs(plan.A4Flow))+"   /   A6 "+Num(Math.Abs(plan.A6Flow)),14,"White",true),Navy));
        expander.Content=EnableScrolling(new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=table});
    }
    void DrawInsights(decimal[] risk,MonthPlan[] plans,ResourceValue selected,string units,ResourceValue[][] yearly){
        var list=Ui<StackPanel>("ReportInsights");list.Children.Clear();
        list.Children.Add(Mark(Symbol(6,Ocean),"Key insights",18,Navy));
        int first=Array.FindIndex(risk,x=>x>0);
        AddInsight(list,Symbol(3,Ocean),"First shortfall",first<0?selected.Unknown?"No known shortfall": "None this year":months[first]);
        AddInsight(list,Symbol(6,Ocean),"Months over capacity",risk.Count(x=>x>0)+" of 12");
        var active=yearly.SelectMany(a=>a).Where(v=>focusKey<0||v.Key==focusKey).ToArray();
        decimal net=active.GroupBy(v=>v.Key).Sum(g=>Math.Max(0,-g.Sum(v=>v.Gap)));
        AddInsight(list,ReportIcon(7,Scarlet),"Annual net shortfall",active.Any(v=>v.Unknown)?"Capacity unavailable":Num(net)+" "+units.ToLowerInvariant());
        AddInsight(list,ReportIcon(7,Scarlet),"Sum of monthly shortfalls",Num(risk.Sum())+" "+units.ToLowerInvariant());
        if(breakTab==1){
            var p=plans[period.SelectedIndex];
            AddInsight(list,Symbol(4,Ocean),p.Direction(3),"   /   South shortfall "+Num(Math.Max(0,p.South.Sum()-p.H1-p.Ennore-p.Reverse)));
        }else if(selected.Unknown)AddInsight(list,Symbol(8,Scarlet),"Incomplete capacity","Check H2 supplier limit");
    }
    static void AddInsight(StackPanel list,UIElement icon,string caption,string value){
        var row=new DockPanel{Margin=new Thickness(0,12,0,12)};
        var marker=(FrameworkElement)icon;marker.Margin=new Thickness(0,0,11,0);row.Children.Add(marker);
        var body=new StackPanel();body.Children.Add(Label(caption,13,Muted));body.Children.Add(Label(value,16,Navy,true));
        row.Children.Add(body);list.Children.Add(row);list.Children.Add(new Border{Height=1,Background=Ink(Divider)});
    }
}
