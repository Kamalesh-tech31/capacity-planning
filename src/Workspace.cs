using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

public partial class Planner {
    static readonly string[] navIds={"Overview","Inputs","Details","Annual","History","RulesNav"};
    static readonly string[] navTitles={"Overview","What-if Analysis","Breakdown","Heatmap","Revision History","Logic & Rules"};
    static readonly string[] pages={"Summary","Editor","Report","Year","Log","Rules"};
    static readonly string[] glyphs={
        "M2,2 H9 V9 H2 Z M13,2 H20 V9 H13 Z M2,13 H9 V20 H2 Z M13,13 H20 V20 H13 Z",
        "M2,5 H8 M12,5 H20 M2,16 H13 M17,16 H20 M8,2 H12 V8 H8 Z M13,13 H17 V19 H13 Z",
        "M2,3 H20 V19 H2 Z M2,8 H20 M2,13.5 H20 M9,8 V19",
        "M2,4 H20 V20 H2 Z M2,9 H20 M6,1 V6 M16,1 V6 M7,13 H9 M13,13 H15 M7,16 H9 M13,16 H15",
        "M2,6 H20 L15,1 M20,16 H2 L7,21",
        "M3,9 A9,9 0 1 1 4,16 M3,3 V9 H9 M11,6 V12 L15,14",
        "M2,20 V13 H6 V20 Z M9,20 V8 H13 V20 Z M16,20 V2 H20 V20 Z",
        "M2,11 A9,9 0 1 0 20,11 A9,9 0 1 0 2,11 M11,11 L15,6",
        "M11,2 L21,20 H1 Z M11,8 V13 M11,16 V17",
        "M2,11 A9,9 0 1 0 20,11 A9,9 0 1 0 2,11 M6,11 L10,15 16,8",
        "M2,3 H8 L11,5 14,3 H20 V18 H14 L11,20 8,18 H2 Z M11,5 V20"
    };
    static UIElement Symbol(int icon,string color){
        var canvas=new Canvas{Width=22,Height=22,VerticalAlignment=VerticalAlignment.Center};
        canvas.Children.Add(new Path{Data=Geometry.Parse(glyphs[icon]),Stroke=Ink(color),StrokeThickness=1.65,
            StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        return canvas;
    }

    // Handle the wheel at the page before a single-line editor or horizontal table consumes it.
    static ScrollViewer EnableScrolling(ScrollViewer page,ScrollViewer table=null){
        page.Background=Brushes.Transparent;
        page.PanningMode=page.HorizontalScrollBarVisibility==ScrollBarVisibility.Disabled?PanningMode.VerticalOnly:PanningMode.Both;
        double remainder=0;
        page.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e){
            if(e.Handled||e.Delta==0||(Keyboard.Modifiers&ModifierKeys.Control)!=0)return;
            var target=table??page;
            bool horizontal=(Keyboard.Modifiers&ModifierKeys.Shift)!=0&&target.ScrollableWidth>0;
            if(!horizontal)target=page;
            // Leave an open dropdown in control of its own list.
            var node=e.OriginalSource as DependencyObject;
            while(node!=null&&node!=page){
                var combo=node as ComboBox;
                if(combo!=null&&combo.IsDropDownOpen)return;
                node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node);
            }
            if(node!=page)return;
            e.Handled=true;
            if(!horizontal&&page.ScrollableHeight<=0)return;
            int lines=SystemParameters.WheelScrollLines;
            if(lines<0){
                if(horizontal){if(e.Delta>0)target.PageLeft();else target.PageRight();}
                else if(e.Delta>0)page.PageUp();else page.PageDown();
                return;
            }
            // A precision touchpad may send several partial wheel increments per line.
            if(Math.Sign(remainder)!=Math.Sign(e.Delta))remainder=0;
            remainder+=e.Delta/120.0*lines;
            int steps=(int)remainder;remainder-=steps;
            for(int i=0;i<Math.Abs(steps);i++){
                if(horizontal){if(steps>0)target.LineLeft();else target.LineRight();}
                else if(steps>0)page.LineUp();else page.LineDown();
            }
        };
        return page;
    }
    int heatColumns=12;
    void BuildNavigation(){
        EnableScrolling(Viewport);BuildPlanHeader();
        EnableScrolling(Ui<ScrollViewer>("NavScroll"));

        for(int i=0;i<navIds.Length;i++){
            int id=i;var b=Btn(navIds[i]);
            b.ToolTip=navTitles[i]+"   Ctrl+"+(i+1);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
            var content=new StackPanel{Orientation=Orientation.Horizontal};
            content.Children.Add(Symbol(i==5?10:i==4?5:i,Navy));
            content.Children.Add(new TextBlock{Text=navTitles[i],Margin=new Thickness(12,0,0,0),Foreground=Ink(Dark),FontSize=14});
            b.Content=content;
            AutomationProperties.SetName(b,navTitles[i]);
            b.Click+=delegate{if(smallWindow)ToggleRail(false);Navigate(id);};
        }
        Btn("Options").Click+=delegate{ToggleRail(!railOpen);};
        Btn("ApplyOptions").Click+=delegate{ToggleRail(false);};
        root.SizeChanged+=delegate{LayoutRail();};
        Ui<StackPanel>("Page").SizeChanged+=delegate(object sender,SizeChangedEventArgs change){
            if(!change.WidthChanged)return;
            double w=Ui<StackPanel>("Page").ActualWidth;
            if(w==0)return;
            Ui<StackPanel>("Identity").Width=Math.Max(140,w-43);
            LayoutEditor(w);

            bool split=w>=902;
            var card=Ui<Border>("RingCard");
            card.Width=split?Math.Min(320,w*.267):Double.NaN;
            card.Margin=split?new Thickness(14,0,0,14):new Thickness(0,0,0,14);
            Grid.SetColumn(card,split?1:0);Grid.SetRow(card,split?0:1);
            compact=w<600;if(tab==5)LayoutRules(w);
            heatColumns=w>=880?12:w>=510?6:w>=365?3:2;
            ArrangeFilters();SizeChart();Draw();if(tab==4)ShowHistory();if(tab==2)DrawBreakdown();
        };
        LayoutRail();
    }
    bool smallWindow,layoutSet,railOpen;
    void ToggleRail(bool open){
        railOpen=open;
        bool drawer=smallWindow&&open;
        Ui<Border>("Rail").Width=drawer?root.ActualWidth:open?216:68;
        Viewport.Visibility=Ui<Border>("TopBar").Visibility=drawer?Visibility.Collapsed:Visibility.Visible;
        var labels=open?Visibility.Visible:Visibility.Collapsed;
        Ui<StackPanel>("ReportBrand").Children[1].Visibility=labels;
        Txt("Offline").Visibility=labels;
        Btn("ApplyOptions").Visibility=drawer?Visibility.Visible:Visibility.Collapsed;
        Btn("ApplyOptions").Content="Close navigation";
        string hint=open?"Collapse navigation":"Expand navigation";
        Btn("Options").ToolTip=hint;
        AutomationProperties.SetName(Btn("Options"),hint);
        foreach(var name in navIds){
            var button=Btn(name);
            ((StackPanel)button.Content).Children[1].Visibility=labels;
            button.HorizontalContentAlignment=open?HorizontalAlignment.Left:HorizontalAlignment.Center;
            button.Padding=open?new Thickness(10,9,10,9):new Thickness(0,9,0,9);
            button.Margin=new Thickness(0,0,open?4:2,4);
        }
    }
    void LayoutRail(){
        double w=root.ActualWidth>0?root.ActualWidth:Width;
        bool small=w<720;
        if(!layoutSet||small!=smallWindow){smallWindow=small;ToggleRail(false);layoutSet=true;}
        else if(small&&railOpen)Ui<Border>("Rail").Width=w;
        Grid.SetRow(Ui<WrapPanel>("Actions"),small?1:0);
        Ui<WrapPanel>("Actions").HorizontalAlignment=small?HorizontalAlignment.Left:HorizontalAlignment.Right;
        Ui<WrapPanel>("Actions").Margin=new Thickness(0,small?6:0,0,0);
        Txt("ReportFiscal").Visibility=w<540?Visibility.Collapsed:Visibility.Visible;
        Ui<Grid>("Header").Margin=new Thickness(w<600?8:18,8,w<600?8:18,8);
        Ui<StackPanel>("Page").Margin=w<600?new Thickness(10):new Thickness(22,16,22,24);
    }
    void SwitchPage(){
        for(int i=0;i<pages.Length;i++){
            bool selected=tab==i;
            var b=Btn(navIds[i]);
            b.IsEnabled=source!=null||i==0||i>=4;
            b.Background=Ink(selected?"#C5E4FF":"Transparent");
            string color=selected?Navy:"#F1F7FF";
            var body=(StackPanel)b.Content;
            ((TextBlock)body.Children[1]).Foreground=Ink(color);
            ((Path)((Canvas)body.Children[0]).Children[0]).Stroke=Ink(color);
            AutomationProperties.SetItemStatus(b,selected?"Current page":"");
            Ui<FrameworkElement>(pages[i]).Visibility=selected&&(source!=null||i>=4)&&(i==1||i==5||invalid<0)?Visibility.Visible:Visibility.Collapsed;
        }
        ShowStart();RefreshDemandPicker();
        Txt("PageTitle").Text=tab==0?"Capacity overview":navTitles[tab];
        Ui<TextBlock>("PracticeWarning").Visibility=source!=null&&tab!=4&&Practice?Visibility.Visible:Visibility.Collapsed;
        Txt("Draft").Text=source==null?"":dirty?"Temporary scenario":trialTitle;
        Ui<WrapPanel>("Heading").Visibility=tab==2||(tab==0&&source==null)?Visibility.Collapsed:Visibility.Visible;
        var icon=Ui<Viewbox>("PageIcon");
        if(!Equals(icon.Tag,tab)){icon.Child=Symbol(tab==5?10:tab==4?5:tab,Ocean);icon.Tag=tab;}
        Ui<StackPanel>("OptionsBody").Visibility=tab==0&&source!=null?Visibility.Visible:Visibility.Collapsed;
        operatingField.Visibility=(tab==3||tab==1)&&source!=null?Visibility.Visible:Visibility.Collapsed;
        var dock=Ui<WrapPanel>("TuningDock");
        var panel=Ui<WrapPanel>("Tuning");
        var target=tab==1?Ui<WrapPanel>("TrialOptions"):tab==0?Ui<WrapPanel>("PlanningRow"):dock;
        if(panel.Parent!=target){
            ((Panel)panel.Parent).Children.Remove(panel);
            target.Children.Insert(tab==0?1:0,panel);
        }
        var month=(FrameworkElement)period.Parent;
        var filters=Ui<WrapPanel>("Filters");
        var host=tab==1?panel:filters;
        if(month.Parent!=host){((Panel)month.Parent).Children.Remove(month);host.Children.Insert(tab==1?0:1,month);}
        month.Visibility=AnnualView?Visibility.Collapsed:Visibility.Visible;
        operatingField.Width=tab==1?316:184;
        if(tab==1){
            month.Width=132;
            WhatIfShifts();
        }
        Ui<WrapPanel>("TrialActions").Visibility=tab==1?Visibility.Visible:Visibility.Collapsed;
        panel.Visibility=tab>=4||source==null?Visibility.Collapsed:Visibility.Visible;
        ArrangeFilters();
        if(tab==1)DrawTrial();else Txt("Impact").Text="";
        SizeChart();if(tab==4)ShowHistory();
        BreakdownMode(tab==2);if(tab==2)DrawBreakdown();
    }
    void ArrangeFilters(){
        if(tab!=0)return;
        double w=Ui<StackPanel>("Page").ActualWidth;
        var filters=Ui<WrapPanel>("Filters");
        ((FrameworkElement)period.Parent).Visibility=AnnualView?Visibility.Collapsed:Visibility.Visible;
        double[] widths={115,135,100,140,115,115};
        int i=0;
        foreach(FrameworkElement item in filters.Children){
            double span=w>=600?widths[i]:w>=342?Math.Floor(w/2)-11:Math.Max(130,w-12);
            item.Width=span;i++;
        }
    }
    static Point OnRing(double fraction){
        return new Point(77+66*Math.Sin(fraction*2*Math.PI),77-66*Math.Cos(fraction*2*Math.PI));
    }
    void OpenLine(int line,int month){
        viewBox.SelectedIndex=0;
        period.SelectedIndex=month;
        SyncLine(line);
        Navigate(0);lineBox.Focus();
    }
    void SummaryRow(StackPanel panel,string[] names,int[] counts,int[] icons){
        var row=new UniformGrid{Columns=compact?1:3,Margin=new Thickness(-4,0,-4,10)};
        for(int i=0;i<3;i++){
            string color=i==1?Scarlet:i==2?"#825300":Ocean;
            var body=Figure(names[i],Num(counts[i]),"",color,22);
            row.Children.Add(Tile(Illustrated(icons[i],color,body),i==1?"#FFF0F2":i==2?"#FFF0B5":"#E3EDFD",9));
        }
        panel.Children.Add(row);
    }
    const int OverallH=-1,OverallA=-2;
    static readonly int[] heatKeys={11,1,2,4,3,OverallH,13,0,5,6,OverallA,7,8,9,10};
    static readonly string[] heatLabels={"H4","H6 2V","H6 4V","South","North","Overall H Assembly","H1","A6",
        "North","South","Overall A Assembly","Machining","Assembly","Machining","Assembly"};
    static readonly string[] heatGroups={"H Machining",null,null,"H Assembly",null,null,"PSB Assembly","A Machining",
        "A Assembly",null,null,"P15",null,"ZD30",null};
    static Load HeatLoad(MonthPlan p,int k){
        if(k>=0)return p.Lines[k];
        int first=k==OverallH?3:5;
        var north=p.Lines[first];var south=p.Lines[first+1];
        return new Load(north.demand+south.demand,north.capacity+south.capacity);
    }
    static void HeatHeading(Grid grid,string title,bool category){
        var label=Label(title,category?14:13,category?"White":Navy,true);
        var band=new Border{Child=label,Background=Ink(category?Navy:"#E5F0FC"),Padding=new Thickness(9,3,8,3),
            CornerRadius=new CornerRadius(4),Margin=new Thickness(0,category?6:3,0,1)};
        Grid.SetRow(band,grid.RowDefinitions.Count);Grid.SetColumnSpan(band,grid.ColumnDefinitions.Count);
        grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        grid.Children.Add(band);
    }
    static int[] HeatCounts(MonthPlan[] plans){
        int[] counts={heatKeys.Length,0,0};
        foreach(var p in plans)foreach(int k in heatKeys){
            var v=HeatLoad(p,k);
            int tier=Tier(v.Gap,v.capacity);
            if(tier==2)counts[1]++;
            if(tier==1)counts[2]++;
        }
        return counts;
    }
    bool allTrialShifts;
    void WhatIfShifts(){
        operatingShifts.Children.Clear();
        if(source==null||invalid>=0||period.SelectedIndex<0)return;
        int month=allTrialShifts?-1:period.SelectedIndex;
        var lines=Enumerable.Range(0,resources.Length).ToArray();
        var slots=Enumerable.Range(0,12).Where(m=>month<0||month==m).SelectMany(m=>{
            var row=ParseRow(edits[m]);
            return lines.Where(k=>!FixedLimit(row,k)).Select(k=>Slot(k,m));
        }).ToArray();
        YearShiftButtons(operatingShifts,lines,slots,"all eligible lines",month);
        var all=new CheckBox{Content="All 12 months",IsChecked=allTrialShifts,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,0,0),
            ToolTip="Choose the scope, then select 2 or 3 shifts. Single limits stay fixed."};
        all.Click+=delegate{allTrialShifts=all.IsChecked==true;WhatIfShifts();};
        operatingShifts.Children.Add(all);
    }
    void Heatmap(MonthPlan[] plans,int[][] rows){
        operatingShifts.Children.Clear();
        var lines=heatKeys.Where(k=>k>=0).ToArray();
        var slots=rows.SelectMany((row,m)=>lines.Where(k=>!FixedLimit(row,k)).Select(k=>Slot(k,m))).ToArray();
        YearShiftButtons(operatingShifts,lines,slots,"all Heatmap lines");
        var panel=Ui<StackPanel>("Heat");panel.Children.Clear();
        ruleCell=null;
        SummaryRow(panel,new[]{"Lines","Total Shortfalls","Marginal Shortfalls"},HeatCounts(plans),new[]{3,7,7});
        panel.Children.Add(Label("Demand in units · A assembly in A6 slots. Green = surplus / balanced. Yellow = 0–10% shortfall. Red = >10% shortfall.",14,Muted));
        for(int start=0;start<12;start+=heatColumns){
            var grid=new Grid{Margin=new Thickness(0,12,0,10)};
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(heatColumns<=3?112:175)});
            for(int j=0;j<heatColumns;j++)grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            for(int j=0;j<heatColumns;j++){
                var title=Label(months[start+j].Substring(0,3),14,Muted,true);
                title.TextAlignment=TextAlignment.Center;Grid.SetColumn(title,j+1);grid.Children.Add(title);
            }
            string group="";
            for(int r=0;r<heatKeys.Length;r++){
                int line=heatKeys[r];
                if(r==0||line==7)HeatHeading(grid,r==0?"AUTO + PSB ENGINES":"LCV ENGINES",true);
                if(heatGroups[r]!=null){group=heatGroups[r];HeatHeading(grid,group,false);}
                int row=grid.RowDefinitions.Count;
                grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                var label=Label(heatLabels[r],14,Dark,line<0);
                label.Margin=new Thickness(9,0,3,0);
                if(line<0)label.FontWeight=FontWeights.Bold;
                Grid.SetRow(label,row);grid.Children.Add(label);
                for(int j=0;j<heatColumns;j++){
                    int m=start+j;
                    var p=plans[m];var v=HeatLoad(p,line);
                    decimal need=v.demand+(line==OverallA?p.Support(5)+p.Support(6):line==OverallH?0:p.Support(line));
                    string text=(line<0?heatLabels[r]:group+" · "+heatLabels[r])+"   ·   "+months[m]+"\nService demand "+Num(need)+
                        "\nCapacity "+Num(v.capacity)+(line<0?"":"   "+ShiftLabel(line,m))+
                        "\nUtilization "+(v.capacity==0?"—":(need/v.capacity).ToString("0.#%"))+
                        (line>=3&&line<=6?"\nBefore IUT · "+Balance(v.capacity-need)+"\n"+p.Direction(line):"")+"\nNet · "+Balance(v.Gap);
                    var tile=new Button{ToolTip=text,Content=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Label(Num(need),13,Tone(v.Gap,v.capacity),true)},
                        Background=Ink(Shade(v.Gap,v.capacity)),Padding=new Thickness(1),Margin=new Thickness(2)};
                    if(tab==3&&line==ruleLine&&m==ruleMonth)ruleCell=tile;
                    AutomationProperties.SetName(tile,text);
                    tile.Click+=delegate{
                        if(line>=0){OpenLine(line,m);if(line==11){processBox.SelectedIndex=0;lineBox.SelectedItem="H4";}return;}
                        OpenLine(line==OverallH?3:5,m);plantBox.SelectedIndex=0;
                    };
                    Grid.SetRow(tile,row);Grid.SetColumn(tile,j+1);grid.Children.Add(tile);
                }
            }
            panel.Children.Add(grid);
        }
    }
}
