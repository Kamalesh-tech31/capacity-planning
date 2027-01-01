using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Xml.Linq;

public partial class Planner {
    const int ComparisonLimit=3;
    // A plan keeps its identity when it moves between baseline and comparison.
    const string BarRed="#D94146",BarGreen="#A5E6B2",IutYellow="#FFCC29";
    static string PlanColor(string kind){
        switch(kind){
            case "3+9":return "#81C6FF";
            case "6+6":return "#1559C4";
            case "9+3":return "#09264E";
            case "Rolling":return "#369FE5";
            case "MPB":return "#4569A5";
            case "Corporate":return "#086D98";
            default:return "#5C91EE";
        }
    }
    // Keep numeric labels legible on both white and the pale selected-month background.
    static string PlanInk(string kind){
        switch(kind){
            case "3+9":return "#16659B";
            case "Rolling":return "#005984";
            case GenericPlan:return "#2755A2";
            default:return PlanColor(kind);
        }
    }
    static string BarInk(string kind){
        return kind=="6+6"||kind=="9+3"||kind=="MPB"||kind=="Corporate"?"White":"#071E39";
    }
    sealed class ComparedPlan {
        public readonly string Id,Kind;
        public readonly int[][] Data;
        public ComparedPlan(XElement entry){
            Id=(string)entry.Attribute("id");Kind=SavedKind(entry);
            Data=Rows(entry);
        }
    }
    readonly List<ComparedPlan> comparisons=new List<ComparedPlan>();
    static bool SelectComparison(List<ComparedPlan> chosen,ComparedPlan item,bool include){
        int position=chosen.FindIndex(x=>x.Kind==item.Kind);
        if(!include){if(position>=0)chosen.RemoveAt(position);return true;}
        if(position>=0)return true;
        if(chosen.Count>=ComparisonLimit)return false;
        chosen.Add(item);return true;
    }
    List<ComparedPlan> CompareOptions(){
        return PlanCategories().Where(e=>SavedKind(e)!=activeKind).Select(e=>new ComparedPlan(e)).ToList();
    }
    void BuildComparison(){
        Ui<CheckBox>("CompareToggle").Click+=delegate{
            if(comparisons.Count==0)ChooseComparisons();
            else{ClearComparison();RefreshComparison();}
        };
        Btn("EditComparisons").Click+=delegate{ChooseComparisons();};
    }
    void ClearComparison(){
        comparisons.Clear();
        UpdateComparisonControls();
    }
    void UpdateComparisonControls(){
        var toggle=Ui<CheckBox>("CompareToggle");
        toggle.IsChecked=comparisons.Count!=0;
        toggle.Visibility=source!=null&&tab==0?Visibility.Visible:Visibility.Collapsed;
        toggle.IsEnabled=matches.Length!=0;
        var edit=Btn("EditComparisons");
        edit.Visibility=tab==0&&comparisons.Count>0?Visibility.Visible:Visibility.Collapsed;
        edit.Content="Edit ("+comparisons.Count+")";
    }
    void ChooseComparisons(){
        try{
            var available=CompareOptions();
            if(available.Count==0){
                var empty=new StackPanel();
                empty.Children.Add(Label("Import a different plan category from the baseline dropdown to compare.",15,Navy));
                Dialog("No comparisons yet",empty,"Close");return;
            }
            var chosen=new List<ComparedPlan>(comparisons);
            var panel=ComparisonPicker(available,chosen);
            if(!Dialog("Compare plans",panel,"Apply",460))return;
            comparisons.Clear();comparisons.AddRange(chosen);
            RefreshComparison();
        }catch(Exception e){Notice("Cannot compare these plans. "+e.Message);Viewport.ScrollToTop();}
        finally{UpdateComparisonControls();}
    }
    StackPanel ComparisonPicker(List<ComparedPlan> available,List<ComparedPlan> chosen){
        var panel=new StackPanel();
        panel.Children.Add(Label("Baseline   /   "+activeKind,16,PlanInk(activeKind),true));
        var count=Label("",14,Muted,true);count.Margin=new Thickness(0,6,0,10);panel.Children.Add(count);
        var list=new StackPanel();
        var boxes=new List<CheckBox>();
        Action sync=()=>{
            count.Text=chosen.Count+" of 3 selected   ·   Bars follow selection order";
            foreach(var box in boxes){
                var option=(ComparedPlan)box.Tag;
                int n=chosen.FindIndex(x=>x.Id==option.Id);
                box.IsEnabled=n>=0||chosen.Count<ComparisonLimit;
                box.IsChecked=n>=0;
                AutomationProperties.SetItemStatus(box,n<0?"Not selected":"Bar "+(n+2));
            }
        };
        foreach(var item in available){
            var body=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(8,2,0,2),MaxWidth=Math.Max(130,Math.Min(340,ActualWidth-142))};
            body.Children.Add(new Border{Width=12,Height=12,CornerRadius=new CornerRadius(2),
                Background=Ink(PlanColor(item.Kind)),Margin=new Thickness(0,0,8,0)});
            body.Children.Add(Label(item.Kind,14,PlanInk(item.Kind),true));
            var box=new CheckBox{Tag=item,Content=body,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(3,4,4,4)};
            AutomationProperties.SetName(box,item.Kind);
            box.Click+=delegate{SelectComparison(chosen,item,box.IsChecked==true);sync();};
            boxes.Add(box);list.Children.Add(box);
        }
        sync();
        panel.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            MaxHeight=Math.Min(300,SystemParameters.WorkArea.Height*.42)});
        panel.Children.Add(Label("Only the chart changes. Cards and inferences stay on the baseline.",13,Muted));
        return panel;
    }

    // Toggle and edit touch only the chart. Existing cards, advice, coverage and
    // selections remain where they are, even when the user inspects a comparison.
    void RefreshComparison(){
        int key=FocusKey;
        if(tab!=0||source==null||invalid>=0||matches.Length==0)return;
        if(detail!=null)detail.IsOpen=false;
        var raw=edits.Select(ParseRow).ToArray();
        RenderComparison(raw.Select((r,m)=>At(r,Plan(r,m),key)).ToArray(),key,raw);
    }
    // IUT is allocated work. Incoming support covers part of local demand.
    // Outgoing support uses local capacity in addition to that demand.
    struct PlanBar {
        public decimal Demand,Capacity,Incoming,Outgoing,InEngines,OutEngines,Shortfall,Surplus;
        public decimal Local {get{return Math.Max(0,Demand-Incoming-Shortfall);}}
        public decimal Peak {get{return Demand+Outgoing+Surplus;}}
        public PlanBar(PointValue v){
            Demand=v.Need;
            Capacity=v.Cap;
            Incoming=Math.Min(v.Need,Math.Max(0,v.Support));
            Outgoing=Math.Max(0,-v.Support);
            Shortfall=v.Cap<0?0:v.Short;
            Surplus=v.Cap<0?0:v.Surplus;
            // A fractional A4 conversion may release zero whole slots at the receiver.
            InEngines=v.Support>=0?v.Sent:0;
            OutEngines=v.Support<0?v.Sent:0;
        }
        public static PlanBar Annual(PlanBar[] bars){
            // Match the annual KPI's net balance, retaining each transfer direction.
            var total=new PlanBar{Demand=bars.Sum(x=>x.Demand),Incoming=bars.Sum(x=>x.Incoming),
                Capacity=bars.Any(x=>x.Capacity<0)?-1:bars.Sum(x=>x.Capacity),
                Outgoing=bars.Sum(x=>x.Outgoing),InEngines=bars.Sum(x=>x.InEngines),OutEngines=bars.Sum(x=>x.OutEngines)};
            if(total.Capacity>=0){
                var balance=Service(total.Demand,total.Demand,total.Capacity,total.InEngines+total.OutEngines,total.Incoming-total.Outgoing);
                total.Shortfall=balance.Short;total.Surplus=balance.Surplus;
            }else{
                // A missing monthly limit makes the annual capacity comparison unknown.
                total.Incoming=total.Outgoing=0;
            }
            return total;
        }
        public string GapText {
            get{return Capacity<0?"":Shortfall>0?"\nShortfall  "+Num(Shortfall):Surplus>0?"\nSurplus  "+Num(Surplus):"\nBalanced";}
        }
        public string TransferText {
            get{return InEngines+OutEngines==0?"":"\nModelled IUT   ·   In "+Num(InEngines)+"   /   Out "+Num(OutEngines)+" engines";}
        }
    }
    PlanBar OtherPlanBar(ComparedPlan item,int key,int month,int[] current){
        var original=item.Data[month];
        var x=month<ActualMonths(item.Kind)?(int[])original.Clone():Scaled(original,growth);
        // Run the same dispatch rules with this revision's own mix and the currently
        // visible capacity, shifts and priorities. Never write back to either plan.
        foreach(int i in capacityFields)x[i]=current[i];
        if(key==14)return new PlanBar(x[29]<0?new PointValue{Need=x[5],Cap=-1}:Service(x[5],x[5],x[29],0,0));
        var routed=new MonthPlan(x,true,orders,shifts,month);
        return new PlanBar(At(x,routed,key));
    }
    PlanBar[][] ComparisonValues(PointValue[] year,int key,int[][] current,bool annual){
        var series=new List<PlanBar[]>{year.Select(v=>new PlanBar(v)).ToArray()};
        foreach(var item in comparisons)
            series.Add(Enumerable.Range(0,12).Select(m=>OtherPlanBar(item,key,m,current[m])).ToArray());
        return annual?series.Select(x=>new[]{PlanBar.Annual(x)}).ToArray():series.ToArray();
    }
    static void AddBarParts(StackPanel stack,PlanBar bar,string color,double height,decimal top){
        Action<decimal,string,string> part=(amount,fill,tag)=>{
            if(amount<=0)return;
            stack.Children.Add(new Border{Tag=tag,Height=height*(double)(amount/top),Background=Ink(fill)});
        };
        // WPF stacks top-down. Local work, exports and spare capacity sit below
        // the limit. Incoming support and the remaining gap sit above it.
        part(bar.Shortfall,BarRed,"shortfall");
        part(bar.Incoming,IutYellow,"incoming");
        part(bar.Surplus,BarGreen,"surplus");
        part(bar.Outgoing,IutYellow,"outgoing");
        part(bar.Local,color,"local");
    }
    static void AddBalanceLegend(WrapPanel legend,bool transfers){
        if(transfers){
            var transfer=SeriesLegend("IUT",IutYellow);
            transfer.ToolTip="Incoming transfers cover local demand. Outgoing transfers use local capacity.";
            legend.Children.Add(transfer);
        }
        legend.Children.Add(SeriesLegend("Surplus",BarGreen));
        legend.Children.Add(SeriesLegend("Shortfall",BarRed));
    }
    static FrameworkElement SeriesLegend(string title,string color,bool line=false){
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,12,5)};
        row.Children.Add(new Border{Width=line?20:12,Height=line?3:12,CornerRadius=new CornerRadius(2),Background=Ink(color)});
        var text=Label(title,13,Navy,true);text.Margin=new Thickness(6,0,0,0);
        text.MaxWidth=185;text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;
        row.Children.Add(text);return row;
    }
    static void Place(Grid grid,FrameworkElement child,int row,int col,int span=1){
        Grid.SetRow(child,row);Grid.SetColumn(child,col);Grid.SetColumnSpan(child,span);grid.Children.Add(child);
    }
    void RenderComparison(PointValue[] year,int key,int[][] rows){
        // The H2 supplier view has no standalone capacity chart in the original
        // dashboard. Give it a single baseline so the in-card toggle is reachable.
        bool grouped=comparisons.Count>0||key==14;
        foreach(string id in new[]{"Legend","Plot","PlotFit"})
            Ui<FrameworkElement>(id).Visibility=grouped?Visibility.Collapsed:Visibility.Visible;
        var host=Ui<StackPanel>("ComparisonPanel");
        host.Children.Clear();host.Visibility=grouped?Visibility.Visible:Visibility.Collapsed;
        if(!grouped)return;
        bool annual=AnnualView;
        var series=ComparisonValues(year,key,rows,annual);
        string[] kinds=new[]{activeKind}.Concat(comparisons.Select(p=>p.Kind)).ToArray();
        var caps=year.Select(p=>p.Cap<0?(decimal?)null:p.Cap).ToArray();
        if(annual)caps=new[]{caps.All(x=>x.HasValue)?caps.Sum():(decimal?)null};
        bool fixedCap=caps[0].HasValue&&caps.All(x=>x==caps[0]);
        var bars=series.SelectMany(x=>x).ToArray();
        var legend=new WrapPanel{Margin=new Thickness(0,8,0,0)};host.Children.Add(legend);
        for(int s=0;s<kinds.Length;s++)
            legend.Children.Add(SeriesLegend((s==0?"Baseline · ":"")+kinds[s],PlanColor(kinds[s])));
        if(caps.Any(x=>x.HasValue)){
            AddBalanceLegend(legend,bars.Any(b=>b.InEngines+b.OutEngines>0));
            legend.Children.Add(SeriesLegend("Capacity"+(fixedCap?"  "+Num(caps[0].Value):""),Purple,true));
        }else legend.Children.Add(Label("Capacity unavailable",12,Muted));

        decimal max=Math.Max(1m,Math.Max(bars.Max(x=>x.Peak),caps.Max()??0m));
        decimal step=(decimal)Math.Pow(10,Math.Floor(Math.Log10((double)max/4)));
        decimal unit=new[]{1m,1.5m,2m,2.5m,3m,4m,5m,6m,8m,10m}.First(n=>n*step*4>=max)*step;
        decimal top=unit*4;
        int axis=Math.Max(52,Num(top).Length*7+10);
        int periods=caps.Length;
        // Never split the fiscal year. Below the minimum usable grid width,
        // scale the complete plot, values and controls down as a single unit.
        double width=Ui<StackPanel>("ChartHead").Width;
        double layoutWidth=Math.Max(width,annual?320:axis+periods*40);
        var grid=new Grid{Width=layoutWidth};
        host.Children.Add(new Viewbox{Child=grid,StretchDirection=StretchDirection.DownOnly,Margin=new Thickness(0,0,0,6)});
        bool tight=!annual&&layoutWidth<725;
        double height=annual?206:tight?166:190;
        const double head=12,monthHeight=23;
        double lineHeight=tight?16:19;
        grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(axis)});
        for(int j=0;j<periods;j++)grid.ColumnDefinitions.Add(new ColumnDefinition());
        for(int j=0;j<=4;j++){
            double y=head+j*height/4;
            var tick=Label(Num(unit*(4-j)),tight?11:12,Muted);
            tick.TextAlignment=TextAlignment.Right;tick.VerticalAlignment=VerticalAlignment.Top;
            tick.Margin=new Thickness(0,y-8,6,0);Place(grid,tick,0,0);
            Place(grid,new Border{Height=1,Background=Ink(Divider),VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,y,0,0)},0,1,periods);
        }
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,head+height+monthHeight,4,0)};
        for(int s=0;s<series.Length;s++){
            var tag=BarLabel(kinds[s],PlanInk(kinds[s]),0);tag.Height=lineHeight;
            labels.Children.Add(tag);
        }
        if(!fixedCap){
            var tag=BarLabel("Cap.",Purple,0);tag.Height=lineHeight;labels.Children.Add(tag);
        }
        Place(grid,labels,0,0);
        for(int m=0;m<periods;m++){
            bool selected=!annual&&period.SelectedIndex==m;
            string periodText=annual?FiscalYear:months[m];
            var group=new StackPanel{Tag="month"+m,Background=selected?Ink("#E4F0FD"):Brushes.Transparent};
            Place(grid,group,0,m+1);
            double pad=tight?2:4;
            var cluster=new UniformGrid{Columns=series.Length,Rows=1,Height=head+height,
                MaxWidth=annual?series.Length*108:series.Length*30,Margin=new Thickness(pad,0,pad,0)};
            group.Children.Add(cluster);
            var monthLabel=Label(annual?FiscalYear:periodText.Substring(0,3),tight?12:13,selected?Ocean:Navy,true);
            monthLabel.Height=monthHeight;monthLabel.TextAlignment=TextAlignment.Center;group.Children.Add(monthLabel);
            for(int s=0;s<series.Length;s++){
                PlanBar bar=series[s][m];
                string value=Num(bar.Demand);
                string type=annual?PeriodRule(kinds[s]):m<ActualMonths(kinds[s])?"Actual":"Projection";
                string title=periodText+"   /   "+kinds[s]+"   ·   "+type;
                string info=value+" "+(key==14?"engines":UnitsText)+"   /   Capacity "+(caps[m].HasValue?Num(caps[m].Value):"—")+bar.TransferText+bar.GapText;
                var slot=new Grid{Background=Brushes.Transparent,Margin=new Thickness(1,0,1,0),Tag="bar"+s,
                    ToolTip=new ToolTip{Content=ChartTip(title,info,PlanInk(kinds[s])),Padding=new Thickness(0),BorderThickness=new Thickness(0)}};
                AutomationProperties.SetName(slot,title+"   "+info);
                var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom};
                AddBarParts(stack,bar,PlanColor(kinds[s]),height,top);
                slot.Children.Add(stack);cluster.Children.Add(slot);
                var number=BarLabel(value,PlanInk(kinds[s]),0);
                number.Height=lineHeight;number.ToolTip=title+"   "+info;group.Children.Add(number);
            }
            if(!fixedCap){
                var limit=BarLabel(caps[m].HasValue?Num(caps[m].Value):"—",Purple,0);
                limit.Height=lineHeight;group.Children.Add(limit);
            }
            if(!annual&&key<14){
                var switcher=MonthSwitch(key,m,rows[m]);switcher.Margin=new Thickness(2,3,2,0);group.Children.Add(switcher);
            }
        }
        // Keep one segment across every contiguous set of equal monthly limits.
        for(int m=0;m<periods;){
            int end=m+1;while(end<periods&&caps[end]==caps[m])end++;
            if(caps[m].HasValue){
                double y=head+height*(1-(double)(caps[m].Value/top));
                Place(grid,new Border{Tag="capacity",Height=3,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,y-1.5,0,0),
                    Background=Ink(Purple),IsHitTestVisible=false},0,1+m,end-m);
            }
            m=end;
        }
    }
}
