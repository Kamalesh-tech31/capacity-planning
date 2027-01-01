using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Xml.Linq;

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
    Button demandPicker;
    TextBlock demandCaption;
    void BuildPlanHeader(){
        var toggle=Btn("Options");
        var left=(DockPanel)toggle.Parent;
        left.Children.Remove(toggle);

        var brand=Ui<StackPanel>("ReportBrand");
        brand.Margin=new Thickness(0,0,0,18);
        brand.Children.RemoveAt(0);
        toggle.Content=new Path{Data=Geometry.Parse("M2,5 H22 M2,12 H22 M2,19 H22"),Stroke=Brushes.White,
            StrokeThickness=2,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            Width=24,Height=24,VerticalAlignment=VerticalAlignment.Center};
        toggle.Width=44;toggle.Padding=new Thickness(0);toggle.Margin=new Thickness(0);
        toggle.Background=Brushes.Transparent;toggle.HorizontalContentAlignment=HorizontalAlignment.Center;
        brand.Children.Insert(0,toggle);
        var title=(TextBlock)brand.Children[1];
        title.Margin=new Thickness(6,0,0,0);title.FontSize=16;

        var content=new DockPanel();
        var arrow=new Path{Data=Geometry.Parse("M0,0 L5,5 L10,0"),Stroke=Ink(Navy),StrokeThickness=1.7,
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0)};
        DockPanel.SetDock(arrow,Dock.Right);content.Children.Add(arrow);
        demandCaption=new TextBlock{TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,
            Foreground=Ink(Navy),FontSize=15,VerticalAlignment=VerticalAlignment.Center};
        content.Children.Add(demandCaption);
        demandPicker=new Button{Content=content,HorizontalContentAlignment=HorizontalAlignment.Stretch,
            MaxWidth=400,HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(12,5,12,5)};
        demandPicker.Click+=delegate{ShowDemandMenu();};
        demandPicker.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.F4||(e.SystemKey==Key.Down&&Keyboard.Modifiers==ModifierKeys.Alt)){
                e.Handled=true;ShowDemandMenu();
            }
        };
        ToolTipService.SetShowOnDisabled(demandPicker,true);
        left.LastChildFill=true;left.Children.Add(demandPicker);

        // Leave the separate startup and import handlers intact.
        Btn("Import").Visibility=Btn("Capacity").Visibility=Visibility.Collapsed;
        var actions=Ui<WrapPanel>("Actions");
        var export=new Button{Content="Export",Background=Ink(Ocean),Foreground=Brushes.White,FontSize=14,
            Padding=new Thickness(14,5,14,5),IsEnabled=false,ToolTip="Export is not available yet."};
        ToolTipService.SetShowOnDisabled(export,true);
        BuildComparison();
        actions.Children.Add(export);
        var header=Ui<Grid>("Header");
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        Grid.SetColumn(actions,1);actions.Margin=new Thickness(8,0,0,0);
    }
    void RefreshDemandPicker(){
        UpdateComparisonControls();
        demandCaption.Text=source==null?"Select baseline":activeKind;
        demandPicker.IsEnabled=savedCapacity!=null;
        demandPicker.ToolTip=savedCapacity==null?"Set up capacity first.":"Select baseline";
        AutomationProperties.SetName(demandPicker,source==null?demandCaption.Text:"Baseline "+activeKind);
    }
    // Build on demand, so just-accepted imports are available immediately and after restart.
    void ShowDemandMenu(){
        if(busy||savedCapacity==null)return;
        var menu=new ContextMenu{PlacementTarget=demandPicker,Placement=PlacementMode.Bottom,
            MinWidth=Math.Min(225,ActualWidth-24),MaxWidth=Math.Min(320,ActualWidth-24),MaxHeight=Math.Min(490,SystemParameters.WorkArea.Height-32)};
        var add=new MenuItem{Header="Import demand",ToolTip="Excel or PowerPoint",Padding=new Thickness(10,8,10,8),
            Foreground=Ink(Ocean),FontWeight=FontWeights.SemiBold};
        add.Click+=delegate{Pick();};
        menu.Items.Add(add);
        var limitsItem=new MenuItem{Header="Update capacity",ToolTip="Excel or PowerPoint",Padding=add.Padding,Foreground=Ink(Muted)};
        limitsItem.Click+=delegate{Pick(true);};menu.Items.Add(limitsItem);
        menu.Items.Add(new Separator());
        try{
            var saved=PlanCategories();
            if(saved.Length==0)menu.Items.Add(new MenuItem{Header="No saved plans",IsEnabled=false});
            foreach(var entry in saved){
                string kind=SavedKind(entry);
                bool selected=source!=null&&kind==activeKind;
                var row=new Border{Child=Label(kind,14,selected?"White":Navy,true),Padding=new Thickness(10,6,10,6),
                    CornerRadius=new CornerRadius(5),Background=selected?Ink(Ocean):Brushes.Transparent};
                var option=new MenuItem{Header=row,Padding=new Thickness(0,1,0,1),
                    HorizontalContentAlignment=HorizontalAlignment.Stretch};
                AutomationProperties.SetName(option,kind);
                AutomationProperties.SetItemStatus(option,selected?"Baseline":"");
                option.Click+=delegate{if(!busy&&savedCapacity!=null&&DiscardTrial())OpenSavedDemand(entry);};
                menu.Items.Add(option);
            }
        }catch(Exception ex){Notice("Could not read saved demands. "+ex.Message);}
        menu.IsOpen=true;
    }
    // Both callers have already checked capacity and confirmed any unsaved changes.
    void OpenSavedDemand(XElement entry){
        int[][] data;
        XElement evidence;
        try{
            // Historical rows also hold old capacity limits. Only restore demand and its sources.
            var saved=Rows(entry);
            data=CopyPlan(savedCapacity);
            for(int m=0;m<data.Length;m++)foreach(int i in demandFields)data[m][i]=saved[m][i];
            var prior=entry.Element("evidence")??new XElement("evidence");
            evidence=new XElement("evidence",
                baseEvidence.Elements("input").Where(e=>!demandFields.Contains((int)e.Attribute("field"))),
                prior.Elements("input").Where(e=>demandFields.Contains((int)e.Attribute("field"))),
                prior.Elements("ppt"));
        }catch(Exception ex){Notice("Cannot open this demand. "+ex.Message);return;}
        var schedule=source==null?null:baseShifts;
        if(basePriority!=null)SetPriorities(basePriority);
        scenarioHistory=false;
        revision=(string)entry.Attribute("id")??"";
        demandName=(string)entry.Attribute("demand");
        workingKind=SavedKind(entry);
        inputNote=PeriodRule(workingKind);
        baseEvidence=evidence;source=data;
        Activate(data,demandName);
        baselineVersion=loadedVersion=(string)entry.Attribute("rules");
        if(schedule!=null){
            baseShifts=schedule;shifts=(int[])schedule.Clone();ShowMonth();
        }
    }

    int heatColumns=12;
    void BuildNavigation(){
        EnableScrolling(Viewport);
        EnableScrolling(Ui<ScrollViewer>("NavScroll"));
        BuildPlanHeader();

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
            Ui<UniformGrid>("Coverage").Columns=w>=940?12:w>=528?6:w>=340?4:2;
            bool split=w>=785;
            var card=Ui<Border>("RingCard");
            card.Width=split?Math.Max(212,Math.Min(280,w*.24)):Double.NaN;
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
        bool small=w<660;
        if(!layoutSet||small!=smallWindow){smallWindow=small;ToggleRail(false);layoutSet=true;}
        else if(small&&railOpen)Ui<Border>("Rail").Width=w;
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
        ShowStart();
        RefreshDemandPicker();
        Txt("PageTitle").Text=tab==0?"Capacity overview":navTitles[tab];
        Ui<TextBlock>("PracticeWarning").Visibility=source!=null&&tab!=4&&Practice?Visibility.Visible:Visibility.Collapsed;
        Txt("Draft").Text=source==null?"":dirty?"Temporary scenario":trialTitle;
        Ui<WrapPanel>("Heading").Visibility=tab==2||(tab==0&&source==null)?Visibility.Collapsed:Visibility.Visible;
        var icon=Ui<Viewbox>("PageIcon");
        if(!Equals(icon.Tag,tab)){icon.Child=Symbol(tab==5?10:tab==4?5:tab,Ocean);icon.Tag=tab;}
        Ui<StackPanel>("OptionsBody").Visibility=tab==0&&source!=null?Visibility.Visible:Visibility.Collapsed;
        var dock=Ui<WrapPanel>("TuningDock");
        var panel=Ui<WrapPanel>("Tuning");
        if(tab!=0&&panel.Parent!=dock){
            tuningHome=(Panel)panel.Parent;tuningHome.Children.Remove(panel);dock.Children.Insert(0,panel);
        }else if(tab==0&&panel.Parent==dock){
            dock.Children.Remove(panel);tuningHome.Children.Insert(1,panel);
        }
        var month=(FrameworkElement)period.Parent;
        var filters=Ui<WrapPanel>("Filters");
        var host=tab==1?Ui<WrapPanel>("MonthDock"):filters;
        if(month.Parent!=host){((Panel)month.Parent).Children.Remove(month);host.Children.Insert(tab==1?0:1,month);}
        month.Visibility=AnnualView?Visibility.Collapsed:Visibility.Visible;
        if(tab==1)month.Width=132;
        Ui<WrapPanel>("TrialActions").Visibility=tab==1?Visibility.Visible:Visibility.Collapsed;
        panel.Visibility=tab>=4||source==null?Visibility.Collapsed:Visibility.Visible;
        ArrangeFilters();
        if(tab==1)DrawTrial();else Txt("Impact").Text="";
        SizeChart();if(tab==4)ShowHistory();
        BreakdownMode(tab==2);if(tab==2)DrawBreakdown();
    }
    Panel tuningHome;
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
        var selector=resourceBox;
        SyncLine(line);
        Navigate(0);lineBox.Focus();
    }
    void SummaryRow(StackPanel panel,string[] names,int[] counts,int[] icons){
        var row=new UniformGrid{Columns=compact?1:3,Margin=new Thickness(-4,0,-4,10)};
        for(int i=0;i<3;i++){
            string color=i==1?Scarlet:i==2?Forest:Ocean;
            var body=Figure(names[i],Num(counts[i]),"",color,22);
            row.Children.Add(Tile(Illustrated(icons[i],color,body),i==1?"#FFF0F2":i==2?"#E3F4EC":"#E3EDFD",9));
        }
        panel.Children.Add(row);
    }
    void Heatmap(MonthPlan[] plans){
        var panel=Ui<StackPanel>("Heat");panel.Children.Clear();
        int risks=plans.Count(plan=>plan.Lines.Any(v=>v.Gap<0)||At(ParseRow(edits[plan.Month]),plan,14).Short>0);
        SummaryRow(panel,new[]{"Resources tracked","Months with shortfalls","Months without known shortfalls"},
            new[]{resources.Length+1,risks,12-risks},new[]{3,7,8});
        panel.Children.Add(Label("Monthly capacity by resource",20,Dark,true));
        panel.Children.Add(Label("Demand in units · A assembly in A6 slots. Green = surplus / balanced. Yellow = 0–10% shortfall. Red = >10% shortfall. Grey = unavailable.",14,Muted));
        for(int start=0;start<12;start+=heatColumns){
            var grid=new Grid{Margin=new Thickness(0,12,0,10)};
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(heatColumns<=3?112:175)});
            for(int j=0;j<heatColumns;j++)grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            for(int j=0;j<heatColumns;j++){
                var title=Label(months[start+j].Substring(0,3),14,Muted,true);
                title.TextAlignment=TextAlignment.Center;Grid.SetColumn(title,j+1);grid.Children.Add(title);
            }
            for(int r=0;r<=resources.Length;r++){
                int line=r;
                grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                var label=Label(LineTitle(r),14,Dark,true);Grid.SetRow(label,r+1);grid.Children.Add(label);
                for(int j=0;j<heatColumns;j++){
                    int m=start+j;
                    var v=At(ParseRow(edits[m]),plans[m],r);
                    decimal gap=v.Cap+v.Support-v.Need;
                    string text=LineTitle(r)+"   ·   "+months[m]+"\nService Demand "+Num(v.Need)+(v.Cap<0?"\nCapacity unavailable":
                        "\nCapacity "+Num(v.Cap)+"   "+ShiftLabel(r,m)+"\nUtilization "+v.Util+"\nBefore IUT · "+Balance(v.Cap-v.Need)+"\n"+plans[m].Direction(r)+"\nNet · "+Balance(gap));
                    string display=Num(v.Need);
                    var tile=new Button{ToolTip=text,Content=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Label(display,13,Tone(gap,v.Cap),true)},
                        Background=Ink(Shade(gap,v.Cap)),Padding=new Thickness(1),Margin=new Thickness(2)};
                    if(tab==3&&line==ruleLine&&m==ruleMonth)ruleCell=tile;
                    AutomationProperties.SetName(tile,text);
                    tile.Click+=delegate{OpenLine(line,m);};
                    Grid.SetRow(tile,r+1);Grid.SetColumn(tile,j+1);grid.Children.Add(tile);
                }
            }
            panel.Children.Add(grid);
        }
    }
}
