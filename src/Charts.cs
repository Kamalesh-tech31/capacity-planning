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
    static readonly string[] resources={"A6 machining · SPU","H6 2V machining","H6 4V machining","H North · PNR","H South · H1 + Ennore","A assembly · North","A assembly · South","P15 machining","P15 assembly","ZD30 machining","ZD30 assembly","H4 bought outside","A4 bought outside","PSB assembly · H1"};
    struct Load {
        public readonly decimal demand,capacity;
        public decimal Gap {get{return capacity-demand;}}
        public Load(decimal d,decimal c){demand=d;capacity=c;}
        public string Use {get{return capacity==0?"—":(demand/capacity).ToString("0.#%");}}
        public string Status {get{return Gap==0?"At capacity":Num(Math.Abs(Gap))+(Gap<0?" short":" spare");}}
    }
    static string Num(decimal n){return n.ToString("#,##0.##");}
    const string Blue=Ocean,Red="#D54F51",Mint="#46AD74";
    void Metric(string caption,string value,string color){
        var group=Ui<UniformGrid>("Metrics");
        string fill=group.Children.Count==5?"#FFF0F2":color==Green?"#E3F4EC":group.Children.Count<2?"#E3EDFD":"#E1F1FC";
        var body=Figure(caption,value,"",color,compact||value.Length>8?19:23);
        ((TextBlock)body.Children[0]).FontSize=13;
        int metric=group.Children.Count;
        var action=CalculationButton(resourceBox.SelectedIndex,metric,caption);
        metricButtons[metric]=action;
        body.Children.Add(action);
        group.Children.Add(Tile(body,fill,9));
    }
    void ShowPlan(MonthPlan[] year,int m,int key){
        Ui<Border>("TransferCard").Visibility=IsH?Visibility.Visible:Visibility.Collapsed;
        var strip=Ui<UniformGrid>("Coverage");strip.Children.Clear();
        ((Border)((StackPanel)strip.Parent).Parent).Visibility=IsH?Visibility.Visible:Visibility.Collapsed;
        if(!IsH)return;
        var current=year[m];
        int move=current.Transfer,gap=current.NorthShort,local=current.PnrBuilt.Sum();
        int south=current.H1+current.Ennore-current.South.Sum();
        Txt("PlanTitle").Text="H assembly   /   South → North   /   "+months[m];
        var balance=Ui<UniformGrid>("Balance");balance.Children.Clear();
        var labels=new[]{"North need after PNR",south<0?"South shortfall":"South spare before transfer","Automatically transferred","North shortfall after supply"};
        int[] amounts={gap+move,Math.Abs(south),move,gap};
        for(int i=0;i<4;i++){
            var col=new StackPanel{Margin=new Thickness(0,0,8,4)};
            col.Children.Add(Label(labels[i],13,"#C2D7E3",true));
            col.Children.Add(Label((i==2?"→  ":"")+Num(amounts[i]),25,i==2?"#FFCA66":(i==3&&gap>0||i==1&&south<0)?"#FFADA3":"White",true));
            balance.Children.Add(col);
        }
        Txt("Support").Text="PNR supplies "+Num(local)+" of "+Num(current.North.Sum())+" North engines. South supplies "+Num(current.SouthBuilt.Sum())+" of "+Num(current.South.Sum())+" locally. "+
            (south<0?"No transfer possible. South needs "+Num(-south)+" more.":"South retains "+Num(current.SouthSpare)+" spare.");
        for(int i=0;i<12;i++){
            int j=i;var p=year[i];
            var body=new StackPanel();
            string color=i==m?"White":p.NorthShort>0?Warn:Green;
            body.Children.Add(Label(months[i].Substring(0,3),14,color,true));
            body.Children.Add(Label(p.NorthShort>0?"["+Num(p.NorthShort)+"]":"Met",13,color,true));
            foreach(TextBlock t in body.Children)t.TextAlignment=TextAlignment.Center;
            var b=new Button{Content=body,Margin=new Thickness(2),Padding=new Thickness(2,5,2,5),ToolTip=p.NorthText,Background=Ink(i==m?Dark:p.NorthShort>0?"#FDECE9":Pale)};
            AutomationProperties.SetName(b,months[i]+" "+p.NorthText);b.Click+=delegate{OpenLine(3,j);};strip.Children.Add(b);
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
        var current=plans[m];
        var year=plans.Select((p,j)=>At(rows[j],p,key)).ToArray();
        var v=year[m];string when=months[m];
        ShowPlan(plans,m,key);
        Ui<UniformGrid>("Metrics").Children.Clear();
        Metric("Original demand",Num(v.Original),Dark);Metric("Capacity",Num(v.Cap),Dark);
        Metric("Serviced demand",Num(v.Cover),Blue);Metric("Utilization",v.Util,Dark);
        Metric("Surplus",Num(v.Spare),Green);Metric("Shortfall",Num(v.Short),v.Short>0?Warn:Dark);
        Txt("Hint").Text=Scope+"   /   "+when+"   /   "+UnitsText+"   /   "+ShiftLabel(key,m)+"   /   "+ScenarioTitle;
        Txt("Insight").Text=when+"   ·   "+v.Status+"     /     "+year.Count(x=>x.Short>0)+" of 12 months short"+
            (IsH&&v.Sent>0?"    ·    South → North   "+Num(v.Sent):"");
        Txt("Insight").Foreground=Ink(v.Short>0?Warn:Green);
        Ring(v,when,key);Chart(year,m,key,rows);
        Table(current.Lines,key,m);
    }
    static string CoverageText(PointValue v){return v.Need==0?"—":(v.Cover/v.Need).ToString("0.#%");}
    void Ring(PointValue v,string when,int key){
        decimal transfer=key==3?v.Sent:0;
        var amounts=new[]{v.Cover-transfer,transfer,v.Short};
        string[] labels={key==3?"PNR production":"Covered","Auto from South","Shortfall"};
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
    const string Amber="#EEA92D",BarBlue="#6297DF",BarGreen="#71A881",BarRed="#CC7874";
    void Legend(PointValue[] year){
        var panel=Ui<WrapPanel>("Legend");panel.Children.Clear();
        bool fixedCap=year.All(v=>v.Cap==year[0].Cap);
        var note=Label("Number in bar = demand",13,Navy,true);
        note.Margin=new Thickness(0,0,16,4);panel.Children.Add(note);
        string[] captions={"Installed capacity"+(fixedCap?"  "+Num(year[0].Cap):""),"Local supply","Surplus (+)","Shortfall [ ]",resourceBox.SelectedIndex==3?"From South":"To North"};
        string[] colors={Navy,BarBlue,BarGreen,BarRed,Amber};
        for(int i=0;i<(IsH?5:4);i++){
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,14,4)};
            row.Children.Add(new Border{Width=i==0?18:10,Height=i==0?3:10,Background=Ink(colors[i])});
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
    void ShiftActions(int key,int[][] rows){
        var panel=Ui<WrapPanel>("ShiftActions");panel.Children.Clear();
        var open=Enumerable.Range(0,12).Where(m=>!FixedLimit(rows[m],key)).ToArray();
        if(open.Length==0){
            panel.Children.Add(Label("Fixed capacity   /   Only one shift limit is available for this line.",13,Muted,true));return;
        }
        var caption=Label("Apply to all months",13,Navy,true);
        caption.Margin=new Thickness(2,0,10,0);panel.Children.Add(caption);
        foreach(int n in new[]{2,3}){
            bool all=open.All(m=>shifts[Slot(key,m)]==n);
            string color=n==2?Ocean:Purple;
            var button=new Button{Name="AllShift"+n,Content=n+" shifts",MinHeight=32,FontSize=13,Margin=new Thickness(0,0,5,0),
                Padding=new Thickness(10,3,10,3),Background=Ink(all?color:"White"),Foreground=Ink(all?"White":color),
                ToolTip="Apply "+n+" shifts to "+resources[key]+" only. Fixed months stay unchanged."};
            AutomationProperties.SetName(button,"Apply "+n+" shifts to all months for "+resources[key]);
            button.Click+=delegate{ChangeShift(key,-1,n);};panel.Children.Add(button);
        }
        var hint=Label(open.Length==12?"This line only":"This line only   ·   Fixed months skipped",12,Muted);
        hint.Margin=new Thickness(6,0,0,0);panel.Children.Add(hint);
    }
    FrameworkElement MonthSwitch(int key,int month,int[] row){
        bool locked=FixedLimit(row,key);
        int count=shifts[Slot(key,month)],next=5-count;
        var slot=new Grid{Height=32,MaxWidth=58,Margin=new Thickness(3,0,3,6),VerticalAlignment=VerticalAlignment.Bottom};
        if(locked){
            var text=Label("Fixed",11,Muted,true);text.TextAlignment=TextAlignment.Center;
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
                    var replacement=Ui<Grid>("Plot").Children.OfType<Grid>().SelectMany(g=>g.Children.OfType<Button>()).FirstOrDefault(b=>b.Name==button.Name);
                    if(replacement!=null)replacement.Focus();
                }
            };
            slot.Children.Add(button);
        }
        return slot;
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
        int columns=w<470?3:w<750?6:12;
        double h=columns==12?218:154;
        const double head=27;
        for(int row=0;row<12/columns;row++)plot.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        plot.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(Math.Max(42,Num(top).Length*7+9))});
        for(int i=0;i<columns;i++)plot.ColumnDefinitions.Add(new ColumnDefinition());
        for(int row=0;row<12/columns;row++)for(int i=0;i<=4;i++){
            var tick=Label(Num(unit*(4-i)),12,Muted);
            double y=head+2+i*h/4;
            tick.Margin=new Thickness(0,y-8,6,0);tick.VerticalAlignment=VerticalAlignment.Top;tick.HorizontalAlignment=HorizontalAlignment.Right;
            Grid.SetRow(tick,row);plot.Children.Add(tick);
            var rule=new Border{Height=1,Background=Ink("#D9E2EB"),VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,y,0,0)};
            Grid.SetColumn(rule,1);Grid.SetRow(rule,row);Grid.SetColumnSpan(rule,columns);plot.Children.Add(rule);
        }
        for(int i=0;i<12;i++){
            int index=i;var v=year[i];var body=new StackPanel();
            var g=new Grid{Height=h+head};
            double sent=h*(double)(v.Sent/top);
            double cover=h*(double)(v.Cover/top)-(resourceBox.SelectedIndex==3?sent:0),peak=h*(double)(Math.Max(v.Need,v.Cap)/top);
            var bar=new StackPanel{MaxWidth=54,Margin=new Thickness(5,0,5,0),VerticalAlignment=VerticalAlignment.Bottom};
            bar.Children.Add(new Border{Height=Math.Max(0,peak-cover-sent),Background=Ink(v.Short>0?BarRed:BarGreen)});
            if(sent>0)bar.Children.Add(new Border{Height=sent,Background=Ink(Amber)});
            bar.Children.Add(new Border{Height=Math.Max(0,cover),Background=Ink(BarBlue)});
            g.Children.Add(bar);
            string tone=v.Short>0?Scarlet:v.Spare>0?Forest:Muted;
            string gap=v.Short>0?"["+Num(v.Short)+"]":v.Spare>0?"+"+Num(v.Spare):"";
            if(gap!="")g.Children.Add(BarLabel(gap,tone,peak+5));
            if(cover>=23||peak-cover>=23){
                double offset=(cover>=23?cover:peak)-22;
                var amount=BarLabel(Num(v.Need),"#071E39",offset);
                amount.Margin=new Thickness(6,0,6,offset);g.Children.Add(amount);
            }else g.Children.Add(BarLabel(Num(v.Need),Ocean,peak+24));
            body.Children.Add(g);
            var month=Label(months[i].Substring(0,3),14,i==m?Ocean:Navy,i==m);month.TextAlignment=TextAlignment.Center;
            month.Margin=new Thickness(0,8,0,5);body.Children.Add(month);
            string info=DetailsText(v,months[i])+"\n"+ShiftLabel(key,i);
            string title=months[i]+" · "+(v.Short>0?"Shortfall":v.Spare>0?"Surplus":"At capacity");
            string summary=Scope+" · "+ShiftLabel(key,i)+"\nDemand "+Num(v.Need)+"   ·   Capacity "+Num(v.Cap)+
                "\nCovered "+Num(v.Cover)+"   ·   "+v.Status+"\nUtilization "+v.Util+
                (v.Sent>0?"\nAutomatic transfer · South → North "+Num(v.Sent):"");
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
            var marker=new Border{Height=3,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(inset,y-1.5,inset,0),Background=Ink(Navy),IsHitTestVisible=false};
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
    void Table(Load[] loads,int selected,int month){
        Txt("TableTitle").Text="All lines · assigned load   /   "+months[month];
        var lines=Ui<StackPanel>("Lines");lines.Children.Clear();
        bool only=Ui<CheckBox>("Filter").IsChecked==true;
        var x=Adjusted(ParseRow(edits[month]));
        if(x[29]<0)lines.Children.Add(Label("H2 bought outside   ·   "+Num(x[5])+" required   ·   Limit unspecified",14,Muted));
        else if(!only||x[5]>x[29])lines.Children.Add(Label("H2 bought outside   ·   "+Num(x[5])+" required   ·   "+Num(x[29])+" limit   ·   "+new Load(x[5],x[29]).Status,15,x[5]>x[29]?Warn:Green,true));
        if(lines.Children.Count>0)((FrameworkElement)lines.Children[0]).Tag=14;
        if(only&&loads.All(v=>v.Gap>=0)){
            if(x[29]<0||x[5]<=x[29])lines.Children.Add(Label("No shortages against known limits this month.",16,Green,true));
            return;
        }
        for(int j=-1;j<loads.Length;j++){
            int index=j;
            bool header=j<0;
            var v=header?new Load():loads[j];
            if((header&&compact)||(!header&&only&&v.Gap>=0))continue;
            var values=header?new[]{"Resource","Load","Capacity","Utilization","Balance"}:
                new[]{resources[j],Num(v.demand),Num(v.capacity),v.Use,v.Status};
            var row=new Grid();
            if(compact){
                var p=new StackPanel();p.Children.Add(Label(values[0]+"   ·   "+values[4],15,v.Gap<0?Warn:Green,true));
                p.Children.Add(Label("Load "+values[1]+"   /   Capacity "+values[2]+"   /   "+values[3],14,Muted));row.Children.Add(p);
            }else{
                foreach(int w in new[]{29,14,14,23,20})row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)});
                for(int k=0;k<5;k++){
                    var text=Label(values[k],header?13:15,header?Muted:k==4?(v.Gap<0?Warn:Green):Dark,k==0||k==4);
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
        lines.Children.Add(Label("A assembly uses A6 equivalents. Bought-out volumes use supplier references. Open Breakdown for calculation details.",14,Muted));
    }
}
