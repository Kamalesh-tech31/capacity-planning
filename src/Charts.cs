using System;
using System.Linq;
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
    void Metric(string caption,string value,string color){
        var item=new StackPanel{Margin=new Thickness(0,3,8,6)};
        item.Children.Add(Label(caption,14,Muted));item.Children.Add(Label(value,compact?19:26,color,true));
        AddMetric(item,caption,color);
    }
    void ShowPlan(MonthPlan[] plans,int month){
        var p=plans[month];
        bool auto=third.IsChecked==true;
        Txt("PlanTitle").Text=months[month]+(auto?"   /   H assembly plan":"   /   H assembly baseline");
        Txt("Supply").Text=p.SupplyWarning;
        Txt("Supply").Visibility=p.SupplyWarning.Length>0?Visibility.Visible:Visibility.Collapsed;
        Txt("ShiftAdvice").Text=auto?p.ShiftText:"Extra shifts and transfers are off. Select Auto planning to compare.";
        var balance=Ui<UniformGrid>("Balance");
        balance.Children.Clear();
        string[] titles={"PNR gap at 2 shifts","Covered by shift 3","From South","North still short"};
        int[] numbers={p.BaseShort,p.BaseShort-p.Transfer-p.NorthShort,p.Transfer,p.NorthShort};
        for(int j=0;j<4;j++){
            var metric=new StackPanel{Margin=new Thickness(0,3,6,3)};
            metric.Children.Add(Label(titles[j],14,Muted));
            metric.Children.Add(Label(Num(numbers[j]),compact?20:26,j==3&&p.NorthShort>0?Warn:Dark,true));
            balance.Children.Add(metric);
        }
        Txt("Support").Text=String.Format("H North needs {0:N0} engines. PNR covers {1:N0} on {2} shifts.",p.North.Sum(),p.PnrBuilt.Sum(),String.IsNullOrWhiteSpace(edits[month][8])||p.Pnr>int.Parse(edits[month][8])?3:2);
        int southMissing=p.South.Sum()-p.SouthBuilt.Sum();
        Txt("South").Text=p.SouthText+(southMissing>0?"   ·   "+Num(southMissing)+" short in South":"");
        var strip=Ui<UniformGrid>("Coverage");strip.Children.Clear();
        for(int i=0;i<12;i++){
            var v=plans[i];int m=i;
            bool shortfall=v.NorthShort>0;
            string status=shortfall?Num(v.NorthShort)+" short":v.Transfer>0?"Via South":v.BaseShort>0||String.IsNullOrWhiteSpace(edits[i][8])?"3 shifts":"2 shifts";
            var body=new StackPanel();
            string color=i==month?"White":shortfall?Warn:Green;
            body.Children.Add(Label(months[i].Substring(0,3),14,color,true));
            body.Children.Add(Label(status,12,color,true));
            foreach(TextBlock text in body.Children)text.TextAlignment=TextAlignment.Center;
            string tip=months[i]+". "+v.NorthText+". "+v.ShiftText;
            var button=new Button{Content=body,Padding=new Thickness(1,5,1,5),Margin=new Thickness(2),
                Background=Ink(i==month?Dark:shortfall?"#FCE7DE":v.Transfer>0?"#D9EDF5":Pale),ToolTip=tip};
            AutomationProperties.SetName(button,(i==month?"Selected ":"")+tip);
            button.Click+=delegate{
                bool keyboard=button.IsKeyboardFocused;
                period.SelectedIndex=m;
                if(keyboard)strip.Children[m].Focus();
            };
            strip.Children.Add(button);
        }
    }
    void Draw(){
        if(source==null||invalid>=0||tab==1||tab==2||edits[11]==null)return;
        int month=period.SelectedIndex,key=Ui<ComboBox>("Line").SelectedIndex;
        if(key<0||month<0)return;
        var rows=edits.Select(ParseRow).ToArray();
        var plans=rows.Select(row=>new MonthPlan(row,third.IsChecked==true,orders)).ToArray();
        var x=rows[month];
        Txt("CategoryTotals").Text=Totals(rows)+"\n"+months[month]+"     LCV  "+Num(Lcv(x))+"     Auto  "+Num(AutoTotal(x))+"     PSB  "+Num(Psb(x))+"     Total  "+Num(Lcv(x)+AutoTotal(x)+Psb(x));
        Txt("Reference").Text="Reference only   ·   SPD engines "+Num(x[27])+" (FY "+Num(rows.Sum(r=>r[27]))+")   ·   SPD blocks "+Num(x[28])+" (FY "+Num(rows.Sum(r=>r[28]))+")"+
            "     /     H2 BOF   "+Num(x[5])+" required   ·   "+(x[29]<0?"limit unspecified":Num(x[29])+" limit")+
            (orders.Psb==null?"     /     Choose PSB priority in Edit inputs.":"");
        if(tab==3){Heatmap(plans);return;}
        if(tab==4){ComparePlans(month);return;}
        var all=plans.Select(p=>p.Lines).ToArray();
        ShowPlan(plans,month);
        CoverageRing(plans[month],key);
        var year=all.Select(row=>row[key]).ToArray();
        var current=year[month];
        string units=key==5||key==6?"A6 equivalents":key>=11&&key<=12?"supplier reference units":"engines";
        Txt("Hint").Text=months[month]+"   ·   "+units+"   ·   Select a month to explore";
        Ui<UniformGrid>("Metrics").Children.Clear();
        Metric(key==3||key==4?"Assigned load":"Demand",Num(current.demand),Dark);Metric(key>=11&&key<=12?"BOF reference":"Capacity",Num(current.capacity),Dark);
        Metric("Utilization",current.Use,Dark);
        Metric(current.Gap<0?"Shortage":"Spare capacity",Num(Math.Abs(current.Gap)),current.Gap<0?Warn:Green);
        var below=year.Where(v=>v.Gap<0).ToArray();
        int first=Array.FindIndex(year,v=>v.Gap<0);
        Txt("Insight").Text=first<0?"Demand stays within capacity in all 12 months.":
            String.Format("First shortage in {0}    ·    {1} of 12 months over capacity    ·    {2} {3} short across those months",months[first],below.Length,Num(-below.Sum(v=>v.Gap)),units);
        Txt("Insight").Foreground=Ink(first<0?Green:Warn);
        Chart(year,month);
        Table(all[month],key,month);
    }
    void Chart(Load[] year,int month){
        var plot=Ui<Grid>("Plot");plot.Children.Clear();plot.ColumnDefinitions.Clear();
        if(compact){
            var tiles=new UniformGrid{Columns=Ui<StackPanel>("Page").ActualWidth<425?2:3};
            plot.Children.Add(tiles);
            decimal scale=Math.Max(1,year.Max(v=>Math.Max(v.capacity,v.demand)));
            for(int i=0;i<12;i++){
                var pane=new StackPanel();
                pane.Children.Add(Label(months[i],14,Dark,true));
                pane.Children.Add(Meter(year[i],scale));
                pane.Children.Add(Label(year[i].Status,13,year[i].Gap<0?Warn:Green,true));
                tiles.Children.Add(MonthButton(pane,year[i],i,i==month));
            }
            return;
        }
        const int height=160;
        decimal max=Math.Max(1,year.Max(v=>Math.Max(v.demand,v.capacity)));
        decimal step=Math.Max(1m,(decimal)Math.Pow(10,Math.Floor(Math.Log10((double)max)) - 1));
        decimal top=Math.Ceiling(max*1.14m/(step*4))*step*4;
        plot.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        for(int i=0;i<12;i++)plot.ColumnDefinitions.Add(new ColumnDefinition());
        for(int i=0;i<=4;i++){
            var tick=Label(Num(top*(4-i)/4),12,Muted);tick.Margin=new Thickness(0,i*40,8,0);
            tick.VerticalAlignment=VerticalAlignment.Top;tick.HorizontalAlignment=HorizontalAlignment.Right;
            plot.Children.Add(tick);
            var rule=new Border{Height=1,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,i*40+8,0,0),Background=Ink("#DBE5E8")};
            Grid.SetColumn(rule,1);Grid.SetColumnSpan(rule,12);plot.Children.Add(rule);
        }
        for(int i=0;i<12;i++){
            Load v=year[i];
            var pane=new StackPanel();
            var g=new Grid{Height=height,Margin=new Thickness(0,6,0,0)};
            var bar=new StackPanel{MaxWidth=44,Margin=new Thickness(6,0,6,0),VerticalAlignment=VerticalAlignment.Bottom};
            if(v.Gap<0)bar.Children.Add(new Border{Height=(double)(-v.Gap/top)*height,Background=Ink("#D55529"),CornerRadius=new CornerRadius(4,4,0,0)});
            bar.Children.Add(new Border{Height=(double)(Math.Min(v.demand,v.capacity)/top)*height,Background=Ink(i==month?"#005953":"#13877C"),
                CornerRadius=v.Gap<0?new CornerRadius():new CornerRadius(4,4,0,0)});
            g.Children.Add(bar);
            g.Children.Add(new Border{Height=3,Background=Ink(Dark),Margin=new Thickness(-2,0,-2,(double)(v.capacity/top)*height-1),VerticalAlignment=VerticalAlignment.Bottom});
            if(v.Gap<0){
                var excess=Label(Num(-v.Gap),12,Warn,true);
                excess.HorizontalAlignment=HorizontalAlignment.Center;excess.VerticalAlignment=VerticalAlignment.Bottom;
                excess.Margin=new Thickness(0,0,0,(double)(v.demand/top)*height+2);
                if(excess.Text.Length<=5)g.Children.Add(excess);
            }
            pane.Children.Add(g);
            var label=Label(months[i].Substring(0,3),14,v.Gap<0?Warn:i==month?Green:Dark,i==month||v.Gap<0);
            label.Margin=new Thickness(0,8,0,6);label.TextAlignment=TextAlignment.Center;pane.Children.Add(label);
            var b=MonthButton(pane,v,i,i==month);Grid.SetColumn(b,i+1);plot.Children.Add(b);
        }
    }
    Button MonthButton(StackPanel content,Load v,int m,bool selected){
        string text=months[m]+"   ·   Load "+Num(v.demand)+"   /   Capacity "+Num(v.capacity)+"   ·   "+v.Status;
        var button=new Button{Content=content,ToolTip=text,Background=Ink(selected?Pale:"Transparent"),Padding=new Thickness(compact?5:0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        AutomationProperties.SetName(button,(selected?"Selected ":"")+text);
        button.Click+=delegate{
            if(period.SelectedIndex==m)return;
            bool focused=button.IsKeyboardFocused;
            period.SelectedIndex=m;
            if(focused){
                var plot=Ui<Grid>("Plot");var buttons=compact?((UniformGrid)plot.Children[0]).Children:plot.Children;
                buttons.OfType<Button>().ElementAt(m).Focus();
            }
        };
        return button;
    }
    static Grid Meter(Load v,decimal scale){
        var g=new Grid{Height=9,Background=Ink("#E4ECEE"),Margin=new Thickness(0,6,0,6),VerticalAlignment=VerticalAlignment.Center};
        foreach(decimal amt in new[]{Math.Min(v.demand,v.capacity),Math.Max(0,-v.Gap),scale-v.demand})
            g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength((double)amt,GridUnitType.Star)});
        g.Children.Add(new Border{Background=Ink("#13877C")});
        var over=new Border{Background=Ink("#D55529")};Grid.SetColumn(over,1);g.Children.Add(over);
        return g;
    }
    void Table(Load[] loads,int selected,int month){
        Txt("TableTitle").Text="Line capacity   /   "+months[month];
        var lines=Ui<StackPanel>("Lines");lines.Children.Clear();
        bool only=Ui<CheckBox>("Filter").IsChecked==true;
        var x=ParseRow(edits[month]);
        if(x[29]<0)lines.Children.Add(Label("H2 bought outside   ·   "+Num(x[5])+" required   ·   Limit unspecified",14,Muted));
        else if(!only||x[5]>x[29])lines.Children.Add(Label("H2 bought outside   ·   "+Num(x[5])+" required   ·   "+Num(x[29])+" limit   ·   "+new Load(x[5],x[29]).Status,15,x[5]>x[29]?Warn:Green,true));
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
            var btn=new Button{Content=row,Padding=new Thickness(10,4,10,4),Background=Ink(j==selected?Pale:"White"),HorizontalContentAlignment=HorizontalAlignment.Stretch};
            AutomationProperties.SetName(btn,"Show "+values[0]+". Load "+values[1]+", capacity "+values[2]+", "+values[4]);
            btn.Click+=delegate{var line=Ui<ComboBox>("Line");line.SelectedIndex=index;Viewport.ScrollToTop();line.Focus();};
            lines.Children.Add(btn);
        }
        lines.Children.Add(Label("A assembly uses A6 equivalents. Bought-out volumes use supplier references. See Breakdown for H priorities and PSB assembly.",14,Muted));
    }
}


