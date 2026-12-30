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
            if(!Valid(row[i]))throw new InvalidDataException(fields[i]+" needs whole units from 0 to 9,999,999.");
            x[i]=int.Parse(row[i],CultureInfo.InvariantCulture);
        }
        ValidateLimits(x);
        return x;
    }
    static readonly int[][] permutations={new[]{0,1,2},new[]{0,2,1},new[]{1,0,2},new[]{1,2,0},new[]{2,0,1},new[]{2,1,0}};
    static ComboBox Priority(Panel parent,string title,string[] labels,int selected){
        var group=new StackPanel{Margin=new Thickness(0,2,14,10)};
        group.Children.Add(Label(title,14,Muted,true));
        var b=new ComboBox{MinWidth=185,Height=38,ItemsSource=labels,SelectedIndex=selected,FontSize=14,VerticalContentAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(b,title);
        group.Children.Add(b);parent.Children.Add(group);return b;
    }
    static ComboBox[] PriorityPanel(Panel parent,Orders current){
        var h=Priority(parent,"Auto H priority",permutations.Select(p=>String.Join(" → ",p.Select(i=>fields[i]))).ToArray(),
            Array.FindIndex(permutations,p=>p.SequenceEqual(current.Auto)));
        var a=Priority(parent,"A-series priority",new[]{"A4 → A6","A6 → A4"},current.A4First?0:1);
        var psb=Priority(parent,"PSB priority",new[]{"Choose PSB order…"}.Concat(permutations.Select(p=>String.Join(" → ",p.Select(i=>fields[i+5].Substring(4))))).ToArray(),
            current.Psb==null?0:1+Array.FindIndex(permutations,p=>p.SequenceEqual(current.Psb)));
        return new[]{h,a,psb};
    }
    void ApplyOrder(ComboBox[] boxes){
        orders.Auto=permutations[boxes[0].SelectedIndex];
        orders.A4First=boxes[1].SelectedIndex==0;
        orders.Psb=boxes[2].SelectedIndex==0?null:permutations[boxes[2].SelectedIndex-1];
    }
    ComboBox[] priorityBoxes;
    void InitOrders(){
        priorityBoxes=PriorityPanel(Ui<WrapPanel>("Orders"),orders);
        foreach(var b in priorityBoxes)b.SelectionChanged+=delegate{
            if(!loading){ApplyOrder(priorityBoxes);dirty=true;RefreshView();}
        };
    }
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
        tabs.Items.Add(new TabItem{Header=title,Padding=new Thickness(14,8,14,8),Content=new ScrollViewer{
            HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=g}});
        ReviewLine(g,"FY 2026–27",m=>Label(months[m],13,Green,true));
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
    bool Review(int[][] data,string file,string note){
        var window=BuildReview(data,file,note);
        window.Owner=this;
        return window.ShowDialog()==true;
    }
    Window BuildReview(int[][] data,string file,string note){
        var window=new Window{Title="Review import",WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=Math.Min(1300,SystemParameters.WorkArea.Width),Height=Math.Min(900,SystemParameters.WorkArea.Height),
            Background=Ink("#F5F8FA"),FontFamily=FontFamily,FontSize=15};
        var panel=new DockPanel{Margin=new Thickness(18)};
        window.Content=panel;
        var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);panel.Children.Add(head);
        head.Children.Add(Label("Review   /   "+file,21,Dark,true));
        head.Children.Add(Label(note,14,Muted));
        var total=Label(Totals(data),16,Green,true);total.Margin=new Thickness(0,6,0,4);head.Children.Add(total);
        var choices=new WrapPanel();head.Children.Add(choices);
        var boxes=PriorityPanel(choices,orders);
        var footer=new DockPanel{Margin=new Thickness(0,10,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
        var apply=new Button{Name="ApplyPlan",Content="Apply plan",Padding=new Thickness(22,10,22,10),Background=Ink(Green),Foreground=Ink("White")};
        var cancel=new Button{Content="Cancel",IsCancel=true,Padding=apply.Padding,Margin=new Thickness(8,0,0,0)};
        foreach(var b in new[]{cancel,apply}){DockPanel.SetDock(b,Dock.Right);footer.Children.Add(b);}
        var status=Label("",14,Muted);footer.Children.Add(status);
        var tabs=new TabControl();panel.Children.Add(tabs);
        var summary=ReviewTable(tabs,"Monthly totals");
        var demand=ReviewTable(tabs,"Edit demand");
        var cap=ReviewTable(tabs,"Edit capacity");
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
                total.Text=Totals(temp);
                status.Foreground=Ink(edited?Warn:Muted);
                status.Text=boxes[2].SelectedIndex==0?"Select a PSB priority to enable Apply plan.":edited?"Edited scenario. Original total was "+Num(data.Sum(x=>Lcv(x)+AutoTotal(x)+Psb(x)))+". Source files remain unchanged.":
                    "Blank shift limits are unavailable. Hover for original values.";
                checkedRows=temp;
            }catch(InvalidDataException ex){
                foreach(var c in cells)c.Text="—";
                total.Text="Check inputs";status.Text=months[month]+"   "+ex.Message;status.Foreground=Ink(Warn);
            }
            apply.IsEnabled=checkedRows!=null&&boxes[2].SelectedIndex>0;
        };
        foreach(int k in demandFields.Concat(limits.SelectMany(l=>new[]{l.Two,l.Three}).Where(i=>i>=0))){
            int index=k;
            string caption=FieldTitle(k);
            ReviewLine(demandFields.Contains(k)?demand:cap,caption,m=>{
                string old=raw[m][index];
                var edit=new TextBox{Name="Field"+index+"Month"+m,Text=old,Margin=new Thickness(1),Padding=new Thickness(4,0,4,0),TextAlignment=TextAlignment.Right,
                    VerticalContentAlignment=VerticalAlignment.Center,ToolTip=caption+"  /  "+months[m]+"  /  Original   "+(old==""?"Unspecified":old)};
                AutomationProperties.SetName(edit,caption+" "+months[m]);
                edit.TextChanged+=delegate{
                    raw[m][index]=edit.Text;edit.Background=Ink(edit.Text==old?"White":"#FFF1D8");refresh();
                };
                return edit;
            });
        }
        boxes[2].SelectionChanged+=delegate{refresh();};
        apply.Click+=delegate{
            if(checkedRows==null||boxes[2].SelectedIndex==0)return;
            for(int m=0;m<12;m++)data[m]=checkedRows[m];
            loading=true;
            for(int i=0;i<3;i++)priorityBoxes[i].SelectedIndex=boxes[i].SelectedIndex;
            loading=false;ApplyOrder(boxes);window.DialogResult=true;
        };
        refresh();
        return window;
    }
    static string FieldTitle(int i){
        if(i==16)return "P15 (base)";
        if(i==17)return "ZD30 (base)";
        if(i==4)return "A6 (base)";
        if(i<5)return "Auto "+fields[i];
        if(i>=8&&i<=12)return fields[i]+" 2S";
        if(i>=13&&i<=15)return fields[i]+" 3S";
        return fields[i];
    }
}
