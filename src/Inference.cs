using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

public partial class Planner {
    UniformGrid overviewBalance;
    readonly Button[] inferenceActions=new Button[15];
    bool inferenceEntry,returnToInference;

    sealed class CapacityAdvice {
        public ResourceValue Current,Other;
        public int Shift,OtherShift,OtherTransfer,NorthImpact;
        public decimal Target {get{return Current.Cap+Current.Short;}}
        public decimal Reduction {get{return Current.Short-Other.Short;}}
        public string Unit {get{return Current.Key==5||Current.Key==6?"A6-equivalent slots":"engines";}}
        public string State {
            get{
                if(Current.Unknown)return "Capacity unknown";
                if(Current.Short>0)return "Shortfall";
                if(Current.Need==0&&Current.Support==0)return "No demand";
                return Current.Surplus>0?"Surplus":"Fully utilized";
            }
        }
        public string Tone {get{return Current.Unknown?"#FFCF78":Current.Short>0?"#FFAAA1":Current.Surplus>0?"#83EDCA":"#D2E7FF";}}
        public string Action(){
            var v=Current;
            string u=" "+Unit;
            bool external=v.Key==11||v.Key==12||v.Key==14;
            string site=external?"supplier":v.Key==4?"combined H1 and Ennore":v.Key==3?"PNR":"line";
            if(v.Unknown)return v.Need==0?"No H2 orders this month. Confirm the supplier limit before estimating surplus.":
                "Confirm whether the supplier can provide "+Num(v.Need)+u+" this month. The shortage cannot be estimated without a limit.";
            if(v.Short>0){
                string raise="Enhance "+site+(v.Key==3?" Capacity":" capacity")+" by "+Num(v.Short)+u+" this month, from "+Num(v.Cap)+" to "+Num(Target)+".";
                if(Other==null||Reduction<=0)return raise;
                string option="At "+OtherShift+"S, "+site+" capacity rises to "+Num(Other.Cap)+". ";
                if(Other.Short==0)return "Enhance "+site+(v.Key==3?" Capacity":" capacity")+" by at least "+Num(v.Short)+u+" to reach "+Num(Target)+". "+option+"This covers demand"+(Other.Surplus>0?" with a surplus of "+Num(Other.Surplus)+u:"")+". No further increase is required.";
                return raise+" Alternatively, "+OtherShift+"S reduces the shortage by "+Num(Reduction)+u+". Add "+Num(Other.Short)+u+" beyond the "+OtherShift+"S limit of "+Num(Other.Cap)+" to reach "+Num(Other.Cap+Other.Short)+".";
            }
            if(v.Key==4&&NorthImpact<0)return "South demand is covered. At 3S, South could send "+Num(OtherTransfer)+" engines to North, reducing North’s shortage by "+Num(-NorthImpact)+".";
            if(v.Need==0&&v.Support==0)return "No additional capacity is required this month.";
            if(Other!=null&&Shift==3&&Other.Cap<v.Cap){
                if(Other.Short>0)return "Keep 3S. At 2S, this line would have a shortage of "+Num(Other.Short)+u+".";
                if(NorthImpact>0)return "Keep 3S to protect North supply. At 2S, North’s shortage would rise by "+Num(NorthImpact)+" engines.";
                return "2S also covers demand at "+Num(Other.Cap)+u+(v.Key==3?" with "+Num(OtherTransfer)+" from South":"")+
                    (Other.Surplus>0?", leaving a surplus of "+Num(Other.Surplus)+u:". It uses the full limit")+".";
            }
            return v.Surplus>0?"No increase required. This line can accept another "+Num(v.Surplus)+u+" this month.":"Demand is covered at the current limit. No surplus remains.";
        }
    }
    CapacityAdvice AssessLine(int[] raw,MonthPlan plan,int k){
        var advice=new CapacityAdvice{Current=ResourceAt(k,raw,plan)};
        if(k==14||FixedLimit(raw,k))return advice;
        int index=Slot(k,plan.Month);
        var schedule=(int[])shifts.Clone();
        advice.Shift=schedule[index];advice.OtherShift=5-advice.Shift;
        schedule[index]=advice.OtherShift;
        var alternative=new MonthPlan(Adjusted(raw),true,orders,schedule,plan.Month);
        advice.Other=ResourceAt(k,raw,alternative);
        advice.OtherTransfer=alternative.Transfer;
        if(k==4)advice.NorthImpact=alternative.NorthShort-plan.NorthShort;
        return advice;
    }
    static string StatusText(ResourceValue v){
        return v.Unknown?"Capacity unknown":v.Short>0?"Shortfall "+Num(v.Short):v.Surplus>0?"Surplus "+Num(v.Surplus):"Balanced";
    }
    Button AdviceLink(int key,CapacityAdvice advice){
        var b=CalculationButton(key,advice.Current.Unknown?11:advice.Current.Short>0?5:advice.Current.Surplus>0?4:2,LineTitle(key),true);
        inferenceActions[key]=b;
        b.Padding=new Thickness(10,4,10,4);
        return b;
    }
    StackPanel AdvicePanel(Border host,string name,string context){
        var body=new StackPanel();
        var title=new WrapPanel();
        title.Children.Add(Strong(name+"    ",18,"White"));
        title.Children.Add(Label(context,14,"#BED8F4"));
        body.Children.Add(title);
        host.Child=Tile(body,"#0B345D",Ui<StackPanel>("Page").ActualWidth<480?12:20);
        return body;
    }
    UniformGrid AdviceNumbers(StackPanel body,string[] headings,string[] amounts,string[] colors){
        double w=Ui<StackPanel>("Page").ActualWidth;
        var row=new UniformGrid{Columns=w>=790?headings.Length:w>=350?2:1,Margin=new Thickness(0,7,0,6)};
        for(int i=0;i<headings.Length;i++){
            var cell=new StackPanel{Margin=new Thickness(0,4,6,4)};
            cell.Children.Add(Label(headings[i],13,"#C3D9EE",true));
            cell.Children.Add(Strong(amounts[i],23,colors[i]??"White"));
            row.Children.Add(cell);
        }
        body.Children.Add(row);return row;
    }
    void TransferSummary(StackPanel body,MonthPlan plan){
        body.Children.Add(Strong("H assembly · South → North   /   Internal Unit Transfer (IUT) · engines",14,"#BED8F4"));
        int south=plan.H1+plan.Ennore-plan.South.Sum();
        var grid=AdviceNumbers(body,new[]{"North Shortfall","South Surplus before IUT","IUT","North shortfall post IUT"},
            new[]{Num(plan.BaseShort),Num(Math.Max(0,south)),Num(plan.Transfer),Num(plan.NorthShort)},
            new string[]{null,"#83EDCA","#FFCE75",plan.NorthShort>0?"#FFAAA1":"#83EDCA"});
        if(tab==0)overviewBalance=grid;
        string reason="PNR covers "+Num(plan.PnrBuilt.Sum())+" of "+Num(plan.North.Sum())+" North orders. H1 and Ennore cover "+Num(plan.SouthBuilt.Sum())+" of "+Num(plan.South.Sum())+" South orders. "+
            (south<0?"South has a local shortfall of "+Num(-south)+" engines, so it cannot supply North.":plan.BaseShort==0?"North requires no support.":south==0?"South has no surplus to send.":"South sends "+Num(plan.Transfer)+" to North.")+
            (south>=0?" South’s remaining surplus is "+Num(plan.SouthSpare)+".":"");
        body.Children.Add(Label(reason,14,"#D6E7F7"));
    }
    void MachiningSummary(StackPanel body,ResourceValue v){
        body.Children.Add(Label("Current Capacity -> Actual Needed",14,"#BED8F4",true));
        body.Children.Add(Strong("("+v.Cap.ToString("0")+" -> "+v.Need.ToString("0")+") p.m.",21,"White"));
        AdviceNumbers(body,new[]{"Demand","Serviced demand","Surplus","Shortfall"},
            new[]{Num(v.Need),Num(v.Need-v.Short),Num(v.Surplus),Num(v.Short)},
            new string[]{null,null,"#83EDCA",v.Short>0?"#FFAAA1":"#83EDCA"});
        body.Children.Add(Label(v.Short>0?"Procure "+Num(v.Short)+" engines from North or South to cover the shortfall. Confirm availability before ordering.":"No procurement from North or South is required.",15,v.Short>0?"#FFCE75":"#83EDCA",true));
    }
    void RenderInference(Border host,int[] raw,MonthPlan plan,int k,ResourceValue baselineValue=null){
        var advice=AssessLine(raw,plan,k);var v=advice.Current;
        var x=Adjusted(raw);
        string shift=v.Unknown?"Limit missing":advice.Shift==0?"Fixed limit":advice.Shift+"S";
        bool h=k==3||k==4;
        bool machining=processes[1].Contains(k);
        var body=AdvicePanel(host,"Capacity analysis outcome",
            LineTitle(k)+"   /   "+months[plan.Month]+"   /   "+shift+"   /   "+advice.Unit);
        string reason;
        if(h){
            body.Children.Add(Label("PNR capacity "+Num(plan.Pnr)+"   /   H1 + Ennore capacity "+Num(plan.H1+plan.Ennore)+" engines",14,"#D6E7F7"));
            TransferSummary(body,plan);
            reason=null;
        }else if(machining){
            MachiningSummary(body,v);
            reason=RouteText(k,x,plan)+" = "+Num(v.Need)+" engines.";
        }else{
            string balance=v.Unknown?"Unknown":v.Short>0?Num(v.Short):Num(v.Surplus);
            AdviceNumbers(body,new[]{"Demand",k==11||k==12||k==14?"Supplier limit":"Installed capacity","Serviced demand",v.Unknown?"Balance":v.Short>0?"Shortfall":"Surplus"},
                new[]{Num(v.Need),v.Capacity,v.Unknown?"—":Num(v.Need-v.Short),balance},new string[]{null,null,null,advice.Tone});
            if(k==5||k==6){
                var a=k==5?plan.ANorth:plan.ASouth;
                reason=Num(a.A4)+" A4 engines use "+Num(Slots(a.A4,k==5?124:142))+" slots. "+Num(a.A6)+" A6 engines use one slot each.";
            }else reason=RouteText(k,x,plan)+" = "+Num(v.Need)+" engines."+(k==13?" All three families share one assembly limit.":k==11||k==12||k==14?" Confirm supply with the external supplier.":"");
        }
        if(reason!=null)body.Children.Add(Label(reason,14,"#D6E7F7"));
        if(baselineValue!=null)body.Children.Add(Label("Working plan   "+StatusText(baselineValue)+"     /     Scenario   "+StatusText(v),14,"#BED8F4",true));
        body.Children.Add(new Border{Height=1,Background=Ink("#325573"),Margin=new Thickness(0,11,0,9)});
        body.Children.Add(Strong(LineTitle(k)+"   ·   "+advice.State,15,advice.Tone));
        body.Children.Add(Label((machining&&v.Short>0?"In-house alternative · ":"")+advice.Action(),15,"White",true));
        var link=AdviceLink(k,advice);link.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(link);
    }
    void RenderGroupInference(Border host,int[] raw,MonthPlan plan,ResourceValue[] lines){
        var body=AdvicePanel(host,"Capacity analysis outcome",reportTitles[breakTab]+"   /   "+months[plan.Month]);
        body.Children.Add(Label("Each recommendation applies to one line at a time. Surplus and shortages are shown separately.",14,"#C3D9EE"));
        foreach(var line in lines){
            var advice=AssessLine(raw,plan,line.Key);
            body.Children.Add(new Border{Height=1,Background=Ink("#325573"),Margin=new Thickness(0,9,0,7)});
            var heading=new WrapPanel();
            heading.Children.Add(Strong(LineTitle(line.Key)+"   ·   "+StatusText(line)+"     ",15,advice.Tone));
            heading.Children.Add(AdviceLink(line.Key,advice));body.Children.Add(heading);
            string shift=advice.Shift==0?(line.Unknown?"Limit missing":"Fixed limit"):advice.Shift+"S";
            if(processes[1].Contains(line.Key)){
                body.Children.Add(Label(shift,14,"#C3D9EE"));
                MachiningSummary(body,line);
            }
            else body.Children.Add(Label(shift+"   /   Demand "+Num(line.Need)+"   /   Capacity "+line.Capacity+
                (line.Support==0?"":line.Support>0?"   /   Received "+Num(line.Support):"   /   Sent "+Num(-line.Support))+"   /   "+advice.Unit,14,"#C3D9EE"));
            body.Children.Add(Label((processes[1].Contains(line.Key)&&line.Short>0?"In-house alternative · ":"")+advice.Action(),14,"White",true));
        }
        if(breakTab==1)TransferSummary(body,plan);
    }
}
