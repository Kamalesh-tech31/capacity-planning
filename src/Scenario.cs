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
    int[] shifts=Schedule(2),baseShifts=Schedule(2);
    static int Slot(int key,int month){return month*resources.Length+key;}
    string ScenarioTitle {get{return "Projection growth  "+growth.ToString("0.####")+"%";}}
    string BaseShiftLabel(int key,int month){return ShiftLabel(key,month,baseline[month],baseShifts);}
    string ShiftLabel(int key,int month){return ShiftLabel(key,month,ParseRow(edits[month]),shifts);}
    static string ShiftLabel(int key,int month,int[] row,int[] schedule){
        if(key==11||key==12||key==14)return "";
        return String.Join(" / ",limits.Where(l=>inputLines[l.Three]==key&&l.Two>=0).Select(l=>
            (key==4?(l.Three==33?"H1 ":"Ennore "):"")+(row[l.Two]<0?3:row[l.Three]<0?2:schedule[Slot(key,month)])+" Shifts"));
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
        return decimal.TryParse(Environment.GetEnvironmentVariable("ENGINE_PLANNER_MAX_GROWTH"),out n)&&n>=33&&n<=100?n:100;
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
    ComboBox familyBox,plantBox;
    static readonly string[] family={"A","H","H","H","H","A","A","P15","P15","ZD30","ZD30","H","A","H","H"};
    static readonly string[] plantChoices={"SPU","Pooled","Pooled","PNR,North","H1,Ennore,South","PNR,North","Ennore,South","H1,South","H1,South","H1,South","H1,South","External","External","H1,South","External"};
    static readonly int[][] options={processes[1],processes[0],new[]{11,12,14}};
    int[] matches={0,1,2,7,9};
    int FocusKey {get{return matches.Length==1&&matches[0]==14?14:resourceBox.SelectedIndex;}}
    int CurrentPeriod {get{return (DateTime.Now.Month+8)%12;}}
    void SyncLine(int key){
        syncing=true;
        familyBox.SelectedItem=family[key];
        processBox.SelectedIndex=Array.FindIndex(options,a=>a.Contains(key));
        ChooseFilters(true,true,key);
        if(key==14){lineBox.SelectedItem="H2";}
    }
    void ChooseFilters(bool models,bool sites,int focus=-1){
        syncing=true;
        var keys=options[processBox.SelectedIndex].Where(k=>familyBox.SelectedIndex==0||family[k]==(string)familyBox.SelectedItem).ToArray();
        if(models){
            lineBox.ItemsSource=new[]{"All"}.Concat(keys.SelectMany(k=>k==14?new[]{"H2"}:engines[k].Split(',')).Distinct().OrderBy(x=>x)).ToArray();
            lineBox.SelectedIndex=0;
        }
        if(lineBox.SelectedIndex>0)keys=keys.Where(k=>(k==14?"H2":engines[k]).Split(',').Contains((string)lineBox.SelectedItem)).ToArray();
        if(sites){
            plantBox.ItemsSource=new[]{"All"}.Concat(keys.SelectMany(k=>plantChoices[k].Split(',')).Where(x=>x!="").Distinct()).ToArray();
            plantBox.SelectedIndex=0;
        }
        if(plantBox.SelectedIndex>0)keys=keys.Where(k=>plantChoices[k].Split(',').Contains((string)plantBox.SelectedItem)).ToArray();
        matches=keys;
        if(keys.Length>0)resourceBox.SelectedIndex=focus==14||keys[0]==14?11:keys.Contains(focus)?focus:keys[0];
        syncing=false;
        if(focus<0)RefreshView();
    }
    void BuildScenario(){
        var bar=Ui<WrapPanel>("Filters");
        viewBox=Choice(bar,"View",115,new[]{"Monthly","Annual"},0);
        period=Choice(bar,"Month",135,months,CurrentPeriod);
        viewBox.SelectionChanged+=delegate{ArrangeFilters();Draw();};
        familyBox=Choice(bar,"Engine",110,new[]{"All","H","A","P15","ZD30"},0);
        processBox=Choice(bar,"Process",140,new[]{"Machining","Assembly","BOF"},0);
        lineBox=Choice(bar,"Model",120,new string[0],-1);
        plantBox=Choice(bar,"Plant",120,new string[0],-1);
        resourceBox=new ComboBox{ItemsSource=resources,SelectedIndex=0};
        ChooseFilters(true,true,0);
        var reset=new Button{Content="Reset filters",MinWidth=112,Foreground=Ink(Ocean),Background=Ink("#E2EDFA"),VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,8),FontSize=14};
        reset.Click+=delegate{viewBox.SelectedIndex=0;familyBox.SelectedIndex=processBox.SelectedIndex=0;ChooseFilters(true,true);period.SelectedIndex=CurrentPeriod;SetGrowth(baseGrowth);Ui<CheckBox>("Filter").IsChecked=false;ShowMonth();};
        Ui<WrapPanel>("PlanningRow").Children.Add(reset);
        var tune=Ui<WrapPanel>("Tuning");
        growthBox=Choice(tune,"Projection growth",155,new[]{"0%","10%","20%","33%","Custom"},0);
        custom=new TextBox{Height=44,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8,0,8,0)};
        var group=new WrapPanel();
        Field(group,"Growth (%)",custom,95);
        customGroup=group;group.Visibility=Visibility.Collapsed;tune.Children.Add(group);
        custom.TextChanged+=delegate{if(!loading&&growthBox.SelectedIndex==4)ApplyGrowth();};
        resourceBox.SelectionChanged+=delegate{
            if(syncing||resourceBox.SelectedIndex<0)return;
            SyncLine(resourceBox.SelectedIndex);RefreshView();
        };
        familyBox.SelectionChanged+=delegate{if(!syncing)ChooseFilters(true,true);};
        processBox.SelectionChanged+=delegate{if(!syncing)ChooseFilters(true,true);};
        lineBox.SelectionChanged+=delegate{if(!syncing)ChooseFilters(false,true);};
        plantBox.SelectionChanged+=delegate{if(!syncing)ChooseFilters(false,false);};
        growthBox.SelectionChanged+=delegate{
            bool show=growthBox.SelectedIndex==4;
            customGroup.Visibility=show?Visibility.Visible:Visibility.Collapsed;SizeChart();
            if(loading)return;
            if(show){custom.Text=growth.ToString();custom.Focus();custom.SelectAll();return;}
            ChangeGrowth(growthBox.SelectedIndex==3?33:growthBox.SelectedIndex*10);
        };
    }
    void SizeChart(){
        double width=Ui<StackPanel>("Page").ActualWidth;
        var card=Ui<Border>("RingCard");
        double available=width-(Double.IsNaN(card.Width)?0:card.Width+14)-26;
        Ui<StackPanel>("ChartHead").Width=Math.Max(160,available);
        Ui<DockPanel>("PlotToolbar").Width=Math.Max(360,available);
        Ui<Grid>("Plot").Width=Math.Max(548,available);
        Ui<WrapPanel>("Tuning").MaxWidth=Math.Max(180,width);
    }
    void ApplyGrowth(){
        decimal n;
        if(!decimal.TryParse(custom.Text,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.CurrentCulture,out n)||n< -100||n>GrowthLimit()||decimal.Round(n,4)!=n){
            custom.Background=Ink("#FFE3D9");custom.ToolTip="Use −100 to "+GrowthLimit()+"% with up to four decimal places.";return;
        }
        custom.Background=Ink("White");custom.ToolTip=null;ChangeGrowth(n);
    }
    void ChangeGrowth(decimal n){
        if(n==growth)return;
        growth=n;dirty=true;
        if(invalid<0)ShowMonth();else RefreshView();
    }
    // Exact adjusted-unit edits survive integer rounding and reopening.
    decimal?[,] overrides=new decimal?[12,fields.Length],baseOverrides=new decimal?[12,fields.Length];
    // At −100% a manual unit edit is the sole demand for that field.
    static decimal AdjustedQuantity(decimal value,decimal rate){
        if(value<0)return rate== -100?-value:-value*(1+rate/100);
        return value*(1+rate/100);
    }
    static int[] WithEdits(int[] raw,decimal rate,int m,decimal?[,] values,string kind){
        if(m<ActualMonths(kind))return (int[])raw.Clone();
        var x=Scaled(raw,rate);
        foreach(int i in demandFields)if(values[m,i].HasValue)
            x[i]=(int)Math.Min(19999998,decimal.Round(AdjustedQuantity(values[m,i].Value,rate),0,MidpointRounding.AwayFromZero));
        return x;
    }
    int[] Adjusted(int[] original,int m){return WithEdits(original,growth,m,overrides,activeKind);}
    int[] Working(int m){return WithEdits(baseline[m],baseGrowth,m,baseOverrides,workingKind);}
    static int[] Scaled(int[] original,decimal percentage){
        var row=(int[])original.Clone();
        foreach(int i in demandFields)if(i!=27&&i!=28)
            row[i]=(int)decimal.Round(original[i]*(1+percentage/100),0,MidpointRounding.AwayFromZero);
        return row;
    }
    MonthPlan Plan(int[] raw,int month){return new MonthPlan(Adjusted(raw,month),true,orders,shifts,month);}
    struct PointValue {
        public decimal Original,Need,Cap,Sent,Support,Flow,Cover,Surplus,Short;
        public string Util {get{return Cap==0?"—":(Need/Cap).ToString("0.#%");}}
        public string Status {get{return Short>0?"Shortfall "+Num(Short):Surplus>0?"Surplus "+Num(Surplus):"Balanced";}}
        public static PointValue Sum(PointValue[] v){
            var total=Service(v.Sum(x=>x.Original),v.Sum(x=>x.Need),v.Sum(x=>x.Cap),v.Sum(x=>x.Sent),v.Sum(x=>x.Support));
            total.Flow=v.Sum(x=>x.Flow);
            return total;
        }
    }
    bool IsH {get{return resourceBox.SelectedIndex==3||resourceBox.SelectedIndex==4;}}
    PointValue At(int[] raw,MonthPlan p,int key){
        if(key==14){
            int adjusted=Adjusted(raw,p.Month)[5];
            return raw[29]<0?new PointValue{Original=raw[5],Need=adjusted,Cap=-1}:Service(raw[5],adjusted,raw[29],0,0);
        }
        var original=new MonthPlan(raw,true,orders,shifts,p.Month);
        decimal need=p.Lines[key].demand+p.Support(key);
        decimal before=original.Lines[key].demand+original.Support(key);
        var point=Service(before,need,p.Lines[key].capacity,Math.Abs(p.Flow(key)),p.Support(key));
        point.Flow=p.Flow(key);return point;
    }
    static PointValue Service(decimal before,decimal need,decimal cap,decimal sent,decimal support){
        decimal effective=cap+support;
        return new PointValue{Original=before,Need=need,Cap=cap,Support=support,Sent=sent,Cover=Math.Min(need,effective),
            Surplus=Math.Max(0,effective-need),Short=Math.Max(0,need-effective)};
    }
    static bool FixedLimit(int[] row,int key){
        if(key>=14||key==11||key==12)return true;
        if(key==4)return (row[9]<0||row[33]<0)&&(row[10]<0||row[34]<0);
        int[] two={39,40,41,8,9,11,12,42,19,43,21,-1,-1,30};
        int[] three={13,14,15,32,33,35,36,18,37,20,38,22,23,31};
        return row[two[key]]<0||row[three[key]]<0;
    }
    string Scope {get{return resources[resourceBox.SelectedIndex];}}
    string UnitsText {get{return (resourceBox.SelectedIndex==5||resourceBox.SelectedIndex==6)?"A6-equivalent slots":"engines";}}
    string DetailsText(PointValue v,string periodName){
        return periodName+"   /   "+Scope+"\n"+ScenarioTitle+"   ·   "+UnitsText+"\nOriginal  "+Num(v.Original)+"     Adjusted  "+Num(v.Need)+
        "\n"+"Installed capacity"+"  "+Num(v.Cap)+"     Covered  "+Num(v.Cover)+"\nUtilization  "+v.Util+"     Surplus  "+Num(v.Surplus)+"     Shortfall  "+Num(v.Short)+
        (v.Sent>0?"\n"+DirectionText(v.Flow):"");
    }
}
