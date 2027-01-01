using System;
using System.Linq;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;

public partial class Planner {
    static readonly string[] resources={"A6 machining · SPU","H6 2V machining","H6 4V machining","H North · PNR","H South · H1 + Ennore","A North · PNR","A South · Ennore","P15 machining","P15 assembly","ZD30 machining","ZD30 assembly","H4 BOF","A4 BOF","PSB assembly · H1"};
    struct Load {
        public readonly decimal demand,capacity;
        public decimal Gap {get{return capacity-demand;}}
        public Load(decimal d,decimal c){demand=d;capacity=c;}
        public string Use {get{return capacity==0?"—":(demand/capacity).ToString("0.#%");}}
        public string Status {get{return Gap==0?"At capacity":(Gap<0?"Shortfall ":"Surplus ")+Num(Math.Abs(Gap));}}
    }
    static string Num(decimal n){return n.ToString("#,##0.##");}
    const string Blue=Ocean,Red="#D54F51",Mint="#46AD74";
    bool AnnualView {get{return tab==0&&viewBox!=null&&viewBox.SelectedIndex==1;}}
    const string FiscalYear="FY 2026–27";
    void Metric(string caption,string value,string color){
        var group=Ui<UniformGrid>("Metrics");
        string fill=group.Children.Count==(AnnualView?3:5)?(color==Forest?"#DAF5E8":"#FFE1E1"):color==Green?"#E3F4EC":group.Children.Count<2?"#E3EDFD":"#E1F1FC";
        var body=Figure(caption,value,"",color,compact||value.Length>8?19:23);
        ((TextBlock)body.Children[0]).FontSize=13;
        if(AnnualView||Combined){group.Children.Add(Tile(body,fill,9));return;}
        int metric=group.Children.Count;
        var action=CalculationButton(FocusKey,metric,caption);
        metricButtons[metric]=action;
        body.Children.Add(action);
        group.Children.Add(Tile(body,fill,9));
    }
    void ShowPlan(MonthPlan[] year,int m,int key,int[] raw){
        bool h=key==3||key==4;
        var transfer=Ui<Border>("TransferCard");var other=Ui<Border>("LineCard");
        transfer.Visibility=h?Visibility.Visible:Visibility.Collapsed;
        other.Visibility=h?Visibility.Collapsed:Visibility.Visible;
        RenderInference(h?transfer:other,raw,year[m],key);
    }
    string SegmentName(int k){
        if(lineBox.SelectedIndex>0)return (string)lineBox.SelectedItem;
        if(familyBox.SelectedIndex==0||processBox.SelectedIndex==1)return family[k];
        return k==14?"H2":engines[k];
    }
    static string EngineColor(string name){
        switch(name){
            case "H":return "#226DB6";
            case "A":return "#A3D4FA";
            case "P15":return "#5DAAF0";
            case "ZD30":return "#103D71";
            case "PSB":return "#368BD7";
            case "H2":return "#1C5C99";
            case "H4":return "#87C6F4";
            case "H6 2V":return "#2985C4";
            case "H6 4V":return "#174579";
            case "A4":return "#87C6F4";
            case "A6":return "#226DB6";
            default:return barColors[0];
        }
    }
    string OverviewShift(int k,int m){
        if(SingleSite)return "Before regional transfers";
        if(Combined)return ModelSlice?"Shared line capacity":"";
        if(k==14&&ParseRow(edits[m])[29]<0)return "All met · capacity assumed equal to demand";
        return ShiftLabel(k,m);
    }
    void Draw(){
        if(detail!=null)detail.IsOpen=false;
        if(source==null||invalid>=0||tab==1||tab==2||tab>=4||edits[11]==null)return;
        int m=period.SelectedIndex,key=resourceBox.SelectedIndex;
        if(key<0||m<0)return;
        var rows=edits.Select(ParseRow).ToArray();
        var plans=rows.Select(Plan).ToArray();
        if(tab==3){Heatmap(plans,rows);return;}
        key=FocusKey;
        var current=plans[m];
        var first=GroupSeries(activeKind,rows,plans,rows.Select(Adjusted).ToArray(),true);
        var year=first.Values;
        var v=AnnualView?PointValue.Sum(year):year[m];string when=AnnualView?FiscalYear:months[m];
        if(!AnnualView){
            if(!Combined)ShowPlan(plans,m,key,rows[m]);
            else{
                Ui<Border>("TransferCard").Visibility=Visibility.Collapsed;
                var host=Ui<Border>("LineCard");host.Visibility=Visibility.Visible;
                var body=AdvicePanel(host,"Capacity analysis outcome",Scope+"   /   "+when+"   /   "+UnitsText);
                Outcome(body,v,OverviewShift(key,m),"");
                if(matches.Contains(14)&&rows[m][29]<0)body.Children.Add(Label("H2 · All met · capacity assumed equal to demand",14,"#83EDCA",true));
            }
        }
        var metrics=Ui<UniformGrid>("Metrics");metrics.Children.Clear();
        double width=Ui<StackPanel>("Page").ActualWidth;
        metrics.Columns=width>910?(AnnualView?5:6):width>505?3:2;
        if(AnnualView){
            var amounts=AnnualAmounts(v);
            string[] tones={Dark,Dark,Blue,v.Short>0?Scarlet:Forest,Green};
            for(int i=0;i<annualLabels.Length;i++)Metric(annualLabels[i],Num(amounts[i]),tones[i]);
        }else{
            Metric(Combined?"Demand":"Original demand",Num(Combined?v.Need:v.Original),Dark);Metric("Capacity",Num(v.Cap),Dark);
            Metric("Serviced demand",Num(v.Cover),Blue);Metric("Utilization",v.Util,Dark);
            Metric("Surplus",Num(v.Surplus),Green);Metric("Shortfall",Num(v.Short),v.Short>0?Scarlet:Forest);
        }
        Txt("Hint").Text=Scope+"   /   "+when+"   /   "+UnitsText+(AnnualView?"   /   12 months":OverviewShift(key,m)==""?"":"   /   "+OverviewShift(key,m))+"   /   "+ScenarioTitle;
        Txt("Insight").Text=when+"   ·   "+(AnnualView?"Utilization "+v.Util+"   /   Shortfall "+Num(v.Short)+"   /   Surplus "+Num(v.Surplus):key==14&&v.Short==0?"All met":v.Status)+"     /     "+year.Count(x=>x.Short>0)+(AnnualView?" of 12 months with a shortfall":" of 12 months with shortfalls")+
            (v.Sent>0?"    ·    IUT volume   "+Num(v.Sent):"");
        Txt("Insight").Foreground=Ink(v.Short>0?Scarlet:Forest);
        Ring(v,when,Combined?-1:key);
        if(AnnualView){
            AnnualChart(year,v,key,plans,rows);
            var totals=resources.Select((name,i)=>new Load(plans.Sum(p=>p.Lines[i].demand),plans.Sum(p=>p.Lines[i].capacity))).ToArray();
            Table(totals,Combined?-1:key,m,plans);
        }else{
            Chart(year,m,key,rows,first.Names,first.Mix);
            Table(current.Lines,Combined?-1:key,m);
        }
        RenderComparison(first,rows);
    }
    static readonly string[] annualLabels={"Demand","Capacity","Serviced demand","Shortfall","Surplus"};
    static decimal[] AnnualAmounts(PointValue v){return new[]{v.Need,v.Cap,v.Cover,v.Short,v.Surplus};}
    const string AxisInk="#829AB4",GridInk="#D9E2EB";
    static decimal ChartCeiling(decimal peak){
        decimal max=Math.Max(1,peak);
        decimal step=(decimal)Math.Pow(10,Math.Floor(Math.Log10((double)max/4)));
        decimal unit=new[]{1m,1.5m,2m,2.5m,3m,4m,5m,6m,8m,10m}.First(n=>n*step*4>=max)*step;
        return unit*4;
    }
    void AnnualChart(PointValue[] year,PointValue total,int key,MonthPlan[] plans,int[][] rows){
        ShiftActions(key,rows);
        Ui<WrapPanel>("Legend").Children.Clear();
        var plot=Ui<Grid>("Plot");plot.Children.Clear();plot.ColumnDefinitions.Clear();plot.RowDefinitions.Clear();
        var bars=new StackPanel{Margin=new Thickness(0,8,0,14)};
        plot.Children.Add(bars);
        var values=AnnualAmounts(total);
        decimal scale=ChartCeiling(values.Max());
        var names=annualLabels;
        var colors=new[]{Navy,Purple,Ocean,total.Short>0?Scarlet:Forest,Forest};
        for(int i=0;i<values.Length;i++){
            bars.Children.Add(Strong(names[i]+"   "+Num(values[i]),14,colors[i]));
            var track=new Grid{Height=12,Background=Ink("#E9EFF6"),Margin=new Thickness(0,4,0,10)};
            foreach(decimal n in new[]{values[i],scale-values[i]})track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength((double)n,GridUnitType.Star)});
            track.Children.Add(new Border{Background=Ink(colors[i])});bars.Children.Add(track);
        }
        var ticks=new Grid{Height=26,Margin=new Thickness(0,0,0,3)};
        ticks.Children.Add(new Border{Height=1,VerticalAlignment=VerticalAlignment.Top,Background=Ink(AxisInk)});
        for(int i=0;i<4;i++)ticks.ColumnDefinitions.Add(new ColumnDefinition());
        for(int i=0;i<=4;i++){
            var tick=new Border{Width=1,Height=5,Background=Ink(AxisInk),VerticalAlignment=VerticalAlignment.Top,
                HorizontalAlignment=i==4?HorizontalAlignment.Right:HorizontalAlignment.Left};
            Grid.SetColumn(tick,Math.Min(i,3));ticks.Children.Add(tick);
            var mark=new Viewbox{Child=Label(Num(scale*i/4),12,Muted,true),StretchDirection=StretchDirection.DownOnly,
                Height=18,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=i==0?HorizontalAlignment.Left:i==4?HorizontalAlignment.Right:HorizontalAlignment.Center};
            Grid.SetColumn(mark,Math.Max(0,i-1));Grid.SetColumnSpan(mark,i==0||i==4?1:2);ticks.Children.Add(mark);
        }
        bars.Children.Add(ticks);
        Ui<Border>("TransferCard").Visibility=Visibility.Collapsed;
        var host=Ui<Border>("LineCard");host.Visibility=Visibility.Visible;
        var body=AdvicePanel(host,"Capacity analysis outcome",Scope+"   /   "+FiscalYear+"   /   "+UnitsText);
        AdviceNumbers(body,names,values.Select(Num).ToArray(),new string[]{null,null,null,total.Short>0?"#FFAAA1":"#83EDCA","#83EDCA"});
        Outcome(body,total,String.Join(", ",Enumerable.Range(0,12).Select(i=>OverviewShift(key,i)).Distinct()),!Combined&&key>=3&&key<=6?total.Sent==0?"No IUT required":
            "IUT · South → North "+Num(year.Sum(v=>Math.Max(0,v.Flow)))+"   /   North → South "+Num(year.Sum(v=>Math.Max(0,-v.Flow)))+" engines":"");
        var peak=year.Max(t=>t.Short);
        string amount=Num(peak)+" "+UnitsText;
        string action=Combined?"Increase capacity by "+amount:processes[1].Contains(key)?"Procure "+amount+" from North or South":key==3?"Enhance PNR Capacity by "+amount:key==4?"Enhance H1 and Ennore capacity by "+amount:processes[2].Contains(key)?"Request "+amount+" of additional supplier capacity":"Enhance line capacity by "+amount;
        body.Children.Add(Label(peak==0?"Demand is covered in all 12 months.":action+" in "+months[Array.FindIndex(year,t=>t.Short==peak)]+" to cover the peak shortfall.",15,"White",true));
        body.Children.Add(Label("April to March totals include each month’s shifts and transfers. Annual balance nets all months. Utilization = annual demand ÷ annual capacity.",14,"#D6E7F7"));
        var detailRows=new StackPanel();
        for(int i=0;i<year.Length;i++){
            int month=i;var v=year[i];
            var link=new Button{Content=Label(months[i]+(matches.Contains(14)&&rows[i][29]<0?"   ·   H2 All met":"")+"   ·   Demand "+Num(v.Need)+"   /   Capacity "+Num(v.Cap)+"   /   Serviced demand "+Num(v.Cover)+"   /   Shortfall "+Num(v.Short)+"   /   Surplus "+Num(v.Surplus)+(!Combined&&key>=3&&key<=6?"   /   "+DirectionText(v.Flow):""),14,Navy),HorizontalContentAlignment=HorizontalAlignment.Left,Background=Ink("White"),Margin=new Thickness(0,2,0,0)};
            link.Click+=delegate{period.SelectedIndex=month;viewBox.SelectedIndex=0;};detailRows.Children.Add(link);
        }
        body.Children.Add(new Expander{Header="View calculation · 12 monthly results",Foreground=Ink("White"),Content=detailRows,Margin=new Thickness(0,10,0,0)});
    }
    static string CoverageText(PointValue v){return v.Need==0?"—":(v.Cover/v.Need).ToString("0.#%");}
    void Ring(PointValue v,string when,int key){
        decimal transfer=Math.Min(v.Cover,Math.Max(0,v.Support));
        var amounts=new[]{v.Cover-transfer,transfer,v.Short};
        string[] labels={key==3?"PNR production":AnnualView?"Serviced demand":"Covered","Incoming IUT",AnnualView?"Shortfall":"Shortfall"};
        string[] colors={Blue,Amber,Red};
        Txt("RingTitle").Text="Demand coverage";
        Txt("RingCaption").Text=when+"   ·   "+Num(v.Need)+" "+UnitsText;
        Txt("Covered").Text=CoverageText(v);
        var ring=Ui<Canvas>("Donut");ring.Children.Clear();
        ring.Children.Add(new Ellipse{Width=154,Height=154,StrokeThickness=20,Stroke=Ink("#EDF2F5")});
        var legend=Ui<StackPanel>("Shares");legend.Children.Clear();
        Txt("RingLabel").Text="covered";
        double start=0;
        for(int i=0;i<3;i++){
            if(i==1&&transfer==0)continue;
            double part=v.Need==0?0:(double)(amounts[i]/v.Need);
            if(part>0){
                double pad=Math.Min(.003,part/5);
                var fig=new PathFigure{StartPoint=OnRing(start+pad),IsFilled=false};
                fig.Segments.Add(new ArcSegment(OnRing(start+part-pad),new Size(66,66),0,part-2*pad>.5,SweepDirection.Clockwise,true));
                ring.Children.Add(new Path{Stroke=Ink(colors[i]),StrokeThickness=20,Data=new PathGeometry(new[]{fig}),ToolTip=labels[i]+"   "+Num(amounts[i])});start+=part;
            }
            var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
            row.Children.Add(new Ellipse{Width=10,Height=10,Fill=Ink(colors[i]),Margin=new Thickness(0,0,9,0)});
            row.Children.Add(Label(labels[i],14,Muted));
            var count=Label(Num(amounts[i]),15,Dark,true);count.TextAlignment=TextAlignment.Right;row.Children.Add(count);legend.Children.Add(row);
        }
    }
    const string Amber="#EEA92D",BarGreen="#71A881";
    static readonly string[] barColors={"#2985C4","#49A56B","#D54F51","#F2BF32"};
    static decimal[] BarParts(PointValue v){
        // Incoming IUT is already in covered demand. Outgoing IUT uses spare capacity.
        decimal used=Math.Max(0,Math.Max(v.Need,v.Cap)-v.Short-v.Surplus);
        decimal iut=Math.Min(used,v.TransferLoad);
        return new[]{used-iut,v.Surplus,v.Short,iut};
    }
    static decimal DisplayShare(decimal local,decimal need,decimal total){
        return total==0?0:local*need/total;
    }
    void Legend(PointValue[] year,string[] names,string[] colors){
        var panel=Ui<WrapPanel>("Legend");panel.Children.Clear();
        bool fixedCap=year.All(v=>v.Cap==year[0].Cap);
        var captions=new[]{"Installed capacity"+(fixedCap?"  "+Num(year[0].Cap):"")}
            .Concat(names.Length==1?new[]{"Serviced demand"}:names).Concat(new[]{"Surplus","Shortfall","IUT"}).ToArray();
        var fills=new[]{Purple}.Concat(colors).Concat(barColors.Skip(1)).ToArray();
        for(int i=0;i<captions.Length;i++){
            if(i==captions.Length-1&&!year.Any(v=>v.TransferLoad>0))continue;
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,14,4)};
            row.Children.Add(new Border{Width=i==0?18:10,Height=i==0?3:10,Background=Ink(fills[i])});
            var label=Label(captions[i],13,Muted,true);label.Margin=new Thickness(6,0,0,0);row.Children.Add(label);panel.Children.Add(row);
        }
    }
    static Viewbox BarLabel(string text,string color,double offset){
        var label=Label(text,13,color,true);
        label.TextWrapping=TextWrapping.NoWrap;
        return new Viewbox{Child=label,Height=18,VerticalAlignment=VerticalAlignment.Bottom,
            StretchDirection=StretchDirection.DownOnly,Margin=new Thickness(1,0,1,offset)};
    }
    static Border ChartTip(string title,string info,string color){
        var body=new StackPanel();
        var heading=Label(title,15,color,true);heading.Margin=new Thickness(0,0,0,4);
        body.Children.Add(heading);body.Children.Add(Label(info,14,Navy));
        return new Border{CornerRadius=new CornerRadius(8),Background=Ink("White"),BorderBrush=Ink(Navy),
            BorderThickness=new Thickness(1),Padding=new Thickness(12),MaxWidth=335,Child=body};
    }
    Popup detail;
    const string Purple="#6845BA";
    int[][] ShiftActions(int key,int[][] rows){
        var panel=Ui<WrapPanel>("ShiftActions");panel.Children.Clear();
        bool grouped=matches.Length>1;
        var eligible=rows.Select(row=>matches.Where(k=>!FixedLimit(row,k)).ToArray()).ToArray();
        var slots=eligible.SelectMany((keys,m)=>keys.Select(k=>Slot(k,m))).ToArray();
        bool visible=matches.Any(k=>k!=11&&k!=12&&k!=14);
        ((Border)panel.Parent).Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        if(!visible)return null;
        if(!grouped&&slots.Length==0){
            panel.Children.Add(Label(ShiftLabel(key,period.SelectedIndex),13,Muted,true));return eligible;
        }
        var caption=Label("Apply to all months",13,Navy,true);
        caption.Margin=new Thickness(2,0,10,0);panel.Children.Add(caption);
        string scope=grouped?"all selected lines":resources[key];
        YearShiftButtons(panel,matches,slots,scope);
        string note=slots.Length==0?"Each selected line has only one shift limit":grouped?"Selected lines with both shift limits":
            slots.Length==12?"This line only":"This line only   ·   Single-shift months skipped";
        if(SingleSite)note+=" · H1 and Ennore share the H shift";
        var hint=Label(note,12,Muted);
        hint.Margin=new Thickness(6,0,0,0);panel.Children.Add(hint);
        return eligible;
    }
    void YearShiftButtons(WrapPanel panel,int[] lines,int[] slots,string scope,int month=-1){
        string when=month<0?"all months":months[month];
        foreach(int n in new[]{2,3}){
            bool all=slots.Length>0&&slots.All(slot=>shifts[slot]==n);
            string color=n==2?Ocean:Purple;
            var button=new Button{Name="AllShift"+n,Content=n+(panel==operatingShifts?" Shifts":" shifts"),IsEnabled=slots.Length>0,MinHeight=panel==operatingShifts?44:32,FontSize=13,Margin=new Thickness(0,0,5,0),
                Padding=new Thickness(10,3,10,3),Background=Ink(all?color:"White"),Foreground=Ink(all?"White":color),
                ToolTip="Apply "+n+" shifts for "+when+" to "+scope+". Only lines with both limits change."};
            AutomationProperties.SetName(button,"Apply "+n+" shifts to "+when+" for "+scope);
            button.Click+=delegate{ApplyShifts(lines,month,n);};panel.Children.Add(button);
        }
    }
    FrameworkElement MonthSwitch(int month,int[] eligible){
        var slot=new Grid{Height=32,MaxWidth=58,Margin=new Thickness(3,0,3,6),VerticalAlignment=VerticalAlignment.Bottom};
        if(eligible.Length==0){
            var labels=matches.Select(k=>ShiftLabel(k,month)).Where(s=>s!="").ToArray();
            string actual=labels.Any(s=>s.Contains("2 Shifts"))?labels.Any(s=>s.Contains("3 Shifts"))?"2S / 3S":"2S":"3S";
            var text=Label(actual,11,Muted,true);
            text.TextAlignment=TextAlignment.Center;
            slot.Children.Add(new Border{Background=Ink("#E9EEF4"),CornerRadius=new CornerRadius(7),Child=text,ToolTip=String.Join(" · ",labels.Distinct())+" · Only one limit per line"});
            return slot;
        }
        int count=shifts[Slot(eligible[0],month)];
        bool mixed=eligible.Any(k=>shifts[Slot(k,month)]!=count);
        string scope=String.Join(", ",eligible.Select(k=>resources[k]));
        foreach(int next in mixed?new[]{2,3}:new[]{5-count}){
            int shown=mixed?next:count;
            string action=months[month]+"  ·  "+scope+"  ·  "+(mixed?"Mixed shifts":count+" shifts")+". Switch to "+next+" shifts";
            var button=new Button{Name="MonthShift"+month,Content=shown+"S",Padding=new Thickness(0),MinHeight=30,FontSize=mixed?11:13,
                Background=Ink(mixed?"White":count==2?Ocean:Purple),Foreground=Ink(mixed?Navy:"White"),ToolTip=action};
            AutomationProperties.SetName(button,action);
            button.Click+=delegate{
                bool keyboard=button.IsKeyboardFocused;
                ChangeShift(SelectedLines,month,next);
                if(keyboard){
                    var replacement=Ui<Grid>("Plot").Children.OfType<Grid>().SelectMany(g=>g.Children.OfType<Button>()).FirstOrDefault(b=>b.Name==button.Name);
                    if(replacement!=null)replacement.Focus();
                }
            };
            slot.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(button,slot.Children.Count);
            slot.Children.Add(button);
        }
        return slot;
    }
    static decimal Skew(decimal demand,decimal annual){
        return annual<=0?0:decimal.Round(100-demand*1200/annual,0,MidpointRounding.AwayFromZero);
    }
    const double BarHead=30;
    static string GapTone(PointValue v){return v.Short>0?Scarlet:v.Surplus>0?Forest:Muted;}
    // Single-plan and grouped views share the original stack order and balance labels.
    static Grid DemandBar(PointValue v,decimal[] mix,string[] colors,double height,decimal top,double inset,bool h2){
        var slot=new Grid{Height=height+BarHead,Background=Brushes.Transparent};
        var bar=new StackPanel{MaxWidth=54,Margin=new Thickness(inset,0,inset,0),VerticalAlignment=VerticalAlignment.Bottom};
        var parts=BarParts(v);
        foreach(int j in new[]{2,1,3})
            if(parts[j]>0)bar.Children.Add(new Border{Height=height*(double)(parts[j]/top),Background=Ink(barColors[j])});
        for(int j=mix.Length-1;j>=0;j--){
            decimal share=DisplayShare(parts[0],mix[j],v.Need);
            if(share>0)bar.Children.Add(new Border{Height=height*(double)(share/top),Background=Ink(colors[j])});
        }
        slot.Children.Add(bar);
        double peak=height*(double)(Math.Max(v.Need,v.Cap)/top);
        string gap=v.Short>0?"("+Num(v.Short)+")":v.Surplus>0?Num(v.Surplus):"";
        if(gap!="")slot.Children.Add(BarLabel(gap,GapTone(v),peak+6));
        else if(h2)slot.Children.Add(BarLabel("All met",Forest,peak+6));
        return slot;
    }
    void Chart(PointValue[] year,int m,int key,int[][] rows,string[] names,decimal[][] demand){
        var eligible=ShiftActions(key,rows);
        if(detail!=null)detail.IsOpen=false;
        var colors=names.Length==1?new[]{barColors[0]}:names.Select(EngineColor).ToArray();
        Legend(year,names,colors);
        var plot=Ui<Grid>("Plot");plot.Children.Clear();plot.ColumnDefinitions.Clear();plot.RowDefinitions.Clear();
        decimal top=ChartCeiling(year.Max(v=>Math.Max(v.Need,v.Cap)));
        decimal unit=top/4;
        double w=Ui<StackPanel>("Page").ActualWidth;
        int columns=w<470?3:w<750?6:12;
        double h=columns==12?218:154;
        const double head=BarHead;
        for(int row=0;row<12/columns;row++)plot.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        plot.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(Math.Max(60,Num(top).Length*8+14))});
        for(int i=0;i<columns;i++)plot.ColumnDefinitions.Add(new ColumnDefinition());
        for(int row=0;row<12/columns;row++){
            var ticks=new System.Collections.Generic.List<double>();
            foreach(var cap in year.Skip(row*columns).Take(columns).Select(v=>v.Cap).Distinct()){
                double pos=head+2+h*(1-(double)(cap/top));
                if(ticks.Any(t=>Math.Abs(pos-t)<18))continue;
                ticks.Add(pos);
                var tag=Label(Num(cap),12,"White",true);
                tag.TextAlignment=TextAlignment.Center;
                var badge=new Border{Child=tag,Background=Ink(Purple),CornerRadius=new CornerRadius(4),Margin=new Thickness(0,pos-9,4,0),VerticalAlignment=VerticalAlignment.Top,Height=18};
                Grid.SetRow(badge,row);plot.Children.Add(badge);
            }
            for(int i=0;i<=4;i++){
            var tick=Label(Num(unit*(4-i)),12,Muted);
            double y=head+2+i*h/4;
            tick.Margin=new Thickness(0,y-8,6,0);tick.VerticalAlignment=VerticalAlignment.Top;tick.HorizontalAlignment=HorizontalAlignment.Right;
            Grid.SetRow(tick,row);if(!ticks.Any(t=>Math.Abs(y-t)<18))plot.Children.Add(tick);
            var rule=new Border{Height=1,Background=Ink("#D9E2EB"),VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,y,0,0)};
            Grid.SetColumn(rule,1);Grid.SetRow(rule,row);Grid.SetColumnSpan(rule,columns);plot.Children.Add(rule);
            }
        }
        for(int i=0;i<12;i++){
            int index=i;var v=year[i];var body=new StackPanel();
            string tone=GapTone(v);
            body.Children.Add(DemandBar(v,demand.Select(line=>line[i]).ToArray(),colors,h,top,5,key==14));
            if(year.Any(point=>point.Cap!=year[0].Cap))body.Children.Add(new Viewbox{Child=Label(Num(v.Cap),12,Purple,true),Height=17,StretchDirection=StretchDirection.DownOnly});
            var month=Label(months[i].Substring(0,3),14,i==m?Ocean:Navy,i==m);month.TextAlignment=TextAlignment.Center;
            month.Margin=new Thickness(0,8,0,5);body.Children.Add(month);
            decimal avg=year.Sum(t=>t.Need)/12;
            decimal skew=Skew(v.Need,year.Sum(t=>t.Need));
            var skewLabel=Label(skew.ToString("0")+"%",12,skew<0?Scarlet:skew>0?Forest:Muted,true);skewLabel.TextAlignment=TextAlignment.Center;
            skewLabel.ToolTip="Monthly Skew · 100% − demand / (annual demand / 12) × 100%. Monthly average "+Num(avg);
            body.Children.Add(skewLabel);
            if(i%columns==0){
                var caption=Label("Monthly Skew",12,Navy,true);caption.FontWeight=FontWeights.Bold;caption.VerticalAlignment=VerticalAlignment.Bottom;caption.Margin=new Thickness(0,0,0,eligible==null?5:39);
                Grid.SetRow(caption,i/columns);plot.Children.Add(caption);
            }
            string mix=names.Length==1?"":"\nDemand by engine · "+String.Join("   ·   ",names.Select((name,j)=>name+" "+Num(demand[j][i])))+
                "\nEngine colours show proportional shares of local service.";
            string info=mix+"\n"+DetailsText(v,months[i])+"\n"+OverviewShift(key,i);
            string title=months[i]+" · "+(key==14&&v.Short==0?"All met":v.Short>0?"Shortfall":v.Surplus>0?"Surplus":"At capacity");
            string summary=Scope+(OverviewShift(key,i)==""?"":" · "+OverviewShift(key,i))+
                mix+"\nDemand "+Num(v.Need)+"   ·   Capacity "+Num(v.Cap)+
                "\nCovered "+Num(v.Cover)+"   ·   "+v.Status+"\nUtilization "+v.Util+
                (v.Sent>0?"\n"+DirectionText(v.Flow):"");
            var b=new Button{Content=body,ToolTip=new ToolTip{Content=ChartTip(title,summary,tone),Padding=new Thickness(0),BorderThickness=new Thickness(0)},
                Background=Ink(i==m?"#DDEDF3":"Transparent"),Padding=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
            AutomationProperties.SetName(b,info);
            b.Click+=delegate{
                bool keyboard=b.IsKeyboardFocused;
                period.SelectedIndex=index;
                if(!IsLoaded)return;
                var target=plot.Children.OfType<Button>().ElementAt(index);
                if(keyboard)target.Focus();
                if(detail!=null)detail.IsOpen=false;
                detail=new Popup{PlacementTarget=target,Placement=PlacementMode.Top,StaysOpen=false,AllowsTransparency=true,Child=ChartTip(title,summary,tone)};
                detail.IsOpen=true;
            };
            b.Tag="month"+i;b.Margin=new Thickness(0,0,0,eligible==null?4:38);
            Grid.SetColumn(b,i%columns+1);Grid.SetRow(b,i/columns);plot.Children.Add(b);
            if(eligible==null)continue;
            var switcher=MonthSwitch(i,eligible[i]);switcher.Tag="shift"+i;
            Grid.SetColumn(switcher,i%columns+1);Grid.SetRow(switcher,i/columns);plot.Children.Add(switcher);
        }
        // A common limit is a single horizontal rule. Never interpolate different monthly limits.
        for(int i=0;i<12;){
            int end=i+1;
            while(end<year.Length&&end%columns!=0&&year[end].Cap==year[i].Cap)end++;
            double y=head+2+h*(1-(double)(year[i].Cap/top));
            double inset=end-i==columns?0:2;
            var marker=new Border{Height=3,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(inset,y-1.5,inset,0),Background=Ink(Purple),IsHitTestVisible=false};
            Grid.SetRow(marker,i/columns);Grid.SetColumn(marker,1+i%columns);Grid.SetColumnSpan(marker,end-i);plot.Children.Add(marker);
            i=end;
        }
    }
    static Grid Meter(Load v,decimal scale){
        var g=new Grid{Height=9,Background=Ink("#E4ECEE"),Margin=new Thickness(0,6,0,6),VerticalAlignment=VerticalAlignment.Center};
        foreach(decimal amt in new[]{Math.Min(v.demand,v.capacity),Math.Abs(v.Gap),scale-Math.Max(v.demand,v.capacity)})
            g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength((double)amt,GridUnitType.Star)});
        g.Children.Add(new Border{Background=Ink("#4287CE")});
        var over=new Border{Background=Ink(v.Gap<0?Red:Mint)};Grid.SetColumn(over,1);g.Children.Add(over);
        return g;
    }
    void Table(Load[] loads,int selected,int month,MonthPlan[] plans=null){
        bool annual=plans!=null;
        Txt("TableTitle").Text="All lines · assigned load   /   "+(annual?FiscalYear:months[month]);
        var lines=Ui<StackPanel>("Lines");lines.Children.Clear();
        Ui<CheckBox>("Filter").Content=annual?"Shortfalls only":"Shortfalls only";
        bool only=Ui<CheckBox>("Filter").IsChecked==true;
        var outside=edits.Select((e,i)=>Adjusted(ParseRow(e),i)).Where((x,i)=>annual||i==month).ToArray();
        decimal demand=outside.Sum(x=>(decimal)x[5]),capacity=outside.Sum(x=>(decimal)(x[29]<0?x[5]:x[29]));
        if(!only||demand>capacity){
            var h2=Label("H2 BOF   ·   "+Num(demand)+" required   ·   "+Num(capacity)+" capacity   ·   "+
                (demand<=capacity?"All met":new Load(demand,capacity).Status)+(outside.Any(x=>x[29]<0)?"   ·   Blank limits match demand":""),15,demand>capacity?Scarlet:Forest,true);
            h2.Tag=14;lines.Children.Add(h2);
        }
        if(only&&loads.All(v=>v.Gap>=0)){
            if(demand<=capacity)lines.Children.Add(Label("No shortfalls "+(annual?"this year.":"this month."),16,Green,true));
            return;
        }
        for(int j=-1;j<loads.Length;j++){
            int index=j;
            bool header=j<0;
            var v=header?new Load():loads[j];
            decimal shortfall=Math.Max(0,-v.Gap);
            string balance=annual&&!header?"Shortfall "+Num(shortfall)+"   /   Surplus "+Num(Math.Max(0,v.Gap)):v.Status;
            if((header&&compact)||(!header&&only&&shortfall==0))continue;
            var values=header?new[]{"Resource","Load","Capacity","Utilization","Balance"}:
                new[]{resources[j],Num(v.demand),Num(v.capacity),v.Use,balance};
            var row=new Grid();
            if(compact){
                var p=new StackPanel();p.Children.Add(Label(values[0]+"   ·   "+values[4],15,v.Gap<0?Scarlet:Forest,true));
                p.Children.Add(Label("Load "+values[1]+"   /   Capacity "+values[2]+"   /   "+values[3],14,Muted));row.Children.Add(p);
            }else{
                foreach(int w in new[]{29,14,14,23,20})row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)});
                for(int k=0;k<5;k++){
                    var text=Label(values[k],header?13:15,header?Muted:k==4?(v.Gap<0?Scarlet:Forest):Dark,k==0||k==4);
                    text.TextAlignment=k==0?TextAlignment.Left:TextAlignment.Right;
                    var cell=new DockPanel();Grid.SetColumn(cell,k);row.Children.Add(cell);
                    if(k==3&&!header){
                        DockPanel.SetDock(text,Dock.Right);text.MinWidth=68;cell.Children.Add(text);
                        var meter=Meter(v,Math.Max(1,Math.Max(v.capacity,v.demand)));meter.Margin=new Thickness(16,0,0,0);cell.Children.Add(meter);
                    }else cell.Children.Add(text);
                }
            }
            if(header){row.Margin=new Thickness(12,0,12,6);lines.Children.Add(row);continue;}
            var btn=new Button{Tag=j,Content=row,Padding=new Thickness(10,4,10,4),Background=Ink(j==selected?Pale:"White"),HorizontalContentAlignment=HorizontalAlignment.Stretch};
            AutomationProperties.SetName(btn,"Show "+values[0]+". Load "+values[1]+", capacity "+values[2]+", "+values[4]);
            btn.Click+=delegate{OpenLine(index,month);Viewport.ScrollToTop();lineBox.Focus();};
            lines.Children.Add(btn);
        }
        if(annual&&only&&!lines.Children.OfType<Button>().Any()&&!lines.Children.OfType<TextBlock>().Any())lines.Children.Add(Label("No shortfalls this year.",16,Green,true));
        lines.Children.Add(Label("A assembly uses A6 equivalents. Bought-out volumes use supplier references. Open Breakdown for calculation details.",14,Muted));
    }
}
