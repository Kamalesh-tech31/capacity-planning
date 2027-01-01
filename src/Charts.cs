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
    const string FiscalYear="Apr–Mar";
    void Metric(string caption,string value,string color){
        var group=Ui<UniformGrid>("Metrics");
        string fill=group.Children.Count==(AnnualView?3:5)?(color==Forest?"#DAF5E8":"#FFE1E1"):color==Green?"#E3F4EC":group.Children.Count<2?"#E3EDFD":"#E1F1FC";
        var body=Figure(caption,value,"",color,compact||value.Length>8?19:23);
        ((TextBlock)body.Children[0]).FontSize=13;
        if(AnnualView){group.Children.Add(Tile(body,fill,9));return;}
        int metric=group.Children.Count;
        var action=CalculationButton(resourceBox.SelectedIndex,metric,caption);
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
        var strip=Ui<UniformGrid>("Coverage");strip.Children.Clear();
        ((Border)((StackPanel)strip.Parent).Parent).Visibility=h?Visibility.Visible:Visibility.Collapsed;
        if(!h)return;
        for(int i=0;i<12;i++){
            int j=i;var p=year[i];
            var body=new StackPanel();
            string color=i==m?"White":Tone(p.Lines[3].Gap,p.Pnr);
            body.Children.Add(Label(months[i].Substring(0,3),14,color,true));
            body.Children.Add(Label(p.NorthShort>0?"("+Num(p.NorthShort)+")":"Met",13,color,true));
            foreach(TextBlock t in body.Children)t.TextAlignment=TextAlignment.Center;
            var b=new Button{Content=body,Margin=new Thickness(2),Padding=new Thickness(2,5,2,5),ToolTip=p.NorthText,Background=Ink(i==m?Dark:Shade(p.Lines[3].Gap,p.Pnr))};
            AutomationProperties.SetName(b,months[i]+" "+p.NorthText);b.Click+=delegate{OpenLine(3,j);};strip.Children.Add(b);
        }
    }
    string ModelInfo(int key,MonthPlan[] plans,int[][] rows,int month){
        string model=(string)lineBox.SelectedItem;
        if(model=="All"||key==14||!engines[key].Contains(","))return "";
        int i=Array.IndexOf(engines[key].Split(','),model);
        decimal need=0,built=0,received=0;
        bool unknown=false;
        foreach(var p in plans.Where(t=>AnnualView||t.Month==month)){
            if(key==3||key==4){
                need+=(key==3?p.North:p.South)[i];
                built+=(key==3?p.PnrBuilt:p.SouthBuilt)[i];
                received+=(key==3?p.Sent:p.ToSouth)[i];
            }else if(key==13){
                need+=Adjusted(rows[p.Month],p.Month)[5+i];
                if(p.PsbBuilt==null)unknown=true;else built+=p.PsbBuilt[i];
            }else{
                var a=key==5?p.ANorth:p.ASouth;
                need+=i==0?a.A4:a.A6;built+=i==0?a.Built4:a.Built6;
                received+=Math.Max(0,(key==5?1:-1)*(i==0?p.A4Flow:p.A6Flow));
            }
        }
        return model+"   "+Num(need)+" engines · "+(unknown?"allocation unspecified":Num(built)+" allocated"+(received==0?"":" + "+Num(received)+" IUT"));
    }
    void DrawScopes(MonthPlan[] plans,int[][] rows,int m){
        var list=Ui<WrapPanel>("ScopeList");list.Children.Clear();
        if(matches.Length==0)list.Children.Add(Label("No line for this engine and process.",15,Muted,true));
        foreach(int k in matches){
            int key=k;
            var series=plans.Select((p,i)=>At(rows[i],p,k)).ToArray();
            var v=AnnualView?PointValue.Sum(series):series[m];
            bool missing=AnnualView?series.Any(t=>t.Cap<0):v.Cap<0;
            var body=new StackPanel{MaxWidth=Math.Max(200,Ui<StackPanel>("Page").ActualWidth-34)};
            body.Children.Add(Label(LineTitle(k)+(k==5||k==6?" · A6 slots":"")+(k==FocusKey?"   •":""),14,Navy,true));
            body.Children.Add(Label(Num(v.Need)+" demand   /   "+(missing?"Capacity unavailable":Num(v.Cap)+" installed   ·   "+Balance(v.Cap+v.Support-v.Need)),13,missing?Muted:Tone(v.Cap+v.Support-v.Need,v.Cap)));
            if(k==4)body.Children.Add(Label("Shared South demand   ·   H1 "+Num(AnnualView?plans.Sum(p=>p.H1):plans[m].H1)+"   /   Ennore "+Num(AnnualView?plans.Sum(p=>p.Ennore):plans[m].Ennore),13,Ocean));
            var info=ModelInfo(k,plans,rows,m);
            if(info!="")body.Children.Add(Label(info,13,Ocean,true));
            var button=new Button{Content=body,Background=Ink(k==FocusKey?"#DCEBFF":"White"),Margin=new Thickness(0,0,7,5),Padding=new Thickness(10,7,10,7)};
            button.Click+=delegate{if(key==14){SyncLine(14);Draw();return;}syncing=true;resourceBox.SelectedIndex=key;syncing=false;Draw();};
            list.Children.Add(button);
        }
    }
    void Draw(){
        if(detail!=null)detail.IsOpen=false;
        if(source==null||invalid>=0||tab==1||tab==2||tab>=4||edits[11]==null)return;
        int m=period.SelectedIndex,key=resourceBox.SelectedIndex;
        if(key<0||m<0)return;
        var rows=edits.Select(ParseRow).ToArray();
        var plans=rows.Select(Plan).ToArray();
        if(tab==3){Heatmap(plans);return;}
        DrawScopes(plans,rows,m);
        UpdateComparisonControls();
        bool show=matches.Length>0&&FocusKey!=14;
        bool h2Compare=matches.Length>0&&FocusKey==14;
        Ui<Border>("RingCard").Visibility=show?Visibility.Visible:Visibility.Collapsed;
        ((Border)Ui<WrapPanel>("ShiftActions").Parent).Visibility=show?Visibility.Visible:Visibility.Collapsed;
        foreach(string id in new[]{"Metrics","Charts","OverviewAdvice"})Ui<FrameworkElement>(id).Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Ui<CheckBox>("Filter").Visibility=show?Visibility.Visible:Visibility.Collapsed;
        if(!show){
            if(h2Compare){
                Ui<Grid>("Charts").Visibility=Visibility.Visible;
                Txt("Hint").Text="H2 · BOF   /   "+FiscalYear+"   /   engines";
                Txt("Insight").Text="";
                RenderComparison(plans.Select((p,i)=>At(rows[i],p,14)).ToArray(),14,rows);
            }
            ((Border)((StackPanel)Ui<UniformGrid>("Coverage").Parent).Parent).Visibility=Visibility.Collapsed;
            Ui<StackPanel>("Lines").Children.Clear();Txt("TableTitle").Text=matches.Length==0?"No matching resource":"H2 · BOF";
            if(matches.Length>0){
                var host=Ui<Border>("LineCard");
                Ui<StackPanel>("OverviewAdvice").Visibility=host.Visibility=Visibility.Visible;
                Ui<Border>("TransferCard").Visibility=Visibility.Collapsed;
                if(!AnnualView)RenderInference(host,rows[m],plans[m],14);
                else{
                    var series=plans.Select((p,i)=>At(rows[i],p,14)).ToArray();
                    var annual=PointValue.Sum(series);
                    if(series.Any(point=>point.Cap<0))annual.Cap=-1;
                    Outcome(AdvicePanel(host,"Capacity analysis outcome","H2 · BOF   /   "+FiscalYear),annual,"","");
                }
            }
            if(matches.Length>0)foreach(var p in plans){
                var point=At(rows[p.Month],p,14);
                var row=new WrapPanel();row.Children.Add(Label(months[p.Month]+"   ·   Demand "+Num(point.Need)+"   ·   ",14,Navy,true));
                row.Children.Add(Pill("",point.Cap-point.Need,point.Cap));Ui<StackPanel>("Lines").Children.Add(row);
            }
            return;
        }
        var current=plans[m];
        var year=plans.Select((p,j)=>At(rows[j],p,key)).ToArray();
        var v=AnnualView?PointValue.Sum(year):year[m];string when=AnnualView?FiscalYear:months[m];
        if(!AnnualView)ShowPlan(plans,m,key,rows[m]);
        var metrics=Ui<UniformGrid>("Metrics");metrics.Children.Clear();
        double width=Ui<StackPanel>("Page").ActualWidth;
        metrics.Columns=width>910?(AnnualView?5:6):width>505?3:2;
        if(AnnualView){
            var amounts=AnnualAmounts(v);
            string[] tones={Dark,Dark,Blue,v.Short>0?Scarlet:Forest,Green};
            for(int i=0;i<annualLabels.Length;i++)Metric(annualLabels[i],Num(amounts[i]),tones[i]);
        }else{
            Metric("Original demand",Num(v.Original),Dark);Metric("Capacity",Num(v.Cap),Dark);
            Metric("Serviced demand",Num(v.Cover),Blue);Metric("Utilization",v.Util,Dark);
            Metric("Surplus",Num(v.Surplus),Green);Metric("Shortfall",Num(v.Short),v.Short>0?Scarlet:Forest);
        }
        Txt("Hint").Text=Scope+"   /   "+when+"   /   "+UnitsText+"   /   "+(AnnualView?"12 months":ShiftLabel(key,m))+"   /   "+ScenarioTitle;
        Txt("Insight").Text=when+"   ·   "+(AnnualView?"Utilization "+v.Util+"   /   Shortfall "+Num(v.Short)+"   /   Surplus "+Num(v.Surplus):v.Status)+"     /     "+year.Count(x=>x.Short>0)+(AnnualView?" of 12 months with a shortfall":" of 12 months with shortfalls")+
            (v.Sent>0?"    ·    IUT volume   "+Num(v.Sent):"");
        Txt("Insight").Foreground=Ink(v.Short>0?Scarlet:Forest);
        Ring(v,when,key);
        RenderComparison(year,key,rows);
        if(AnnualView){
            AnnualChart(year,v,key,plans,rows);
            var totals=resources.Select((name,i)=>new Load(plans.Sum(p=>p.Lines[i].demand),plans.Sum(p=>p.Lines[i].capacity))).ToArray();
            Table(totals,key,m,plans);
        }else{
            Chart(year,m,key,rows);
            Table(current.Lines,key,m);
        }
    }
    static readonly string[] annualLabels={"Demand","Capacity","Serviced demand","Shortfall","Surplus"};
    static decimal[] AnnualAmounts(PointValue v){return new[]{v.Need,v.Cap,v.Cover,v.Short,v.Surplus};}
    void AnnualChart(PointValue[] year,PointValue total,int key,MonthPlan[] plans,int[][] rows){
        ShiftActions(key,rows);
        Ui<WrapPanel>("Legend").Children.Clear();
        var plot=Ui<Grid>("Plot");plot.Children.Clear();plot.ColumnDefinitions.Clear();plot.RowDefinitions.Clear();
        var bars=new StackPanel{Margin=new Thickness(0,8,0,14)};
        plot.Children.Add(bars);
        var values=AnnualAmounts(total);
        decimal scale=Math.Max(1,values.Max());
        var names=annualLabels;
        var colors=new[]{PlanColor(activeKind),Purple,PlanColor(activeKind),BarRed,BarGreen};
        var textColors=new[]{PlanInk(activeKind),Purple,PlanInk(activeKind),Scarlet,Forest};
        for(int i=0;i<values.Length;i++){
            bars.Children.Add(Strong(names[i]+"   "+Num(values[i]),14,textColors[i]));
            var track=new Grid{Height=12,Background=Ink("#E9EFF6"),Margin=new Thickness(0,4,0,10)};
            foreach(decimal n in new[]{values[i],scale-values[i]})track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength((double)n,GridUnitType.Star)});
            track.Children.Add(new Border{Background=Ink(colors[i])});bars.Children.Add(track);
        }
        Ui<Border>("TransferCard").Visibility=Visibility.Collapsed;
        ((Border)((StackPanel)Ui<UniformGrid>("Coverage").Parent).Parent).Visibility=Visibility.Collapsed;
        var host=Ui<Border>("LineCard");host.Visibility=Visibility.Visible;
        var body=AdvicePanel(host,"Capacity analysis outcome",LineTitle(key)+"   /   "+FiscalYear+"   /   "+UnitsText);
        AdviceNumbers(body,names,values.Select(Num).ToArray(),new string[]{null,null,null,Shade(total.Cap+total.Support-total.Need,total.Cap),"#83EDCA"});
        Outcome(body,total,String.Join(", ",Enumerable.Range(0,12).Select(i=>ShiftLabel(key,i)).Distinct()),key>=3&&key<=6?total.Sent==0?"No IUT required":
            "IUT · South → North "+Num(year.Sum(v=>Math.Max(0,v.Flow)))+"   /   North → South "+Num(year.Sum(v=>Math.Max(0,-v.Flow)))+" engines":"");
        var peak=year.Max(t=>t.Short);
        string amount=Num(peak)+" "+UnitsText;
        string action=processes[1].Contains(key)?"Procure "+amount+" from North or South":key==3?"Enhance PNR Capacity by "+amount:key==4?"Enhance H1 and Ennore capacity by "+amount:processes[2].Contains(key)?"Request "+amount+" of additional supplier capacity":"Enhance line capacity by "+amount;
        body.Children.Add(Label(peak==0?"Demand is covered in all 12 months.":action+" in "+months[Array.FindIndex(year,t=>t.Short==peak)]+" to cover the peak shortfall.",15,"White",true));
        body.Children.Add(Label("April to March totals include each month’s shifts and transfers. Annual balance nets all months. Utilization = annual demand ÷ annual capacity.",14,"#D6E7F7"));
        var detailRows=new StackPanel();
        for(int i=0;i<year.Length;i++){
            int month=i;var v=year[i];
            var link=new Button{Content=Label(months[i]+"   ·   Demand "+Num(v.Need)+"   /   Capacity "+Num(v.Cap)+"   /   Serviced demand "+Num(v.Cover)+"   /   Shortfall "+Num(v.Short)+"   /   Surplus "+Num(v.Surplus)+(key>=3&&key<=6?"   /   "+DirectionText(v.Flow):""),14,Navy),HorizontalContentAlignment=HorizontalAlignment.Left,Background=Ink("White"),Margin=new Thickness(0,2,0,0)};
            link.Click+=delegate{OpenLine(key,month);};detailRows.Children.Add(link);
        }
        body.Children.Add(new Expander{Header="View calculation · 12 monthly results",Foreground=Ink("White"),Content=detailRows,Margin=new Thickness(0,10,0,0)});
    }
    static string CoverageText(PointValue v){return v.Need==0?"—":(v.Cover/v.Need).ToString("0.#%");}
    void Ring(PointValue v,string when,int key){
        decimal transfer=Math.Min(v.Cover,Math.Max(0,v.Support));
        var amounts=new[]{v.Cover-transfer,transfer,v.Short};
        string[] labels={key==3?"PNR production":AnnualView?"Serviced demand":"Covered","Incoming IUT",AnnualView?"Shortfall":"Shortfall"};
        string[] colors={PlanColor(activeKind),IutYellow,BarRed};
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
    void Legend(PointValue[] year){
        var panel=Ui<WrapPanel>("Legend");panel.Children.Clear();
        bool fixedCap=year.All(v=>v.Cap==year[0].Cap);
        panel.Children.Add(SeriesLegend(activeKind+" · Local",PlanColor(activeKind)));
        AddBalanceLegend(panel,year.Any(x=>x.Sent>0));
        panel.Children.Add(SeriesLegend("Capacity"+(fixedCap?"  "+Num(year[0].Cap):""),Purple,true));
        string note=ActualMonths(activeKind)>0?PeriodRule(activeKind):"Numbers show demand";
        panel.Children.Add(Label(note,12,Muted));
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
    void ShiftActions(int key,int[][] rows){
        var panel=Ui<WrapPanel>("ShiftActions");panel.Children.Clear();
        var open=Enumerable.Range(0,12).Where(m=>!FixedLimit(rows[m],key)).ToArray();
        if(open.Length==0){
            panel.Children.Add(Label(ShiftLabel(key,period.SelectedIndex),13,Muted,true));return;
        }
        var caption=Label("Apply to all months",13,Navy,true);
        caption.Margin=new Thickness(2,0,10,0);panel.Children.Add(caption);
        foreach(int n in new[]{2,3}){
            bool all=open.All(m=>shifts[Slot(key,m)]==n);
            string color=n==2?Ocean:Purple;
            var button=new Button{Name="AllShift"+n,Content=n+" shifts",MinHeight=32,FontSize=13,Margin=new Thickness(0,0,5,0),
                Padding=new Thickness(10,3,10,3),Background=Ink(all?color:"White"),Foreground=Ink(all?"White":color),
                ToolTip="Apply "+n+" shifts to "+resources[key]+" only. Single-shift months stay unchanged."};
            AutomationProperties.SetName(button,"Apply "+n+" shifts to all months for "+resources[key]);
            button.Click+=delegate{ChangeShift(key,-1,n);};panel.Children.Add(button);
        }
        var hint=Label(open.Length==12?"This line only":"This line only   ·   Single-shift months skipped",12,Muted);
        hint.Margin=new Thickness(6,0,0,0);panel.Children.Add(hint);
    }
    FrameworkElement MonthSwitch(int key,int month,int[] row){
        bool locked=FixedLimit(row,key);
        int count=shifts[Slot(key,month)],next=5-count;
        var slot=new Grid{Height=32,MaxWidth=58,Margin=new Thickness(3,0,3,6),VerticalAlignment=VerticalAlignment.Bottom};
        if(locked){
            if(key==11||key==12)return slot;
            var text=Label(ShiftLabel(key,month).Replace(" Shifts","S"),11,Muted,true);text.TextAlignment=TextAlignment.Center;
            slot.Children.Add(new Border{Background=Ink("#E9EEF4"),CornerRadius=new CornerRadius(7),Child=text,ToolTip="Single capacity limit"});
        }else{
            string action=months[month]+"  ·  "+resources[key]+"  ·  "+count+" shifts. Switch to "+next+" shifts";
            var button=new Button{Name="MonthShift"+month,Content=count+"S",Padding=new Thickness(0),MinHeight=30,FontSize=13,
                Background=Ink(count==2?Ocean:Purple),Foreground=Ink("White"),ToolTip=action};
            AutomationProperties.SetName(button,action);
            button.Click+=delegate{
                bool keyboard=button.IsKeyboardFocused;
                ChangeShift(key,month,next);
                if(keyboard){
                    var slots=Ui<Grid>("Plot").Children.OfType<Grid>();
                    if(comparisons.Count>0){
                        var chart=Ui<StackPanel>("ComparisonPanel").Children.OfType<Viewbox>().FirstOrDefault();
                        if(chart!=null)slots=((Grid)chart.Child).Children.OfType<StackPanel>().SelectMany(g=>g.Children.OfType<Grid>());
                    }
                    var replacement=slots.SelectMany(g=>g.Children.OfType<Button>()).FirstOrDefault(b=>b.Name==button.Name);
                    if(replacement!=null)replacement.Focus();
                }
            };
            slot.Children.Add(button);
        }
        return slot;
    }
    static decimal Skew(decimal demand,decimal annual){
        return annual<=0?0:decimal.Round(100-demand/(annual/12)*100,1,MidpointRounding.AwayFromZero);
    }
    void Chart(PointValue[] year,int m,int key,int[][] rows){
        ShiftActions(key,rows);
        if(detail!=null)detail.IsOpen=false;
        Legend(year);
        var plot=Ui<Grid>("Plot");plot.Children.Clear();plot.ColumnDefinitions.Clear();plot.RowDefinitions.Clear();
        decimal max=Math.Max(1,year.Max(v=>Math.Max(v.Need,v.Cap)));
        decimal step=(decimal)Math.Pow(10,Math.Floor(Math.Log10((double)max/4)));
        decimal unit=new[]{1m,1.5m,2m,2.5m,3m,4m,5m,6m,8m,10m}.First(n=>n*step*4>=max)*step;
        decimal top=unit*4;
        double w=Ui<StackPanel>("Page").ActualWidth;
        const int columns=12;
        double h=w>=1100?198:172;
        const double head=47;
        for(int row=0;row<12/columns;row++)plot.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        plot.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(Math.Max(52,Num(top).Length*8+14))});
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
            var g=new Grid{Height=h+head};
            var values=new PlanBar(v);
            double cover=h*(double)(values.Local/top),peak=h*(double)(values.Peak/top);
            var bar=new StackPanel{MaxWidth=54,Margin=new Thickness(3,0,3,0),VerticalAlignment=VerticalAlignment.Bottom};
            string tone=v.Short>0?Scarlet:v.Surplus>0?Forest:Muted;
            bool actual=IsActual(i);
            AddBarParts(bar,values,PlanColor(activeKind),h,top);
            g.Children.Add(bar);
            string gap=v.Short>0?"("+Num(v.Short)+")":v.Surplus>0?Num(v.Surplus):"";
            if(gap!="")g.Children.Add(BarLabel(gap,tone,peak+5));
            if(cover>=23){
                var amount=BarLabel(Num(v.Need),BarInk(activeKind),cover-22);
                amount.Margin=new Thickness(4,0,4,cover-22);g.Children.Add(amount);
            }else g.Children.Add(BarLabel(Num(v.Need),Navy,peak+(gap==""?5:24)));
            if(!actual&&DateTime.Today>=new DateTime(2026,4,1)&&DateTime.Today<new DateTime(2027,4,1)&&i==CurrentPeriod){
                g.Children.Add(new Line{X1=1,X2=1,Y1=19,Y2=h+head,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(3,0,0,0),Stroke=Ink(Navy),StrokeThickness=2,StrokeDashArray=new DoubleCollection{1,3},IsHitTestVisible=false});
                var now=Label(months[i].Substring(0,3),12,Navy,true);now.VerticalAlignment=VerticalAlignment.Top;now.HorizontalAlignment=HorizontalAlignment.Center;now.ToolTip="Current month";g.Children.Add(now);
            }
            body.Children.Add(g);
            if(year.Any(point=>point.Cap!=year[0].Cap))body.Children.Add(new Viewbox{Child=Label(Num(v.Cap),12,Purple,true),Height=17,StretchDirection=StretchDirection.DownOnly});
            var month=Label(months[i].Substring(0,3),14,i==m?Ocean:Navy,i==m);month.TextAlignment=TextAlignment.Center;
            month.Margin=new Thickness(0,8,0,5);body.Children.Add(month);
            decimal avg=year.Sum(t=>t.Need)/12;
            decimal skew=Skew(v.Need,year.Sum(t=>t.Need));
            var skewLabel=BarLabel(skew.ToString("0.0")+"%",Muted,0);
            skewLabel.ToolTip="Skew across months · 100% − demand / (annual demand / 12) × 100%. Monthly average "+Num(avg);
            body.Children.Add(skewLabel);
            if(i%columns==0){
                var caption=Label("Skew",11,Muted,true);caption.VerticalAlignment=VerticalAlignment.Bottom;caption.Margin=new Thickness(0,0,0,39);
                Grid.SetRow(caption,i/columns);plot.Children.Add(caption);
            }
            string info=DetailsText(v,months[i])+"\n"+ShiftLabel(key,i);
            string title=months[i]+" · "+(v.Short>0?"Shortfall":v.Surplus>0?"Surplus":"At capacity");
            string summary=Scope+" · "+ShiftLabel(key,i)+"\nDemand "+Num(v.Need)+"   ·   Capacity "+Num(v.Cap)+
                "\nCovered "+Num(v.Cover)+"   ·   "+v.Status+"\nUtilization "+v.Util+
                (v.Sent>0?"\n"+DirectionText(v.Flow):"");
            if(actual){
                title=months[i]+" · Actual";
                info=summary=Scope+"   /   "+Num(v.Need)+" "+UnitsText+"   ·   Capacity "+Num(v.Cap)+
                    (v.Sent>0?"\n"+DirectionText(v.Flow):"")+values.GapText;
            }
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
            b.Tag="month"+i;b.Margin=new Thickness(0,0,0,38);
            Grid.SetColumn(b,i%columns+1);Grid.SetRow(b,i/columns);plot.Children.Add(b);
            var switcher=MonthSwitch(key,i,rows[i]);switcher.Tag="shift"+i;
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
        if(annual){
            var outside=edits.Select((e,i)=>Adjusted(ParseRow(e),i)).ToArray();
            decimal demand=outside.Sum(x=>(decimal)x[5]),loss=Math.Max(0,demand-outside.Sum(x=>(decimal)x[29]));
            bool missing=outside.Any(x=>x[29]<0);
            if(!only||missing||loss>0)lines.Children.Add(Label("H2 BOF   ·   "+Num(demand)+" required   ·   "+(missing?"Incomplete supplier limits":Num(outside.Sum(x=>(decimal)x[29]))+" capacity")+(missing?"":"   ·   Shortfall "+Num(loss)),14,Muted));
        }else{
            var x=Adjusted(ParseRow(edits[month]),month);
            if(x[29]<0)lines.Children.Add(Label("H2 BOF   ·   "+Num(x[5])+" required   ·   Limit unspecified",14,Muted));
            else if(!only||x[5]>x[29])lines.Children.Add(Label("H2 BOF   ·   "+Num(x[5])+" required   ·   "+Num(x[29])+" limit   ·   "+new Load(x[5],x[29]).Status,15,x[5]>x[29]?Warn:Green,true));
            if(lines.Children.Count>0)((FrameworkElement)lines.Children[0]).Tag=14;
            if(only&&loads.All(v=>v.Gap>=0)){
                if(x[29]<0||x[5]<=x[29])lines.Children.Add(Label("No shortfalls against known limits this month.",16,Green,true));
                return;
            }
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
                var p=new StackPanel();p.Children.Add(Label(values[0]+"   ·   "+values[4],15,Tone(v.Gap,v.capacity),true));
                p.Children.Add(Label("Load "+values[1]+"   /   Capacity "+values[2]+"   /   "+values[3],14,Muted));row.Children.Add(p);
            }else{
                foreach(int w in new[]{29,14,14,23,20})row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)});
                for(int k=0;k<5;k++){
                    var text=Label(values[k],header?13:15,header?Muted:k==4?(Tone(v.Gap,v.capacity)):Dark,k==0||k==4);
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
            btn.Click+=delegate{var line=resourceBox;line.SelectedIndex=index;Viewport.ScrollToTop();lineBox.Focus();};
            lines.Children.Add(btn);
        }
        if(annual&&only&&!lines.Children.OfType<Button>().Any()&&!lines.Children.OfType<TextBlock>().Any())lines.Children.Add(Label("No shortfalls this year.",16,Green,true));
        lines.Children.Add(Label("A assembly uses A6 equivalents. Bought-out volumes use supplier references. Open Breakdown for calculation details.",14,Muted));
    }
}
