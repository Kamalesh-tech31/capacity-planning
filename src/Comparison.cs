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
    sealed class ComparedPlan {
        public readonly string Id,Kind,File,When;
        public readonly int[][] Data;
        public ComparedPlan(XElement entry){
            Id=(string)entry.Attribute("id");Kind=SavedKind(entry);
            When=(string)entry.Attribute("when");File=(string)entry.Attribute("demand");Data=Rows(entry);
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
            else{ClearComparison();Draw();}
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
        edit.Content="Edit plans ("+comparisons.Count+")";
    }
    void ChooseComparisons(){
        try{
            var available=CompareOptions();
            if(available.Count==0){
                var empty=new StackPanel();
                empty.Children.Add(Label("Add a second plan",20,Navy,true));
                empty.Children.Add(Label("You’re viewing "+PlanTitle(activeKind)+". Import a different category or MPB split to compare. Older files without a category stay in Revision History.",14,Muted));
                if(Dialog("Compare plans",empty,"Import demand"))Pick();
                return;
            }
            var chosen=comparisons.Where(c=>available.Any(a=>a.Id==c.Id)).ToList();
            var panel=ComparisonPicker(available,chosen);
            if(!Dialog("Compare plans",panel,"Apply selection"))return;
            comparisons.Clear();comparisons.AddRange(chosen);
            Draw();
        }catch(Exception e){Notice("Cannot compare these plans. "+e.Message);Viewport.ScrollToTop();}
        finally{UpdateComparisonControls();}
    }
    StackPanel ComparisonPicker(List<ComparedPlan> available,List<ComparedPlan> chosen){
        var panel=new StackPanel();
        var heading=new StackPanel();
        heading.Children.Add(Label("Baseline   ·   "+PlanTitle(activeKind),17,Navy,true));
        heading.Children.Add(Label(scenarioDemand??demandName,14,Muted));
        panel.Children.Add(Tile(heading,"#EAF3FF",14));
        var count=Label("",14,Ocean,true);count.Margin=new Thickness(4,16,0,8);panel.Children.Add(count);
        var list=new StackPanel();
        var boxes=new List<CheckBox>();
        Action sync=()=>{
            count.Text="Saved imports on this PC   ·   "+chosen.Count+" of "+ComparisonLimit+" selected";
            foreach(var box in boxes){
                var option=(ComparedPlan)box.Tag;
                int n=chosen.FindIndex(x=>x.Id==option.Id);
                box.IsEnabled=n>=0||chosen.Count<ComparisonLimit;
                box.IsChecked=n>=0;
                var tile=(Border)box.Parent;
                tile.Background=Ink(n<0?"White":"#EDF6FF");
                tile.BorderBrush=Ink(n<0?Divider:"#75AEDE");
                ((TextBlock)((StackPanel)box.Content).Children[0]).Text=PlanTitle(option.Kind)+(n<0?"":"     ·     Bar "+(n+2));
                AutomationProperties.SetItemStatus(box,n<0?"Not selected":"Bar "+(n+2));
            }
        };
        foreach(var item in available){
            var body=new StackPanel{Margin=new Thickness(10,2,0,2),MaxWidth=Math.Max(120,Math.Min(458,(ActualWidth>0?ActualWidth:Width)-154))};
            body.Children.Add(Label(PlanTitle(item.Kind),15,Navy,true));
            body.Children.Add(Label(item.File,14,Navy));
            body.Children.Add(Label("Imported "+item.When+"   ·   "+PeriodRule(item.Kind),13,Muted));
            var box=new CheckBox{Style=(Style)root.Resources[typeof(CheckBox)],Tag=item,Content=body,VerticalContentAlignment=VerticalAlignment.Center};
            AutomationProperties.SetName(box,PlanTitle(item.Kind)+" "+item.File+" "+item.When);
            box.Click+=delegate{SelectComparison(chosen,item,box.IsChecked==true);sync();};
            boxes.Add(box);list.Children.Add(Tile(box,"White"));
        }
        sync();
        panel.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            MaxHeight=Math.Min(350,SystemParameters.WorkArea.Height*.42)});
        var note=Label("The baseline appears first. Select plans in bar order. All use the current capacity and shifts.",13,Muted);
        note.Margin=new Thickness(4,10,4,0);panel.Children.Add(note);
        return panel;
    }


    sealed class ChartSeries {
        public string Kind;
        public PointValue[] Values;
        public string[] Names;
        public decimal[][] Mix;
    }
    // Each series uses its own split, the same filter and the visible capacity schedule.
    ChartSeries GroupSeries(string kind,int[][] rows,MonthPlan[] plans,int[][] adjusted,bool baselineSeries){
        var groups=matches.GroupBy(SegmentName).ToArray();
        var names=groups.Select(g=>g.Key).ToArray();
        var series=groups.Select(g=>plans.Select((p,j)=>PointValue.Sum(g.Select(k=>
            SeriesPoint(rows[j],p,k,adjusted[j],baselineSeries?siteWeights[j]:null)).ToArray())).ToArray()).ToArray();
        var year=Enumerable.Range(0,12).Select(i=>PointValue.Sum(series.Select(line=>line[i]).ToArray())).ToArray();
        var mix=series.Select(line=>line.Select(point=>point.Need).ToArray()).ToArray();
        if(processBox.SelectedIndex==1&&familyBox.SelectedIndex>0&&lineBox.SelectedIndex==0&&engines[FocusKey].Contains(",")){
            names=engines[FocusKey].Split(',');
            mix=names.Select((name,model)=>plans.Select((p,j)=>matches.Sum(k=>AssemblyNeed(k,adjusted[j],p,model))).ToArray()).ToArray();
        }
        return new ChartSeries{Kind=kind,Values=year,Names=names,Mix=mix};
    }
    ChartSeries CompareSeries(ComparedPlan item,int[][] current){
        var rows=CopyPlan(item.Data);
        for(int m=0;m<12;m++)foreach(int i in capacityFields)rows[m][i]=current[m][i];
        var adjusted=rows.Select((r,m)=>Scaled(r,m<ActualMonths(item.Kind)?0:growth)).ToArray();
        var plans=adjusted.Select((x,m)=>new MonthPlan(x,true,orders,shifts,m)).ToArray();
        return GroupSeries(item.Kind,rows,plans,adjusted,false);
    }
    // Keep the full-year balance separate from gaps that occur in individual months.
    static void ComparisonMetric(UniformGrid grid,string title,string value,string caption,string color){
        var stack=new StackPanel();
        stack.Children.Add(Label(title,13,Muted,true));
        var number=Label(value,21,color,true);
        number.Margin=new Thickness(0,2,0,2);
        stack.Children.Add(number);
        stack.Children.Add(Label(caption,13,Navy));
        bool first=grid.Children.Count%grid.Columns==0;
        grid.Children.Add(new Border{Child=stack,BorderBrush=Ink(Divider),BorderThickness=new Thickness(first?0:1,0,0,0),
            Padding=new Thickness(first?0:16,0,8,0),Margin=new Thickness(0,6,0,6)});
    }
    static string GapTone(decimal change){return change>0?Scarlet:change<0?Forest:Navy;}
    void CompareFindings(ChartSeries[] sets,double width){
        var panel=Ui<StackPanel>("CompareInsights");
        panel.Children.Add(Label("FY27 comparison",21,Navy,true));
        var scope=Label(Scope+"   /   "+UnitsText+"   ·   All 12 months   ·   Changes vs "+PlanTitle(sets[0].Kind),14,Muted);
        scope.Margin=new Thickness(0,4,0,12);panel.Children.Add(scope);
        var totals=sets.Select(s=>PointValue.Sum(s.Values)).ToArray();
        var gaps=sets.Select(s=>s.Values.Sum(v=>v.Short)).ToArray();
        var peaks=sets.Select(s=>Enumerable.Range(0,12).OrderByDescending(m=>s.Values[m].Short).First()).ToArray();
        var headers=new[]{"Plan","FY demand","INC/DEC","FY balance","Short months","Monthly gaps","Largest gap","IUT engines"};
        bool hasIut=totals.Any(v=>v.Sent>0);
        int count=hasIut?8:7;
        bool compactTable=width<count*116;
        if(!compactTable){
            var header=new UniformGrid{Columns=count};
            for(int i=0;i<count;i++){
                var text=Label(headers[i],13,Muted,true);
                if(i>0)text.TextAlignment=TextAlignment.Right;
                header.Children.Add(text);
            }
            panel.Children.Add(new Border{Child=header,Padding=new Thickness(14,9,14,9),
                Background=Ink("#EFF5FC"),CornerRadius=new CornerRadius(7,7,0,0)});
        }
        for(int j=0;j<sets.Length;j++){
            var v=totals[j];var values=sets[j].Values;
            int peak=peaks[j];
            string[] cells={PlanTitle(sets[j].Kind),Num(v.Need),j==0?"Baseline":Signed(v.Need-totals[0].Need),
                Signed(v.Surplus-v.Short),values.Count(x=>x.Short>0)+" / 12",Num(gaps[j]),
                gaps[j]==0?"None":months[peak].Substring(0,3)+"   "+Num(values[peak].Short),Num(v.Sent)};
            var row=new UniformGrid{Columns=compactTable?(width<420?2:4):count};
            for(int i=0;i<count;i++){
                var block=new StackPanel{Margin=new Thickness(0,compactTable?5:0,compactTable?6:0,compactTable?5:0)};
                if(compactTable)block.Children.Add(Label(headers[i],12,Muted));
                string tone=i==3?(v.Short>0?Scarlet:Forest):i==5&&gaps[j]>0?Scarlet:i==0?Ocean:Navy;
                var value=Label(cells[i],14,j==0&&i==2?Muted:tone,true);
                if(!compactTable&&i>0)value.TextAlignment=TextAlignment.Right;
                block.Children.Add(value);
                row.Children.Add(block);
            }
            panel.Children.Add(new Border{Child=row,Background=Ink(j==0?"#F7FAFE":"White"),
                BorderBrush=Ink(Divider),BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(14,11,14,11)});
        }
        var note=Label("FY balance offsets shortages with spare capacity. Monthly gaps count every shortage in full.",13,Muted);
        note.Margin=new Thickness(0,8,0,14);panel.Children.Add(note);
        int commonStart=sets.Max(s=>ActualMonths(s.Kind));
        var cards=new StackPanel{Margin=new Thickness(-4,0,-4,0)};
        panel.Children.Add(cards);
        for(int j=1;j<sets.Length;j++){
            var series=sets[j];var basis=sets[0];
            var detail=new StackPanel();
            decimal change=totals[j].Need-totals[0].Need,gapChange=gaps[j]-gaps[0];
            string percent=totals[0].Need>0?" ("+(change/totals[0].Need).ToString("+0.0%;-0.0%;0%")+")":"";
            var title=Label(PlanTitle(series.Kind)+" vs "+PlanTitle(basis.Kind),16,Ocean,true);
            title.Margin=new Thickness(0,0,0,5);
            detail.Children.Add(title);
            int biggest=Enumerable.Range(0,12).OrderByDescending(m=>Math.Abs(series.Values[m].Need-basis.Values[m].Need)).First();
            decimal swing=series.Values[biggest].Need-basis.Values[biggest].Need;
            string driver="";
            if(series.Names.Length>1){
                var shifts=series.Mix.Select((a,k)=>a.Sum()-basis.Mix[k].Sum()).ToArray();
                int kMax=Enumerable.Range(0,shifts.Length).OrderByDescending(k=>Math.Abs(shifts[k])).First();
                if(shifts[kMax]!=0)driver="Largest annual driver   "+series.Names[kMax]+"  "+Signed(shifts[kMax]);
            }
            // Compare only like-for-like projections when recommending the next month to review.
            var future=Enumerable.Range(commonStart,12-commonStart).ToArray();
            int peak=future.OrderByDescending(m=>series.Values[m].Short).First();
            var futureGap=future.Sum(m=>series.Values[m].Short);
            var baseGap=future.Sum(m=>basis.Values[m].Short);
            var metrics=new UniformGrid{Columns=width>=840?4:width>=440?2:1};
            detail.Children.Add(metrics);
            ComparisonMetric(metrics,"FY demand INC/DEC",Signed(change)+percent,
                Num(totals[0].Need)+" → "+Num(totals[j].Need),Navy);
            ComparisonMetric(metrics,"Monthly gaps · full year",Signed(gapChange),
                Num(gaps[0])+" → "+Num(gaps[j]),GapTone(gapChange));
            ComparisonMetric(metrics,"Forecast gaps · "+months[commonStart].Substring(0,3)+"–Mar",Signed(futureGap-baseGap),
                Num(baseGap)+" → "+Num(futureGap),GapTone(futureGap-baseGap));
            ComparisonMetric(metrics,"Peak forecast shortfall",Num(series.Values[peak].Short),
                futureGap>0?"Review "+months[peak]+" first":"All forecast demand covered",futureGap>0?Scarlet:Forest);
            var notes=new WrapPanel();
            string shift=swing==0?"Monthly demand is unchanged":"Largest demand swing   "+months[biggest]+"  "+Signed(swing);
            foreach(string text in new[]{driver,shift}){
                if(text=="")continue;
                var line=Label(text,14,Navy,true);
                line.Margin=new Thickness(0,4,28,4);
                notes.Children.Add(line);
            }
            detail.Children.Add(new Border{Child=notes,BorderBrush=Ink(Divider),BorderThickness=new Thickness(0,1,0,0),
                Margin=new Thickness(0,8,0,0),Padding=new Thickness(0,5,0,0)});
            if(!AnnualView){
                int m=period.SelectedIndex;
                var selected=Label(months[m]+"   ·   Demand INC/DEC  "+Signed(series.Values[m].Need-basis.Values[m].Need)+
                    "   ·   Shortfall  "+Num(basis.Values[m].Short)+" → "+Num(series.Values[m].Short),14,Muted);
                selected.Margin=new Thickness(0,3,0,0);detail.Children.Add(selected);
            }
            cards.Children.Add(Tile(detail,"#F5F9FF",14));
        }
    }
    static Border CapacityRule(decimal capacity,decimal top,double height){
        return new Border{Tag="CapacityRule",Height=3,Background=Ink(Purple),IsHitTestVisible=false,
            VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,BarHead+height*(1-(double)(capacity/top))-1.5,0,0)};
    }
    void RenderComparison(ChartSeries first,int[][] rows){
        var host=Ui<StackPanel>("ComparisonPanel");host.Children.Clear();
        bool show=comparisons.Count>0;
        Ui<Grid>("Plot").Visibility=show?Visibility.Collapsed:Visibility.Visible;
        Ui<Border>("RingCard").Visibility=Ui<StackPanel>("OverviewAdvice").Visibility=Txt("Insight").Visibility=show?Visibility.Collapsed:Visibility.Visible;
        Grid.SetColumnSpan(Ui<Border>("PlotCard"),show?2:1);
        Ui<Border>("CompareSummary").Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Ui<StackPanel>("CompareInsights").Children.Clear();
        SizeChart();
        if(!show)return;
        Txt("Hint").Text=PlanTitle(activeKind)+" baseline   /   "+Txt("Hint").Text;
        Txt("TableTitle").Text=PlanTitle(activeKind)+"   ·   "+Txt("TableTitle").Text;
        var sets=new[]{first}.Concat(comparisons.Select(c=>CompareSeries(c,rows))).ToArray();
        var points=sets.Select(s=>AnnualView?new[]{PointValue.Sum(s.Values)}:s.Values).ToArray();
        var all=points.SelectMany(s=>s).ToArray();
        var colors=first.Names.Length==1?new[]{barColors[0]}:first.Names.Select(EngineColor).ToArray();
        Legend(all,first.Names,colors);
        decimal top=ChartCeiling(all.Max(v=>Math.Max(v.Need,v.Cap)));
        var eligible=AnnualView||!matches.Any(k=>k!=11&&k!=12&&k!=14)?null:rows.Select(r=>matches.Where(k=>!FixedLimit(r,k)).ToArray()).ToArray();
        double available=Ui<StackPanel>("Page").ActualWidth-46;
        CompareFindings(sets,available);
        var order=new WrapPanel{Margin=new Thickness(0,12,0,12)};
        host.Children.Add(order);
        var direction=Label("Bar order",13,Muted,true);direction.Margin=new Thickness(0,0,12,0);order.Children.Add(direction);
        for(int j=0;j<sets.Length;j++){
            var name=Label((j+1)+"   "+PlanTitle(sets[j].Kind)+(j==0?"   ·   Baseline":""),13,j==0?"White":Navy,true);
            var badge=new Border{Background=Ink(j==0?Ocean:"#E6F1FD"),Child=name,CornerRadius=new CornerRadius(6),
                Padding=new Thickness(10,5,10,5),Margin=new Thickness(0,2,8,2),ToolTip=j==0?scenarioDemand??demandName:comparisons[j-1].File};
            order.Children.Add(badge);
        }
        int columns=AnnualView?1:available>=690?12:available>=390?6:3;
        double h=AnnualView?218:columns==12?218:154;
        double axisWidth=available<390?65:82;
        double cellWidth=(available-axisWidth)/columns;
        double gutter=cellWidth>=82?8:cellWidth>=56?5:3;
        double inset=AnnualView?5:Math.Max(1,Math.Min(4,(cellWidth-gutter)/sets.Length*.1));
        bool variable=all.Any(v=>v.Cap!=all[0].Cap);
        Func<string,string,bool,Viewbox> cell=(text,color,bold)=>{
            var t=Label(text,13,color,bold);
            t.TextAlignment=TextAlignment.Center;
            return new Viewbox{Child=t,Height=20,StretchDirection=StretchDirection.DownOnly};
        };
        UniformGrid strip=null;
        for(int m=0;m<points[0].Length;m++){
            int month=m;
            if(m%columns==0){
                var line=new DockPanel();
                host.Children.Add(line);
                var axis=new StackPanel{Width=axisWidth};
                line.Children.Add(axis);
                var scale=new Grid{Height=h+BarHead+32,Tag="ValueAxis"};
                axis.Children.Add(scale);
                var positions=new List<double>();
                foreach(var limit in points.SelectMany(series=>series.Skip(m).Take(columns)).Select(v=>v.Cap).Distinct()){
                    double y=BarHead+h*(1-(double)(limit/top));
                    if(positions.Any(pos=>Math.Abs(pos-y)<18))continue;
                    positions.Add(y);
                    var tag=Label(Num(limit),12,"White",true);
                    tag.TextAlignment=TextAlignment.Center;
                    scale.Children.Add(new Border{Child=tag,Background=Ink(Purple),CornerRadius=new CornerRadius(4),
                        Margin=new Thickness(0,y-9,4,0),VerticalAlignment=VerticalAlignment.Top,Height=18,Tag="CapacityLabel"});
                }
                for(int tick=0;tick<=4;tick++){
                    double y=BarHead+h*tick/4;
                    if(positions.Any(pos=>Math.Abs(pos-y)<18))continue;
                    var value=Label(Num(top*(4-tick)/4),12,Muted);
                    value.TextAlignment=TextAlignment.Right;
                    value.VerticalAlignment=VerticalAlignment.Top;
                    value.Margin=new Thickness(0,y-8,6,0);scale.Children.Add(value);
                }
                if(AnnualView){
                    axis.Children.Add(cell("Demand",Navy,true));
                    axis.Children.Add(cell("INC/DEC",Muted,true));
                }else{
                    var skewTitle=Label("Monthly Skew",12,Navy,true);
                    skewTitle.FontWeight=FontWeights.Bold;
                    skewTitle.Margin=new Thickness(0,-14,6,0);
                    skewTitle.Height=34;
                    axis.Children.Add(skewTitle);
                    if(eligible!=null)axis.Children.Add(new Border{Height=38});
                    for(int j=0;j<sets.Length;j++)
                        axis.Children.Add(cell(sets[j].Kind,j==0?Ocean:Navy,true));
                    for(int j=1;j<sets.Length;j++){
                        var title=cell(sets.Length==2?"INC/DEC":"INC/DEC "+sets[j].Kind,Muted,true);
                        title.ToolTip=PlanTitle(sets[j].Kind)+" minus "+PlanTitle(first.Kind);
                        axis.Children.Add(title);
                    }
                }
                if(variable)axis.Children.Add(cell("Capacity",Purple,true));
                strip=new UniformGrid{Rows=1,Columns=columns};
                var layer=new Grid();
                layer.Children.Add(strip);
                line.Children.Add(layer);
                var spans=new Grid{IsHitTestVisible=false};
                layer.Children.Add(spans);
                for(int c=0;c<columns;c++)spans.ColumnDefinitions.Add(new ColumnDefinition());
                for(int start=m;start<m+columns;){
                    decimal cap=points[0][start].Cap;
                    int end=start;
                    while(end<m+columns&&points.All(series=>series[end].Cap==cap))end++;
                    if(end==start){start++;continue;}
                    var marker=CapacityRule(cap,top,h);
                    Grid.SetColumn(marker,start-m);Grid.SetColumnSpan(marker,end-start);
                    spans.Children.Add(marker);start=end;
                }
            }
            bool selected=!AnnualView&&m==period.SelectedIndex;
            var group=new StackPanel{Margin=new Thickness(0,0,0,6)};
            strip.Children.Add(group);
            var body=new StackPanel();
            group.Children.Add(new Border{Child=body,Background=Ink(selected?"#DDEDF3":"Transparent"),CornerRadius=new CornerRadius(7)});
            var graph=new Grid{Height=h+BarHead,Tag="Graph"};
            body.Children.Add(graph);
            if(!selected)for(int tick=0;tick<=4;tick++)
                graph.Children.Add(new Border{Height=1,Margin=new Thickness(0,Math.Min(h+BarHead-1,BarHead+h*tick/4),0,0),
                    VerticalAlignment=VerticalAlignment.Top,Background=Ink(GridInk),IsHitTestVisible=false});
            var cluster=new UniformGrid{Rows=1,Margin=new Thickness(gutter/2,0,gutter/2,0)};
            graph.Children.Add(cluster);
            var titles=new UniformGrid{Rows=1,Height=32};
            body.Children.Add(titles);
            var demands=new UniformGrid{Rows=1};
            var differences=new UniformGrid{Rows=1};
            var skews=new UniformGrid{Rows=1,Height=20,Margin=cluster.Margin,Tag="MonthlySkew"};
            if(AnnualView){
                group.Children.Add(demands);group.Children.Add(differences);
            }else{
                var monthTitle=new Button{Content=months[m].Substring(0,3),MinHeight=0,Background=Brushes.Transparent,
                    Foreground=Ink(selected?Ocean:Navy),Padding=new Thickness(0),FontSize=14,FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal};
                monthTitle.Click+=delegate{period.SelectedIndex=month;};
                titles.Children.Add(monthTitle);
                body.Children.Add(skews);
                if(eligible!=null)group.Children.Add(MonthSwitch(m,eligible[m]));
            }
            bool shared=points.All(series=>series[m].Cap==points[0][m].Cap);
            for(int j=0;j<sets.Length;j++){
                var s=sets[j];var v=points[j][m];
                var mix=s.Mix.Select(values=>AnnualView?values.Sum():values[m]).ToArray();
                var slot=DemandBar(v,mix,colors,h,top,inset,FocusKey==14);
                cluster.Children.Add(slot);
                string info=PlanTitle(s.Kind)+"   ·   "+(AnnualView?PeriodRule(s.Kind):m<ActualMonths(s.Kind)?"Actual":"Projection")+
                    "\nDemand "+Num(v.Need)+"   /   Capacity "+Num(v.Cap)+"   "+UnitsText+"\n"+v.Status+"   /   IUT "+Num(v.Sent)+" engines";
                if(s.Names.Length>1)for(int i=0;i<s.Names.Length;i++)info+="\n"+s.Names[i]+"   "+Num(mix[i]);
                if(!shared)slot.Children.Add(CapacityRule(v.Cap,top,h));
                if(!AnnualView){
                    decimal skew=Skew(v.Need,s.Values.Sum(t=>t.Need));
                    var skewLabel=cell(skew.ToString("0")+"%",skew<0?Scarlet:skew>0?Forest:Muted,true);
                    skewLabel.ToolTip=PlanTitle(s.Kind)+"   ·   Monthly Skew   "+skew.ToString("0")+"%";
                    skews.Children.Add(skewLabel);
                }
                slot.ToolTip=info;AutomationProperties.SetName(slot,info);
                if(!AnnualView)slot.MouseLeftButtonUp+=delegate{period.SelectedIndex=month;};
                else{
                    titles.Children.Add(cell(PlanTitle(s.Kind),Navy,true));
                    demands.Children.Add(cell(Num(v.Need),j==0?Ocean:Navy,true));
                    differences.Children.Add(cell(j==0?"Baseline":Signed(v.Need-points[0][m].Need),Muted,true));
                }
            }
            if(!AnnualView){
                for(int j=0;j<sets.Length;j++){
                    var v=points[j][m];
                    var number=cell(Num(v.Need),j==0?Ocean:Navy,true);
                    number.ToolTip=PlanTitle(sets[j].Kind)+"   ·   "+v.Status+"   /   Capacity "+Num(v.Cap);
                    group.Children.Add(number);
                }
                for(int j=1;j<sets.Length;j++){
                    decimal change=points[j][m].Need-points[0][m].Need;
                    group.Children.Add(cell(Signed(change),Muted,false));
                }
            }
            if(variable)group.Children.Add(cell(points.All(series=>series[m].Cap==points[0][m].Cap)?Num(points[0][m].Cap):"Varies",Purple,true));

        }
    }
}
