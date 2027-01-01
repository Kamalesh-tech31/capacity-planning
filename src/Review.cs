using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

public partial class Planner {
    static int[] ParseRow(string[] row){
        var x=new int[fields.Length];
        for(int i=0;i<x.Length;i++){
            if(String.IsNullOrWhiteSpace(row[i])&&!demandFields.Contains(i)){x[i]=-1;continue;}
            if(!Valid(row[i]))throw new InvalidDataException(fields[i]+" requires whole units from 0 to 9,999,999.");
            x[i]=int.Parse(row[i],CultureInfo.InvariantCulture);
        }
        ValidateLimits(x);
        return x;
    }
    static readonly int[][] permutations={new[]{0,1,2},new[]{0,2,1},new[]{1,0,2},new[]{1,2,0},new[]{2,0,1},new[]{2,1,0}};
    int[][] parsedDemand,parsedInputs;
    readonly System.Collections.Generic.Dictionary<string,string> importTrace=new System.Collections.Generic.Dictionary<string,string>();
    static string Totals(int[][] data){
        int l=data.Sum(row=>Lcv(row)),a=data.Sum(row=>AutoTotal(row)),p=data.Sum(row=>Psb(row));
        return "FY27     LCV  "+Num(l)+"     Auto  "+Num(a)+"     PSB  "+Num(p)+"     Total  "+Num(l+a+p);
    }
    static string[] PreviewLabels={
        "LCV","Auto","PSB","Total engines","Reference · SPD engines","Reference · SPD blocks",
        "Machining · P15","Machining · ZD30","BOF · H2","BOF · H4","Machining · H6 2V","Machining · H6 4V","BOF · A4","Machining · A6",
        "Assembly · Auto H North","Assembly · Auto H South","Assembly · A North (slots)","Assembly · A South (slots)","Assembly · PSB H1"};
    static int[] PreviewValues(int[] x){
        int n=Split(x).Sum();
        return new[]{Lcv(x),AutoTotal(x),Psb(x),Lcv(x)+AutoTotal(x)+Psb(x),x[27],x[28],
            x[16]+x[25],Zd(x),x[5],x[0]+x[6],x[1]+x[7],x[2],x[3],x[4]+x[24],
            n,x[0]+x[1]+x[2]-n,Equivalent(x,true),Equivalent(x,false),Psb(x)};
    }
    static Grid ReviewTable(TabControl tabs,string title){
        var g=new Grid{Margin=new Thickness(10)};
        g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(214)});
        for(int i=0;i<12;i++)g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(82)});
        tabs.Items.Add(new TabItem{Header=title,Padding=new Thickness(14,8,14,8),Content=EnableScrolling(new ScrollViewer{
            HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=g})});
        ReviewLine(g,"FY 2026–27",m=>Label(months[m],13,Ocean,true));
        return g;
    }
    static void ReviewLine(Grid grid,string title,Func<int,FrameworkElement> create){
        int r=grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(34)});
        for(int m=-1;m<12;m++){
            var element=m<0?Label(title,14,Dark,true):create(m);
            if(r%2==1&&element is TextBlock)((TextBlock)element).Background=Ink("#F0F6F8");
            Grid.SetRow(element,r);Grid.SetColumn(element,m+1);grid.Children.Add(element);
        }
    }
    bool Review(int[][] data,string file,string note,int side=0){
        var window=BuildReview(data,file,note,side);
        window.Owner=this;
        return window.ShowDialog()==true;
    }
    Window BuildReview(int[][] data,string file,string note,int side=0){
        var window=new Window{Title="Review import",WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=Math.Min(1300,SystemParameters.WorkArea.Width),Height=Math.Min(900,SystemParameters.WorkArea.Height),
            Background=Ink("#F5F8FA"),FontFamily=FontFamily,FontSize=15};
        var panel=new DockPanel{Background=Ink("#F4F7FA"),LastChildFill=true};
        foreach(Type type in new[]{typeof(Button),typeof(ComboBox)})panel.Resources.Add(type,root.Resources[type]);
        window.Content=panel;
        var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);panel.Children.Add(head);
        head.Children.Add(Label("Review   /   "+file,21,Dark,true));
        head.Children.Add(Label(note,14,Muted));
        bool capacityOnly=side==2;
        if(Practice&&side==1)head.Children.Add(Tile(Label("Practice capacity   /   These limits are fictional.",14,"#824209",true),"#FFF0CF",8));
        head.Margin=new Thickness(20,18,20,14);
        var footer=new DockPanel{Margin=new Thickness(20,12,20,16)};
        DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
        var apply=new Button{Name="ApplyPlan",Content="Apply plan",Padding=new Thickness(22,10,22,10),Background=Ink(Ocean),Foreground=Ink("White")};
        var cancel=new Button{Content="Cancel",IsCancel=true,Padding=apply.Padding,Margin=new Thickness(8,0,0,0)};
        foreach(var b in new[]{cancel,apply}){DockPanel.SetDock(b,Dock.Right);footer.Children.Add(b);}
        var status=Label("",14,Muted);footer.Children.Add(status);
        var tabs=new TabControl{Margin=new Thickness(18,0,18,0),BorderBrush=Ink(Divider),ItemContainerStyle=(Style)root.Resources["ReviewTab"]};panel.Children.Add(tabs);
        var summary=ReviewTable(tabs,"Monthly totals");
        var demand=ReviewTable(tabs,"Edit demand");
        var cap=ReviewTable(tabs,"Edit capacity");
        if(side==3){((TabItem)tabs.Items[1]).Header="Demand preview";((TabItem)tabs.Items[2]).Header="Capacity preview";}
        if(side==2)((TabItem)tabs.Items[1]).Header="Current demand";
        if(side==1)((TabItem)tabs.Items[2]).Header="Current capacity";
        var overview=new StackPanel{Margin=new Thickness(16)};
        var overviewPage=new TabItem{Header="Demand overview",Padding=new Thickness(14,8,14,8),Content=EnableScrolling(new ScrollViewer{Content=overview,VerticalScrollBarVisibility=ScrollBarVisibility.Auto})};
        var trace=new StackPanel{Margin=new Thickness(14)};
        var monthPick=new ComboBox{ItemsSource=months,SelectedIndex=0,Height=36,Width=156,HorizontalAlignment=HorizontalAlignment.Left};
        AutomationProperties.SetName(monthPick,"Check month");
        var audit=new StackPanel();trace.Children.Add(monthPick);trace.Children.Add(audit);
        if(!capacityOnly){
            tabs.Items.Insert(0,overviewPage);
            tabs.Items.Add(new TabItem{Header="Source check",Padding=new Thickness(14,8,14,8),Content=EnableScrolling(new ScrollViewer{Content=trace,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto})});
            tabs.SelectedIndex=0;
        }else tabs.SelectedIndex=2;
        var cells=new TextBlock[PreviewLabels.Length,12];
        for(int i=0;i<PreviewLabels.Length;i++){
            int k=i;
            ReviewLine(summary,PreviewLabels[i],m=>cells[k,m]=Label("",14,Dark,k==3));
        }
        var raw=data.Select(row=>row.Select(n=>n<0?"":n.ToString()).ToArray()).ToArray();
        int[][] checkedRows=null;
        Action refresh=()=>{
            int month=0;checkedRows=null;
            try{
                var temp=new int[12][];
                for(;month<12;month++)temp[month]=ParseRow(raw[month]);
                for(int m=0;m<12;m++){
                    int[] v=PreviewValues(temp[m]);
                    for(int k=0;k<v.Length;k++)cells[k,m].Text=Num(v[k]);
                }
                bool edited=temp.Where((row,m)=>!row.SequenceEqual(data[m])).Any();
                overview.Children.Clear();audit.Children.Clear();
                if(!capacityOnly){
                    int original=data.Sum(x=>AutoTotal(x)+Lcv(x)+Psb(x));
                    int next=temp.Sum(x=>AutoTotal(x)+Lcv(x)+Psb(x));
                    var annual=new UniformGrid{Columns=4,Margin=new Thickness(0,0,0,14)};
                    annual.Children.Add(Tile(Figure("FY 2026–27",Num(next),"Planning engines",Navy,24),"#E3EDFD"));
                    int[] totals={temp.Sum(x=>AutoTotal(x)),temp.Sum(x=>Lcv(x)),temp.Sum(x=>Psb(x))};
                    for(int j=0;j<3;j++)annual.Children.Add(Tile(Figure(new[]{"Auto","LCV","PSB"}[j],Num(totals[j]),next==0?"—":((decimal)totals[j]/next).ToString("0.0%")+" of plan",MixColors[j],24),new[]{"#E5F0FF","#DFF5F0","#F0EDFF"}[j]));
                    overview.Children.Add(annual);
                    overview.Children.Add(Label("Monthly demand by planning category",17,Navy,true));
                    overview.Children.Add(DemandChart(temp));
                    bool deck=importTrace.ContainsKey("Summary/GRANDTOTAL");
                    int spd=data.Sum(x=>x[27]);
                    overview.Children.Add(Tile(Label((deck?"PowerPoint totals reconciled   ·   "+Num(original+spd)+" total  −  "+Num(spd)+" SPD  =  ":"12 valid months   ·   ")+Num(original)+" parsed engines"+(edited?"     →     "+Num(next)+" after edits":""),15,Forest,true),"#E2F5EC",12));
                    overview.Children.Add(Tile(Label("PSB A6 → Auto     /     PSB P15 and all ZD30 → LCV     /     PSB H2, H4 and H6 → PSB\nUse Source check to compare the parsed and proposed values by month.",14,Navy),"#EFF5FC",12));
                    int selected=monthPick.SelectedIndex;
                    if(selected>=0)TraceDemand(audit,data[selected],temp[selected],deck,selected);
                }
                status.Foreground=Ink(edited?Warn:Muted);
                status.Text=edited?"Edited scenario. Original total was "+Num(data.Sum(x=>Lcv(x)+AutoTotal(x)+Psb(x)))+". Source files remain unchanged.":
                    "Blank shift limits are unavailable. Hover for original values.";
                checkedRows=temp;
            }catch(InvalidDataException ex){
                foreach(var c in cells)c.Text="—";
                overview.Children.Clear();audit.Children.Clear();overview.Children.Add(Label("Correct the highlighted input to refresh totals.",16,Warn,true));status.Text=months[month]+"   "+ex.Message;status.Foreground=Ink(Warn);
            }
            apply.IsEnabled=checkedRows!=null;
        };
        foreach(int k in demandFields.Concat(limits.SelectMany(l=>new[]{l.Two,l.Three}).Where(i=>i>=0))){
            int index=k;
            string caption=FieldTitle(k);
            ReviewLine(demandFields.Contains(k)?demand:cap,caption,m=>{
                string old=raw[m][index];
                var edit=new TextBox{Background=Ink(m<ActualMonths(pendingKind)&&demandFields.Contains(index)?"#E1EFF9":"White"),IsReadOnly=(m<ActualMonths(pendingKind)&&demandFields.Contains(index))||side==3||(side==2&&demandFields.Contains(index))||(side==1&&!demandFields.Contains(index)),Name="Field"+index+"Month"+m,Text=old,Margin=new Thickness(1),Padding=new Thickness(4,0,4,0),TextAlignment=TextAlignment.Right,
                    VerticalContentAlignment=VerticalAlignment.Center,ToolTip=caption+"  /  "+months[m]+"  /  Original   "+(old==""?"Unspecified":old)};
                AutomationProperties.SetName(edit,caption+" "+months[m]);
                edit.TextChanged+=delegate{
                    raw[m][index]=edit.Text;edit.Background=Ink(edit.Text==old?"White":"#FFF1D8");refresh();
                };
                return edit;
            });
        }
        monthPick.SelectionChanged+=delegate{refresh();};
        apply.Click+=delegate{
            if(checkedRows==null)return;
            parsedInputs=CopyPlan(data);parsedDemand=capacityOnly?null:parsedInputs;
            for(int m=0;m<12;m++)data[m]=checkedRows[m];
            window.DialogResult=true;
        };
        refresh();
        return window;
    }
    static readonly string[] MixColors={"#185FAF","#087F78","#7252B7"};
    static FrameworkElement DemandChart(int[][] data){
        var graph=new UniformGrid{Columns=12,Margin=new Thickness(0,14,0,15)};
        double peak=Math.Max(1,data.Max(x=>AutoTotal(x)+Lcv(x)+Psb(x)));
        for(int m=0;m<12;m++){
            var x=data[m];int[] mix={AutoTotal(x),Lcv(x),Psb(x)};
            var column=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(2,0,2,0),
                ToolTip=months[m]+"\nAuto  "+Num(mix[0])+"\nLCV  "+Num(mix[1])+"\nPSB  "+Num(mix[2])};
            column.Children.Add(BarLabel(Num(mix.Sum()),Navy,4));
            for(int j=2;j>=0;j--)column.Children.Add(new Border{Height=162*mix[j]/peak,MaxWidth=56,Background=Ink(MixColors[j])});
            column.Children.Add(BarLabel(months[m].Substring(0,3),Muted,0));graph.Children.Add(column);
        }
        return graph;
    }
    static Border DetailLine(string[] values,int[] widths,bool header,bool alternate=false,bool changed=false){
        var grid=new Grid();
        for(int i=0;i<values.Length;i++){
            grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(widths[i],GridUnitType.Star)});
            var t=Label(values[i],13,header?"White":changed?("#874300"):Navy,header||i==0||changed);
            t.Margin=new Thickness(8,7,4,7);Grid.SetColumn(t,i);grid.Children.Add(t);
        }
        return new Border{Child=grid,Background=Ink(header?Navy:changed?"#FFF0CF":alternate?"#EFF5FB":"White")};
    }
    static readonly string[] deckIds={"MHCV/H4TOTAL","MHCV/H6TOTAL","Variant/H64","Variant/A4","MHCV/A6TOTAL","PSB/H2","PSB/H4","PSB/H6","LCV/P15","LCV/ZD30","PSB/A6","PSB/P15","MHCV/ZD30ENGINE","Summary/SPDENG","Summary/CYLBLOCKFORSPD","PSB/ZD30"};
    void TraceDemand(StackPanel panel,int[] original,int[] proposed,bool deck,int month){
        panel.MinWidth=740;panel.Margin=new Thickness(0,12,0,0);
        int[] widths={18,42,11,11,18};
        panel.Children.Add(DetailLine(new[]{"Input","Source","Parsed","Proposed","Counts toward"},widths,true));

        for(int j=0;j<demandFields.Length;j++){
            int i=demandFields[j];string at;
            if(!importTrace.TryGetValue((deck?deckIds[j]:i.ToString())+"@"+month,out at)&&!importTrace.TryGetValue(deck?deckIds[j]:i.ToString(),out at))at=deck?"Optional row absent · zero":"Workbook / mapped field";
            if(deck&&i==1)at+=" less H6 4V";
            string group=DemandGroup(i);
            panel.Children.Add(DetailLine(new[]{FieldTitle(i),at,Num(original[i]),Num(proposed[i]),group},widths,false,j%2==0,original[i]!=proposed[i]));
        }
    }
    static string DemandGroup(int i){
        return i==27||i==28?"Reference only":i<5||i==24?"Auto":i<=7?"PSB":"LCV";
    }
    static string FieldTitle(int i){
        if(i==16)return "P15 (base)";
        if(i==17)return "ZD30 (base)";
        if(i==4)return "A6 (base)";
        if(i<5)return "Auto "+fields[i];
        int site=Array.IndexOf(new[]{8,9,10,30,11,12,32,33,34,31,35,36},i);
        if(site>=0)return new[]{"H - Engine North (PNR)","H - Engine South (H1)","H - Engine South (ENR)",
            "H - PSB (H1)","A - Engine North (PNR)","A - Engine South (ENR)"}[site%6]+(site<6?" 2S":" 3S");
        if(i>=13&&i<=15)return fields[i]+" 3S";
        return fields[i];
    }
}
