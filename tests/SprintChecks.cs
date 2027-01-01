// Compiled only by build.ps1 -Verify. These tests use an isolated local archive.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Xml.Linq;

public static class SprintRunner {
    [STAThread] public static int Main(string[] args){
        try{
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var preview=Planner.SprintChecks(args[0],args[1]);
            if(args.Length==3&&args[2]=="demo"){
                app.MainWindow=preview;
                app.ShutdownMode=ShutdownMode.OnMainWindowClose;
                app.Run(preview);
            }else app.Shutdown();
            return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
public partial class Planner {
    static void Expect(bool ok,string label){
        if(!ok)throw new InvalidDataException("FAILED: "+label);
        Console.WriteLine("  PASS  "+label);
    }
    static bool HasBand(StackPanel stack,string tag,string color){
        return stack.Children.OfType<Border>().Any(b=>Equals(b.Tag,tag)&&b.Background.ToString()==Ink(color).ToString());
    }
    static void CheckBarColors(){
        Expect(PlanColor("3+9")=="#81C6FF"&&PlanColor("6+6")=="#1559C4"&&PlanColor("9+3")=="#09264E",
            "plan categories keep their light blue, deep blue and navy fills");
        Expect(planTypes.Select(PlanColor).Concat(new[]{Purple,BarGreen,BarRed,IutYellow}).Distinct().Count()==planTypes.Length+4,
            "seven distinct blues plus separate capacity, surplus, shortfall and IUT colors");
        var stack=new StackPanel();
        var shown=PlanBar.Annual(new[]{new PlanBar(Service(70685,70685,31752,16959,16959))});
        AddBarParts(stack,shown,PlanColor("3+9"),80,80000);
        Expect(shown.Local==31752&&shown.Incoming==16959&&shown.Shortfall==21974&&shown.Surplus==0&&
            HasBand(stack,"local","#81C6FF")&&HasBand(stack,"incoming","#FFCC29")&&HasBand(stack,"shortfall","#D94146")&&
            stack.Children.OfType<Border>().Select(b=>(string)b.Tag).SequenceEqual(new[]{"shortfall","incoming","local"})&&
            Math.Abs(stack.Children.OfType<Border>().Sum(x=>x.Height)-70.685)<.001,"H North annual example reconciles blue, yellow and red");
        var spare=new PlanBar(Service(80,80,100,5,-5));
        stack.Children.Clear();AddBarParts(stack,spare,PlanColor("9+3"),100,100);
        Expect(spare.Surplus==15&&spare.Peak==100&&HasBand(stack,"surplus","#A5E6B2")&&
            HasBand(stack,"outgoing","#FFCC29")&&HasBand(stack,"local","#09264E"),"outgoing IUT consumes capacity before green surplus");
        var small=new PlanBar(Service(104,104,100,0,0));
        stack.Children.Clear();AddBarParts(stack,small,PlanColor("6+6"),104,104);
        Expect(HasBand(stack,"shortfall",BarRed)&&HasBand(stack,"local",PlanColor("6+6"))&&stack.Children.Count==2,
            "even a four percent shortage is red");
        var net=PlanBar.Annual(new[]{small,spare});
        Expect(net.Surplus==11&&net.Shortfall==0&&net.Peak==200,"annual gap uses the same net balance as the cards");
        var unknown=PlanBar.Annual(new[]{small,new PlanBar(new PointValue{Need=120,Cap=-1})});
        Expect(unknown.Capacity<0&&unknown.Shortfall==0&&unknown.Surplus==0&&unknown.Peak==224,
            "unavailable capacity never creates an artificial gap");
    }
    static void Reject(Action action,string label){
        try{action();}catch(InvalidDataException){Expect(true,label);return;}
        Expect(false,label);
    }
    public static Planner SprintChecks(string samples,string archive){
        Func<string,string> file=name=>Path.Combine(samples,name);
        Console.WriteLine("1/7   Original planner and resource checks");
        CheckPlanning();
        Console.WriteLine(CheckAudit());
        var p=new Planner(archive);
        var draft=ReadCapacityFile(file("Practice-Capacity.xlsx"));
        var capacity=draft.Merge(null);
        var deck=ReadCapacityFile(file("Practice-Capacity.pptx"));
        Expect(capacity.SelectMany(t=>t).SequenceEqual(deck.Merge(null).SelectMany(t=>t)),"capacity Excel and PowerPoint agree");
        Reject(()=>ReadCapacityFile(file("Synthetic-9+3.pptx")),"demand deck rejected as capacity");
        Expect(capacity[0][39]==1600&&capacity[0][13]==2240,"A6 two and three shift capacities");
        p.SaveCapacity(capacity,draft.FileName,p.DraftEvidence(draft,capacity));
        p.Navigate(0);
        Expect(p.demandPicker.IsEnabled&&p.source==null,"saved capacity enables baseline selection");

        Console.WriteLine("2/7   Demand inputs and revision identity");
        var three=ReadDemand(file("Synthetic-3+9.xlsx"),capacity);
        var six=ReadDemand(file("Synthetic-6+6.xlsx"),capacity);
        var nine=ReadPowerPoint(file("Synthetic-9+3.pptx"),capacity);
        Expect(DemandKey(nine,"9+3")==DemandKey(ReadDemand(file("Synthetic-9+3.xlsx"),capacity),"9+3"),"PowerPoint and Excel agree on all fields");
        Expect(DemandKey(six,"6+6")!=DemandKey(six,"3+9"),"same quantities in different plans stay distinct");
        Expect(SuggestedKind("demand 6+6 plan.xlsx")=="6+6"&&SuggestedKind("FY27_6plus6_Synthetic.pptx")=="6+6"&&SuggestedKind("3+9 or 6+6.xlsx")==GenericPlan,"unambiguous filename suggestion");
        Reject(()=>ReadDemand(file("Invalid-duplicate-period.xlsx"),capacity),"duplicate month rejected");
        foreach(string kind in new[]{"3+9","6+6","9+3"}){
            int cutoff=kind=="3+9"?3:kind=="6+6"?6:9;
            for(int m=0;m<12;m++){
                var q=WithEdits(six[m],10,m,new decimal?[12,fields.Length],kind);
                if(q[4]!=(m<cutoff?six[m][4]:Scaled(six[m],10)[4]))throw new Exception(kind+" cutoff "+months[m]);
            }
            Expect(ActualMonths(kind)==cutoff,kind+" preserves actuals and grows projections");
        }

        Console.WriteLine("3/7   Baseline selection, restart and duplicate detection");
        Action<int[][],string> accept=(data,kind)=>{
            p.AcceptImport(CopyPlan(data),"Synthetic-"+kind+(kind=="9+3"?".pptx":".xlsx"),false,false,"Test",new PlanImport{Kind=kind});
        };
        accept(three,"3+9");accept(nine,"9+3");accept(six,"6+6");
        Expect(p.SavedDemands().Count==3,"three independent saved revisions");
        var corporate=CopyPlan(six);foreach(var row in corporate)row[4]=1500;
        var mpb=CopyPlan(three);foreach(var row in mpb)row[4]=1300;
        accept(corporate,"Corporate");accept(mpb,"MPB");
        var before=p.HistoryRows().Length;
        Expect(p.ReopenDuplicate(p.SavedDemands(),six,new PlanImport{Kind="6+6"})&&p.HistoryRows().Length==before,"duplicate opens existing plan");
        var reopened=new Planner(archive);
        var baselineEntry=reopened.SavedDemands()[DemandKey(six,"6+6")].First();
        var old=new XElement(baselineEntry);
        old.SetAttributeValue("id","000-old");old.Save(Path.Combine(archive,"000-old.xml"));
        var legacy=new XElement(old);
        legacy.Attribute("plan").Remove();legacy.SetAttributeValue("id","000-legacy");legacy.Save(Path.Combine(archive,"000-legacy.xml"));
        var categories=reopened.PlanCategories();
        Expect(categories.Length==5&&categories.Select(SavedKind).Distinct().Count()==5&&
            (string)categories.Single(x=>SavedKind(x)=="6+6").Attribute("id")==(string)baselineEntry.Attribute("id"),
            "only the latest classified revision per category appears in the menu");
        reopened.OpenSavedDemand(baselineEntry);p=reopened;
        p.period.SelectedIndex=6;
        Expect(p.activeKind=="6+6"&&p.demandCaption.Text=="6+6"&&p.baseline[6][4]==1536,"baseline reopens without source workbook");
        p.period.SelectedIndex=5;
        Expect(!((DockPanel)p.inputs[4].Parent).IsEnabled,"frozen September demand editor");
        p.period.SelectedIndex=6;
        Expect(((DockPanel)p.inputs[4].Parent).IsEnabled,"editable October projection");

        Console.WriteLine("4/7   Transfer directions, bar geometry and shared limits");
        var h=(int[])six[0].Clone();
        h[0]=10612;h[1]=h[2]=0;h[8]=1890;h[32]=2646;h[9]=4500;h[33]=6300;h[10]=2925;h[34]=4095;
        var july=p.Plan(h,3);
        var south=new PlanBar(p.At(h,july,4));var north=new PlanBar(p.At(h,july,3));
        Expect(south.Demand==5306&&south.Outgoing==2119&&south.Peak==7425&&south.Local==5306,
            "July South exports 2119 above 5306 without adding to demand");
        Expect(north.Demand==5306&&north.Incoming==2119&&north.Peak==5306&&north.Local==1890&&north.Shortfall==1297,
            "July North incoming transfer remains inside demand");
        var blocks=new StackPanel();
        AddBarParts(blocks,south,PlanColor("6+6"),100,10000);
        Expect(blocks.Children.Count==2&&Equals(((Border)blocks.Children[0]).Tag,"outgoing")&&
            Math.Abs(blocks.Children.OfType<Border>().Sum(x=>x.Height)-74.25)<.001,"outgoing yellow segment stacks above local service");
        blocks.Children.Clear();AddBarParts(blocks,north,PlanColor("6+6"),100,10000);
        Expect(blocks.Children.Count==3&&Equals(((Border)blocks.Children[1]).Tag,"incoming")&&
            Math.Abs(blocks.Children.OfType<Border>().Sum(x=>x.Height)-53.06)<.001,"incoming yellow segment counted once");
        var both=PlanBar.Annual(new[]{south,north});
        Expect(both.Incoming==2119&&both.Outgoing==2119&&both.Demand==10612,"annual transfers keep both directions");
        var shared=new ComparedPlan(baselineEntry);shared.Data[3][0]=10612;shared.Data[3][1]=shared.Data[3][2]=0;
        int historical=shared.Data[3][8];
        Expect(p.OtherPlanBar(shared,4,3,h).Outgoing==2119&&shared.Data[3][8]==historical&&historical!=h[8],
            "comparison uses active limits without modifying saved inputs");
        h[0]=10218;
        Expect(new PlanBar(p.At(h,p.Plan(h,4),4)).Outgoing==2316,"August South exports 2316");
        h[0]=14507;
        var feb=new PlanBar(p.At(h,p.Plan(h,10),3));
        Expect(feb.Incoming==172&&feb.Demand==7254&&feb.Shortfall==5192,"February North imports 172 with 5192 short");
        Expect(p.baseline[0][4]==905&&Rows(baselineEntry)[0][4]==905,"later imports keep baseline actuals unchanged");

        Console.WriteLine("5/7   Selection order, maximum and baseline isolation");
        p.OpenLine(0,6);
        var options=p.CompareOptions();
        Expect(options.Count==4&&options.All(x=>x.Kind!="6+6"),"baseline excluded");
        var a=options.Single(x=>x.Kind=="9+3");var b=options.Single(x=>x.Kind=="3+9");
        var c=options.Single(x=>x.Kind=="Corporate");var d=options.Single(x=>x.Kind=="MPB");
        var chosen=p.comparisons;
        var cards=p.Ui<UniformGrid>("Metrics").Children.Cast<UIElement>().ToArray();
        var advice=p.Ui<Border>("LineCard").Child;
        var donut=p.Ui<Canvas>("Donut").Children[0];
        var staged=chosen.ToList();
        var picker=p.ComparisonPicker(options,staged);
        var checks=((StackPanel)picker.Children.OfType<ScrollViewer>().Single().Content).Children.OfType<CheckBox>().ToArray();
        foreach(var item in new[]{a,b,c}){
            var box=checks.Single(t=>t.Tag==item);
            box.IsChecked=true;box.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }
        Expect(!checks.Single(t=>t.Tag==d).IsEnabled&&staged.SequenceEqual(new[]{a,b,c})&&chosen.Count==0,
            "picker enforces limit and stages changes until Apply");
        chosen.AddRange(staged);
        Expect(!SelectComparison(chosen,d,true)&&chosen.SequenceEqual(new[]{a,b,c}),"fourth additional plan blocked");
        SelectComparison(chosen,b,false);SelectComparison(chosen,b,true);
        Expect(chosen.SequenceEqual(new[]{a,c,b}),"rechecked plan goes last");
        SelectComparison(chosen,c,false);SelectComparison(chosen,c,true);
        p.UpdateComparisonControls();p.RefreshComparison();
        Expect(cards.SequenceEqual(p.Ui<UniformGrid>("Metrics").Children.Cast<UIElement>())&&
            p.Ui<Border>("LineCard").Child==advice&&p.Ui<Canvas>("Donut").Children[0]==donut,"chart edit leaves cards, inference and donut untouched");
        Expect(p.Ui<CheckBox>("CompareToggle").IsChecked==true&&p.Btn("EditComparisons").Visibility==Visibility.Visible,"toggle and edit affordances");

        Console.WriteLine("6/7   Monthly and annual chart values, layout and colors");
        var year=p.baseline.Select((r,m)=>p.At(r,p.Plan(r,m),0)).ToArray();
        var monthly=p.ComparisonValues(year,0,six,false);
        Expect(monthly.Select(r=>r[6].Demand).SequenceEqual(new decimal[]{1536,1350,1626,1500}),"October bars 6+6, 9+3, 3+9, Corporate");
        var annual=p.ComparisonValues(year,0,six,true);
        Expect(annual.Select(r=>r[0].Demand).SequenceEqual(new decimal[]{17111,16150,18413,18000}),"FY27 complete totals in selection order");
        CheckBarColors();
        foreach(int width in new[]{162,370,522,860}){
            p.Ui<StackPanel>("ChartHead").Width=width;
            p.RefreshComparison();
            var viewport=p.Ui<StackPanel>("ComparisonPanel").Children.OfType<Viewbox>().Single();
            var grid=(Grid)viewport.Child;
            viewport.Measure(new Size(width,Double.PositiveInfinity));
            viewport.Arrange(new Rect(0,0,width,viewport.DesiredSize.Height));
            var groups=grid.Children.OfType<StackPanel>().Where(t=>t.Tag!=null).ToArray();
            var october=(UniformGrid)groups.Single(g=>Equals(g.Tag,"month6")).Children[0];
            var segments=october.Children.OfType<Grid>().Select(slot=>(StackPanel)slot.Children[0]).ToArray();
            Expect(HasBand(segments[0],"local",PlanColor("6+6"))&&HasBand(segments[0],"surplus",BarGreen)&&
                HasBand(segments[1],"local",PlanColor("9+3"))&&HasBand(segments[2],"local",PlanColor("3+9"))&&
                HasBand(segments[2],"shortfall",BarRed),"October plan colors and gaps at width "+width);
            Expect(grid.RowDefinitions.Count==1&&grid.ColumnDefinitions.Count==13&&groups.Length==12&&groups.All(t=>((UniformGrid)t.Children[0]).Children.Count==4)&&
                grid.Children.OfType<Border>().Where(t=>Equals(t.Tag,"capacity")).Sum(t=>Grid.GetColumnSpan(t))==12,
                "12 groups of four and full capacity line at width "+width);
        }
        p.viewBox.SelectedIndex=1;
        var annualGrid=(Grid)p.Ui<StackPanel>("ComparisonPanel").Children.OfType<Viewbox>().Single().Child;
        Expect(annualGrid.Children.OfType<StackPanel>().Count(t=>t.Tag!=null)==1,"single annual group");
        var aprilMarch=(UniformGrid)annualGrid.Children.OfType<StackPanel>().Single(t=>t.Tag!=null).Children[0];
        var fyParts=aprilMarch.Children.OfType<Grid>().Select(slot=>(StackPanel)slot.Children[0]).ToArray();
        Expect(HasBand(fyParts[0],"local",PlanColor("6+6"))&&HasBand(fyParts[1],"local",PlanColor("9+3"))&&
            HasBand(fyParts[2],"local",PlanColor("3+9"))&&fyParts.All(t=>HasBand(t,"surplus",BarGreen)),
            "the same plan colors remain in annual view");
        p.viewBox.SelectedIndex=0;

        Console.WriteLine("7/7   Recalculation, routing and reset");
        p.ChangeGrowth(10);
        Expect(p.Adjusted(six[5],5)[4]==1240&&p.Adjusted(six[6],6)[4]==1690&&
            p.OtherPlanBar(a,0,6,six[6]).Demand==1350&&p.OtherPlanBar(b,0,6,six[6]).Demand==1789&&p.OtherPlanBar(c,0,6,six[6]).Demand==1650,"10 percent growth respects each series cutoff");
        p.ChangeShift(0,6,3);
        Expect(p.Plan(six[6],6).Lines[0].capacity==2240&&p.comparisons.Count==3,"same active shift and preserved comparisons");
        for(int m=0;m<12;m++)for(int k=0;k<15;k++){
            var plan=p.Plan(six[m],m);
            if(p.At(six[m],plan,k).Need!=ReferenceNeed(p.Adjusted(six[m],m),k))throw new Exception("Route "+k+" month "+m);
        }
        Expect(p.VerifyPlan().Rows.Where(r=>r.Rule.Id=="GRW01").All(r=>r.Status=="Passed"),"15 resource routes and growth audit");
        p.Ui<CheckBox>("CompareToggle").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Expect(p.Ui<Grid>("Plot").RowDefinitions.Count==1&&p.Ui<Grid>("Plot").ColumnDefinitions.Count==13&&p.Ui<Grid>("Plot").Visibility==Visibility.Visible&&p.Ui<StackPanel>("ComparisonPanel").Visibility==Visibility.Collapsed,"compare off restores standalone view");
        SelectComparison(chosen,a,true);
        p.OpenSavedDemand(p.SavedDemands()[DemandKey(three,"3+9")].First());
        Expect(p.comparisons.Count==0&&p.activeKind=="3+9"&&p.Ui<CheckBox>("CompareToggle").IsChecked==false,"changing baseline clears comparison");
        p.OpenSavedDemand(baselineEntry);
        p.OpenLine(4,7);
        foreach(var item in new[]{a,b})SelectComparison(chosen,item,true);
        p.Title="Engine Planner   /   Synthetic demo   /   Temporary session";
        p.UpdateComparisonControls();p.RefreshComparison();
        var demo=(Grid)p.Ui<StackPanel>("ComparisonPanel").Children.OfType<Viewbox>().Single().Child;
        var november=demo.Children.OfType<StackPanel>().Single(t=>Equals(t.Tag,"month7"));
        var cluster=(UniformGrid)november.Children[0];
        Expect(cluster.Children.Count==3&&cluster.Children.OfType<Grid>().All(slot=>
            ((StackPanel)slot.Children[0]).Children.OfType<Border>().Any(part=>Equals(part.Tag,"outgoing"))),
            "H South November draws IUT for all three plans");
        p.OpenLine(5,7);
        var series=p.ComparisonValues(six.Select((r,m)=>p.At(r,p.Plan(r,m),5)).ToArray(),5,six,false);
        Expect(series.Select(x=>x[7].Demand).SequenceEqual(new decimal[]{1139,1006,1193})&&
            series.Select(x=>x[7].InEngines).SequenceEqual(new decimal[]{39,0,18}),"A North incoming IUT follows each revision");
        Console.WriteLine("All seven phases passed.");
        return p;
    }
}
