using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

public partial class Planner {
    ComboBox viewBox,resourceBox,processBox,lineBox,growthBox;
    TextBox custom;
    FrameworkElement customGroup;
    decimal growth;
    bool syncing;
    static int[] Schedule(int shift){return Enumerable.Repeat(shift,12*resources.Length).ToArray();}
    int[] shifts=Schedule(3),baseShifts=Schedule(3);
    static int Slot(int key,int month){return month*resources.Length+key;}
    string ScenarioTitle {get{return "Growth  +"+growth.ToString("0.####")+"%";}}
    string ShiftLabel(int key,int month){
        return FixedLimit(ParseRow(edits[month]),key)?"Fixed limit":shifts[Slot(key,month)]+" shifts";
    }
    void ChangeShift(int key,int month,int shift){
        bool changed=false;
        for(int m=0;m<12;m++){
            if(month>=0&&month!=m||FixedLimit(ParseRow(edits[m]),key))continue;
            int slot=Slot(key,m);
            if(shifts[slot]==shift)continue;
            shifts[slot]=shift;changed=true;
        }
        if(changed)dirty=true;
        if(month>=0&&period.SelectedIndex!=month)period.SelectedIndex=month;
        else if(changed)RefreshView();
    }
    static readonly string[] engines={"A6","H6 2V","H6 4V","H4,H6 2V,H6 4V","H4,H6 2V,H6 4V","A4,A6","A4,A6","P15","P15","ZD30","ZD30","H4","A4","H2,H4,H6 2V"};
    // The FY27 integer model supports at most double the validated input range.
    static decimal GrowthLimit(){
        decimal n;
        return decimal.TryParse(Environment.GetEnvironmentVariable("ENGINE_PLANNER_MAX_GROWTH"),out n)&&n>=20&&n<=100?n:100;
    }
    static StackPanel Field(Panel parent,string caption,FrameworkElement control,int width){
        var stack=new StackPanel{Width=width,Margin=new Thickness(0,0,10,8)};
        var title=Label(caption,13,Muted,true);title.Margin=new Thickness(0,0,0,5);
        AutomationProperties.SetName(control,caption);
        stack.Children.Add(title);stack.Children.Add(control);parent.Children.Add(stack);
        return stack;
    }
    static ComboBox Choice(Panel panel,string title,int width,string[] choices,int index){
        var box=new ComboBox{ItemsSource=choices,SelectedIndex=index};
        Field(panel,title,box,width);
        return box;
    }
    static readonly int[][] processes={new[]{3,4,5,6,8,10,13},new[]{0,1,2,7,9},new[]{11,12}};
    void SyncLine(int key){
        syncing=true;
        int group=Array.FindIndex(processes,set=>set.Contains(key));
        processBox.SelectedIndex=group;
        lineBox.ItemsSource=processes[group].Select(i=>resources[i]).ToArray();
        lineBox.SelectedIndex=Array.IndexOf(processes[group],key);
        syncing=false;
    }
    void BuildScenario(){
        var bar=Ui<WrapPanel>("Filters");
        period=Choice(bar,"Month",184,months,11);
        viewBox=Choice(bar,"View",134,new[]{"Monthly","Annual"},0);
        viewBox.SelectionChanged+=delegate{ArrangeFilters();Draw();};
        processBox=Choice(bar,"Process",168,new[]{"Assembly","Machining","Outside Supply"},0);
        lineBox=Choice(bar,"Production line",240,new string[0],-1);
        resourceBox=new ComboBox{ItemsSource=resources,SelectedIndex=3};
        SyncLine(3);
        var reset=new Button{Content="Reset filters",MinWidth=112,Foreground=Ink(Ocean),Background=Ink("#E2EDFA"),VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,8),FontSize=14};
        reset.Click+=delegate{viewBox.SelectedIndex=0;resourceBox.SelectedIndex=3;period.SelectedIndex=11;SetGrowth(baseGrowth);Ui<CheckBox>("Filter").IsChecked=false;RefreshView();};
        Ui<WrapPanel>("PlanningRow").Children.Add(reset);
        var tune=Ui<WrapPanel>("Tuning");
        growthBox=Choice(tune,"Demand increase (%)",155,new[]{"0%","10%","20%","Custom"},0);
        custom=new TextBox{Height=44,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8,0,8,0)};
        var group=new WrapPanel();
        Field(group,"Growth (%)",custom,95);
        var apply=new Button{Content="Apply",VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,8),Foreground=Ink("White"),Background=Ink(Ocean)};
        group.Children.Add(apply);customGroup=group;group.Visibility=Visibility.Collapsed;tune.Children.Add(group);
        apply.Click+=delegate{ApplyGrowth();};
        custom.KeyDown+=delegate(object o,System.Windows.Input.KeyEventArgs e){if(e.Key==System.Windows.Input.Key.Enter)ApplyGrowth();};
        resourceBox.SelectionChanged+=delegate{
            if(resourceBox.SelectedIndex<0)return;
            SyncLine(resourceBox.SelectedIndex);RefreshView();
        };
        processBox.SelectionChanged+=delegate{if(!syncing&&processBox.SelectedIndex>=0)resourceBox.SelectedIndex=processes[processBox.SelectedIndex][0];};
        lineBox.SelectionChanged+=delegate{if(!syncing&&lineBox.SelectedIndex>=0)resourceBox.SelectedIndex=processes[processBox.SelectedIndex][lineBox.SelectedIndex];};
        growthBox.SelectionChanged+=delegate{
            bool show=growthBox.SelectedIndex==3;
            customGroup.Visibility=show?Visibility.Visible:Visibility.Collapsed;SizeChart();
            if(loading)return;
            if(show){custom.Text=growth.ToString();custom.Focus();custom.SelectAll();return;}
            growth=growthBox.SelectedIndex*10;dirty=true;RefreshView();
        };
    }
    void SizeChart(){
        double width=Ui<StackPanel>("Page").ActualWidth;
        var card=Ui<Border>("RingCard");
        double available=width-(Double.IsNaN(card.Width)?0:card.Width+14)-46;
        Ui<StackPanel>("ChartHead").Width=Math.Max(160,available);
        Ui<WrapPanel>("Tuning").MaxWidth=Math.Max(180,width);
    }
    void ApplyGrowth(){
        decimal n;
        if(!decimal.TryParse(custom.Text,NumberStyles.AllowDecimalPoint,CultureInfo.CurrentCulture,out n)||n<0||n>GrowthLimit()||decimal.Round(n,4)!=n){
            Notice("Enter 0 to "+GrowthLimit()+"% with up to four decimal places. The current scenario is unchanged.");custom.Focus();return;
        }
        growth=n;dirty=true;RefreshView();
    }
    int[] Adjusted(int[] original){return Scaled(original,growth);}
    static int[] Scaled(int[] original,decimal percentage){
        var row=(int[])original.Clone();
        foreach(int i in demandFields)if(i!=27&&i!=28)
            row[i]=(int)decimal.Round(original[i]*(1+percentage/100),0,MidpointRounding.AwayFromZero);
        return row;
    }
    MonthPlan Plan(int[] raw,int month){return new MonthPlan(Adjusted(raw),true,orders,shifts,month);}
    struct PointValue {
        public decimal Original,Need,Cap,Sent,Cover,Surplus,Short;
        public string Util {get{return Cap==0?"—":(Need/Cap).ToString("0.#%");}}
        public string Status {get{return Short>0?"Shortage "+Num(Short):Surplus>0?"Surplus "+Num(Surplus):"Balanced";}}
        public static PointValue Sum(PointValue[] v){
            return new PointValue{Original=v.Sum(x=>x.Original),Need=v.Sum(x=>x.Need),Cap=v.Sum(x=>x.Cap),Sent=v.Sum(x=>x.Sent),
                Cover=v.Sum(x=>x.Cover),Surplus=v.Sum(x=>x.Surplus),Short=v.Sum(x=>x.Short)};
        }
    }
    bool IsH {get{return resourceBox.SelectedIndex==3||resourceBox.SelectedIndex==4;}}
    PointValue At(int[] raw,MonthPlan p,int key){
        if(key==14){
            int adjusted=Adjusted(raw)[5];
            return raw[29]<0?new PointValue{Original=raw[5],Need=adjusted,Cap=-1}:Service(raw[5],adjusted,raw[29],0,0);
        }
        var original=growth==0?p:new MonthPlan(raw,true,orders,shifts,p.Month);
        decimal need=key==3?p.North.Sum():key==4?p.South.Sum():p.Lines[key].demand;
        decimal before=key==3?original.North.Sum():key==4?original.South.Sum():original.Lines[key].demand;
        decimal cap=p.Lines[key].capacity;
        decimal sent=key==3||key==4?p.Transfer:0;
        return Service(before,need,cap,sent,key==3?sent:-sent);
    }
    static PointValue Service(decimal before,decimal need,decimal cap,decimal sent,decimal support){
        decimal effective=cap+support;
        return new PointValue{Original=before,Need=need,Cap=cap,Sent=sent,Cover=Math.Min(need,effective),
            Surplus=Math.Max(0,effective-need),Short=Math.Max(0,need-effective)};
    }
    static bool FixedLimit(int[] row,int key){
        if(key==11||key==12)return true;
        if(key==4)return (row[9]<0||row[33]<0)&&(row[10]<0||row[34]<0);
        int[] two={39,40,41,8,9,11,12,42,19,43,21,-1,-1,30};
        int[] three={13,14,15,32,33,35,36,18,37,20,38,22,23,31};
        return row[two[key]]<0||row[three[key]]<0;
    }
    string Scope {get{return resources[resourceBox.SelectedIndex];}}
    string UnitsText {get{return (resourceBox.SelectedIndex==5||resourceBox.SelectedIndex==6)?"A6-equivalent slots":"engines";}}
    string DetailsText(PointValue v,string periodName){
        return periodName+"   /   "+Scope+"\n"+ScenarioTitle+"   ·   "+UnitsText+"\nOriginal  "+Num(v.Original)+"     Adjusted  "+Num(v.Need)+
        "\n"+"Installed capacity"+"  "+Num(v.Cap)+"     Covered  "+Num(v.Cover)+"\nUtilization  "+v.Util+"     Surplus  "+Num(v.Surplus)+"     Shortage  "+Num(v.Short)+
        (v.Sent>0?"\nAutomatic transfer   South → North   "+Num(v.Sent):"");
    }
}
