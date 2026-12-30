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
    static readonly string[] navIds={"Overview","Inputs","Details","Annual","CompareNav"};
    static readonly string[] navTitles={"Dashboard","Edit inputs","Breakdown","Annual heatmap","Compare plans"};
    static readonly string[] pages={"Summary","Editor","Report","Year","Compare"};
    static readonly string[] glyphs={
        "M2,2 H9 V9 H2 Z M13,2 H20 V9 H13 Z M2,13 H9 V20 H2 Z M13,13 H20 V20 H13 Z",
        "M2,5 H8 M12,5 H20 M2,16 H13 M17,16 H20 M8,2 H12 V8 H8 Z M13,13 H17 V19 H13 Z",
        "M2,3 H20 V19 H2 Z M2,8 H20 M2,13.5 H20 M9,8 V19",
        "M2,4 H20 V20 H2 Z M2,9 H20 M6,1 V6 M16,1 V6 M7,13 H9 M13,13 H15 M7,16 H9 M13,16 H15",
        "M2,6 H20 L15,1 M20,16 H2 L7,21",
        "M2,11 H20 M11,2 V20",
        "M2,20 V13 H6 V20 Z M9,20 V8 H13 V20 Z M16,20 V2 H20 V20 Z",
        "M2,11 A9,9 0 1 0 20,11 A9,9 0 1 0 2,11 M11,11 L15,6",
        "M11,2 L21,20 H1 Z M11,8 V13 M11,16 V17",
        "M2,11 A9,9 0 1 0 20,11 A9,9 0 1 0 2,11 M6,11 L10,15 16,8"
    };
    static UIElement Symbol(int icon,string color){
        var canvas=new Canvas{Width=22,Height=22,VerticalAlignment=VerticalAlignment.Center};
        canvas.Children.Add(new Path{Data=Geometry.Parse(glyphs[icon]),Stroke=Ink(color),StrokeThickness=1.65,
            StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        return canvas;
    }
    bool collapsed,smallWindow;
    int heatColumns=12;
    void BuildNavigation(){
        var nav=Ui<StackPanel>("Nav");
        for(int i=0;i<navIds.Length;i++){
            int id=i;var b=Btn(navIds[i]);
            b.ToolTip=navTitles[i]+"   Ctrl+"+(i+1);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
            var content=new StackPanel{Orientation=Orientation.Horizontal};
            content.Children.Add(Symbol(i,"#D7E8F3"));
            content.Children.Add(new TextBlock{Text=navTitles[i],Margin=new Thickness(12,0,0,0),Foreground=Ink("White"),FontSize=15});
            b.Content=content;
            AutomationProperties.SetName(b,navTitles[i]);
            b.Click+=delegate{Navigate(id);};
        }
        Btn("Menu").Click+=delegate{collapsed=!collapsed;LayoutRail();};
        PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            int i=(int)e.Key-(int)Key.D1;
            if(Keyboard.Modifiers==ModifierKeys.Control&&i>=0&&i<navIds.Length&&source!=null){
                Navigate(i);Btn(navIds[i]).Focus();e.Handled=true;
            }
        };
        root.SizeChanged+=delegate{LayoutRail();};
        Ui<Border>("Bar").SizeChanged+=delegate(object o,SizeChangedEventArgs e){
            var w=e.NewSize.Width;
            Txt("Fiscal").Visibility=w>=706?Visibility.Visible:Visibility.Collapsed;
            Txt("Fiscal").Width=Math.Max(0,w-554);
            period.Margin=new Thickness(0,0,w<360?2:12,0);
            third.Margin=new Thickness(0,0,w<360?0:14,0);
        };
        Ui<StackPanel>("Page").SizeChanged+=delegate(object o,SizeChangedEventArgs e){
            double w=e.NewSize.Width;
            Ui<UniformGrid>("Fields").Columns=w>990?3:w>660?2:1;
            Ui<UniformGrid>("Metrics").Columns=w>716?4:2;
            Ui<UniformGrid>("Balance").Columns=w>740?4:2;
            Ui<UniformGrid>("Coverage").Columns=w>=940?12:w>=528?6:w>=340?4:2;
            bool split=w>=888;
            var card=Ui<Border>("RingCard");
            card.Width=split?Math.Min(330,w*.295):Double.NaN;
            card.Margin=new Thickness(split?14:0,0,0,14);
            Grid.SetColumn(card,split?1:0);Grid.SetRow(card,split?0:1);
            compact=w<610;
            heatColumns=w>=880?12:w>=510?6:w>=365?3:2;
            Ui<WrapPanel>("Legend").Visibility=compact?Visibility.Collapsed:Visibility.Visible;
            Draw();
        };
        LayoutRail();
    }
    void LayoutRail(){
        double w=root.ActualWidth>0?root.ActualWidth:Width;
        smallWindow=w<706;
        bool slim=collapsed||w<1130;
        var rail=Ui<Border>("Rail");
        DockPanel.SetDock(rail,smallWindow?Dock.Top:Dock.Left);rail.Width=smallWindow?Double.NaN:slim?72:208;
        var nav=Ui<StackPanel>("Nav");
        nav.Orientation=smallWindow?Orientation.Horizontal:Orientation.Vertical;
        ((StackPanel)nav.Parent).Margin=smallWindow?new Thickness(6,3,6,3):new Thickness(10,14,10,14);
        Btn("Menu").Visibility=w<1130?Visibility.Collapsed:Visibility.Visible;
        Ui<StackPanel>("Logo").Visibility=smallWindow?Visibility.Collapsed:Visibility.Visible;
        Ui<StackPanel>("Local").Visibility=Txt("Brand").Visibility=slim?Visibility.Collapsed:Visibility.Visible;
        Ui<StackPanel>("Page").Margin=smallWindow?new Thickness(10):new Thickness(22,18,22,24);
        for(int i=0;i<navIds.Length;i++){
            var b=Btn(navIds[i]);
            b.Margin=new Thickness(0,!smallWindow&&i==3?20:2,0,2);
            b.Padding=new Thickness(12,7,10,7);
            ((StackPanel)b.Content).Children[1].Visibility=slim?Visibility.Collapsed:Visibility.Visible;
        }
        ModeText();
    }
    void ModeText(){
        string mode=tab==4?"Baseline and auto":third.IsChecked==true?"Auto plan":"Baseline";
        Txt("PageMode").Text=months[period.SelectedIndex]+"   /   "+mode;
        if(Ui<StackPanel>("Local").Visibility!=Visibility.Visible)Txt("PageMode").Text+="   ·   "+Txt("Source").Text+(dirty?"   ·   Temporary edits":"");
    }
    void SwitchPage(){
        for(int i=0;i<pages.Length;i++){
            bool selected=tab==i;
            var b=Btn(navIds[i]);
            b.IsEnabled=source!=null;
            b.Background=Ink(selected?"#17645F":"Transparent");
            b.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
            AutomationProperties.SetItemStatus(b,selected?"Current page":"");
            bool visible=selected&&source!=null&&(i==1||invalid<0);
            Ui<FrameworkElement>(pages[i]).Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        }
        Txt("PageTitle").Text=tab==0?"Capacity overview":navTitles[tab];
        Txt("Draft").Text=dirty?"Temporary edits":"";
        third.Visibility=tab==4?Visibility.Collapsed:Visibility.Visible;
        ModeText();
    }
    void AddMetric(StackPanel item,string caption,string color){
        var metrics=Ui<UniformGrid>("Metrics");int i=metrics.Children.Count;
        string[] colors={"#1A67B2",Green,"#226680",color};
        string[] fills={"#E9F3FF",Pale,"#E8F3F8",color==Warn?"#FFEDE4":Pale};
        var cell=new DockPanel{Margin=new Thickness(2,2,6,2)};
        var icon=new Border{Background=Ink(fills[i]),CornerRadius=new CornerRadius(9),Child=Symbol(i==0?6:i==1?2:i==2?7:color==Warn?8:9,colors[i]),
            Padding=new Thickness(9),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)};
        DockPanel.SetDock(icon,Dock.Left);
        if(Ui<StackPanel>("Page").ActualWidth>=370)cell.Children.Add(icon);
        cell.Children.Add(item);metrics.Children.Add(cell);
    }
    static Point OnRing(double fraction){
        double a=fraction*2*Math.PI;
        return new Point(77+66*Math.Sin(a),77-66*Math.Cos(a));
    }
    void CoverageRing(MonthPlan p,int key){
        var load=p.Lines[key];
        int total=key==3?p.North.Sum():(int)load.demand;
        int missing=key==3?p.NorthShort:(int)Math.Max(0,-load.Gap);
        int[] amounts={total-missing,0,missing};
        string[] labels={"Covered","From South","Still short"};
        if(key==3){
            amounts[0]=p.PnrBuilt.Sum();amounts[1]=p.Transfer;labels[0]="Built at PNR";
        }else if(key==4){
            amounts[0]=p.SouthBuilt.Sum();amounts[1]=p.Transfer;labels[0]="For South";labels[1]="For North";
        }
        string[] colors={"#087E74","#3675C5","#D55529"};
        Txt("RingTitle").Text=key==3?"H North coverage":key==4?"H South allocation":key>=11&&key<=12?"Supply reference":"Load coverage";
        Txt("RingCaption").Text=Num(total)+(key==5||key==6?" A6-equivalent slots":key==4?" engines assigned":" engines required");
        Txt("Covered").Text=total==0?"—":((total-missing)/(decimal)total).ToString("0.#%");
        var ring=Ui<Canvas>("Donut");ring.Children.Clear();
        ring.Children.Add(new Ellipse{Width=154,Height=154,StrokeThickness=22,Stroke=Ink("#EDF2F5")});
        var legend=Ui<StackPanel>("Shares");legend.Children.Clear();
        double start=0;
        for(int i=0;i<3;i++){
            if(i==1&&key!=3&&key!=4)continue;
            double part=total==0?0:amounts[i]/(double)total;
            if(part>0){
                var fig=new PathFigure{StartPoint=OnRing(start),IsFilled=false};
                fig.Segments.Add(new ArcSegment(OnRing(start+Math.Min(.999999,part)),new Size(66,66),0,part>.5,SweepDirection.Clockwise,true));
                var arc=new Path{Stroke=Ink(colors[i]),StrokeThickness=22,Data=new PathGeometry(new[]{fig}),ToolTip=labels[i]+"   "+Num(amounts[i])};
                ring.Children.Add(arc);start+=part;
            }
            var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
            row.Children.Add(new Ellipse{Width=10,Height=10,Fill=Ink(colors[i]),Margin=new Thickness(0,0,8,0)});
            row.Children.Add(Label(labels[i],14,Muted));
            var count=Label(Num(amounts[i]),14,Dark,true);count.TextAlignment=TextAlignment.Right;
            row.Children.Add(count);legend.Children.Add(row);
        }
    }
}

public partial class Planner {
    void OpenLine(int line,int month){
        period.SelectedIndex=month;
        var selector=Ui<ComboBox>("Line");
        selector.SelectedIndex=line;
        Navigate(0);selector.Focus();
    }
    void Heatmap(MonthPlan[] plans){
        var panel=Ui<StackPanel>("Heat");panel.Children.Clear();
        panel.Children.Add(Label("Monthly capacity by resource",20,Dark,true));
        panel.Children.Add(Label("Select a month to inspect the line. Green cells meet demand. Orange cells show a shortage. BOF uses supply references.",14,Muted));
        for(int start=0;start<12;start+=heatColumns){
            var grid=new Grid{Margin=new Thickness(0,12,0,10)};
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(heatColumns<=3?112:175)});
            for(int j=0;j<heatColumns;j++)grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            for(int j=0;j<heatColumns;j++){
                var title=Label(months[start+j].Substring(0,3),14,Muted,true);
                title.TextAlignment=TextAlignment.Center;Grid.SetColumn(title,j+1);grid.Children.Add(title);
            }
            for(int r=0;r<resources.Length;r++){
                int line=r;
                grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
                var label=Label(resources[r],14,Dark,true);Grid.SetRow(label,r+1);grid.Children.Add(label);
                for(int j=0;j<heatColumns;j++){
                    int m=start+j;
                    Load v=plans[m].Lines[r];
                    string text=resources[r]+", "+months[m]+", load "+Num(v.demand)+", capacity "+Num(v.capacity)+", "+v.Status;
                    string display=v.capacity==0?(v.demand==0?"Idle":"Short"):v.Gap==0?"Full":v.Use;
                    var tile=new Button{ToolTip=text,Content=Label(display,12,v.Gap<0?Warn:Green,true),
                        Background=Ink(v.Gap<0?"#FFE1D2":v.Gap==0?"#B9E5DE":Pale),Padding=new Thickness(1),Margin=new Thickness(2)};
                    AutomationProperties.SetName(tile,text);
                    tile.Click+=delegate{OpenLine(line,m);};
                    Grid.SetRow(tile,r+1);Grid.SetColumn(tile,j+1);grid.Children.Add(tile);
                }
            }
            panel.Children.Add(grid);
        }
    }
    void ComparePlans(int month){
        var panel=Ui<StackPanel>("Comparison");panel.Children.Clear();
        int[] x=ParseRow(edits[month]);
        var baseline=new MonthPlan(x,false,orders);var auto=new MonthPlan(x,true,orders);
        panel.Children.Add(Label("Monthly shortage comparison",20,Dark,true));
        panel.Children.Add(Label("Both plans use the same inputs. The baseline uses two shifts where supplied without transfers.",15,Muted));
        Section(panel,"H assembly + test");
        panel.Children.Add(Label(auto.NorthText,16,Dark,true));
        panel.Children.Add(Label(auto.SouthText,14,Muted));
        panel.Children.Add(Label(auto.ShiftText,15,Green,true));
        if(auto.SupplyWarning.Length>0)panel.Children.Add(Label(auto.SupplyWarning,14,Warn,true));
        Section(panel,"Shortage by resource");
        panel.Children.Add(Label("A assembly uses whole A6-equivalent slots. Select a row to explore the resource on the dashboard.",14,Muted));
        for(int r=-1;r<resources.Length;r++){
            int id=r;
            if(compact&&id<0)continue;
            decimal before=id<0?0:Math.Max(0,-baseline.Lines[id].Gap);
            decimal after=id<0?0:Math.Max(0,-auto.Lines[id].Gap);
            var values=id<0?new[]{"Resource","Baseline","Auto plan","Reduction"}:new[]{resources[id],Num(before),Num(after),Num(before-after)};
            Grid row=new Grid();
            if(compact){
                var item=new StackPanel();item.Children.Add(Label(values[0],15,Dark,true));
                item.Children.Add(Label("Baseline "+values[1]+"  /  Auto "+values[2]+"  /  Reduction "+values[3],14,after>0?Warn:Muted));row.Children.Add(item);
            }else{
                foreach(int w in new[]{37,21,21,21})row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)});
                for(int k=0;k<4;k++){
                    var value=Label(values[k],id<0?13:15,id<0?Muted:k==2&&after>0?Warn:k==3&&after<before?Green:Dark,k!=1);
                    value.TextAlignment=k==0?TextAlignment.Left:TextAlignment.Right;Grid.SetColumn(value,k);row.Children.Add(value);
                }
            }
            if(id<0){row.Margin=new Thickness(12,14,12,8);panel.Children.Add(row);continue;}
            var button=new Button{Content=row,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(10,3,10,3),Background=Ink(id%2==0?"#F3F7F9":"White")};
            AutomationProperties.SetName(button,values[0]+", baseline shortage "+values[1]+", auto shortage "+values[2]+", reduction "+values[3]);
            button.Click+=delegate{OpenLine(id,month);};panel.Children.Add(button);
        }
    }
}
