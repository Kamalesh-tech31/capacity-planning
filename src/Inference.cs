using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

public partial class Planner {
    readonly Button[] inferenceActions=new Button[15];
    bool inferenceEntry,returnToInference;

    sealed class CapacityAdvice {
        public ResourceValue Current,Other;
        public int Shift,OtherShift,OtherTransfer,NorthImpact;
        public decimal PeerImpact;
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
        public string Tone {get{return Current.Unknown?"#C3D9EE":Current.Short>0?"#FFAAA1":Current.Surplus>0?"#83EDCA":"#D2E7FF";}}
        public string Action(){
            var v=Current;
            string u=" "+Unit;
            bool external=v.Key==11||v.Key==12||v.Key==14;
            string site=external?"supplier":v.Key==4?"combined H1 and Ennore":v.Key==3?"PNR":"line";
            if(v.Unknown)return v.Need==0?"No H2 orders this month. Confirm the supplier limit before estimating surplus.":
                "Confirm whether the supplier can provide "+Num(v.Need)+u+" this month. The shortfall cannot be estimated without a limit.";
            if(v.Short>0){
                string raise="Enhance "+site+(v.Key==3?" Capacity":" capacity")+" by "+Num(v.Short)+u+" this month, from "+Num(v.Cap)+" to "+Num(Target)+".";
                if(Other==null||Reduction<=0)return raise;
                string option="At "+OtherShift+"S, "+site+" capacity rises to "+Num(Other.Cap)+". ";
                if(Other.Short==0)return "Enhance "+site+(v.Key==3?" Capacity":" capacity")+" by at least "+Num(v.Short)+u+" to reach "+Num(Target)+". "+option+"This covers demand"+(Other.Surplus>0?" with a surplus of "+Num(Other.Surplus)+u:"")+". No further increase is required.";
                return raise+" Alternatively, "+OtherShift+"S reduces the shortfall by "+Num(Reduction)+u+". Add "+Num(Other.Short)+u+" beyond the "+OtherShift+"S limit of "+Num(Other.Cap)+" to reach "+Num(Other.Cap+Other.Short)+".";
            }
            if(v.Key==4&&NorthImpact<0)return "South demand is covered. At 3S, South could send "+Num(OtherTransfer)+" engines to North, reducing North’s shortfall by "+Num(-NorthImpact)+".";
            if(v.Need==0&&v.Support==0)return "No additional capacity is required this month.";
            if(Other!=null&&Shift==3&&Other.Cap<v.Cap){
                if(Other.Short>0)return "Keep 3S. At 2S, this line would have a shortfall of "+Num(Other.Short)+u+".";
                if(PeerImpact>0)return "Keep 3 Shifts. At 2 Shifts the other region’s shortfall would rise by "+Num(PeerImpact)+u+".";
                return "2S also covers demand at "+Num(Other.Cap)+u+(v.Key==3&&OtherTransfer>0?" with "+Num(OtherTransfer)+" from South":"")+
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
        var alternative=new MonthPlan(Adjusted(raw,plan.Month),true,orders,schedule,plan.Month,siteWeights[plan.Month]);
        advice.Other=ResourceAt(k,raw,alternative);
        advice.OtherTransfer=alternative.Transfer;
        if(k>=3&&k<=6){
            int peer=k<=4?7-k:11-k;
            advice.PeerImpact=Math.Max(0,-alternative.Lines[peer].Gap)-Math.Max(0,-plan.Lines[peer].Gap);
        }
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
        var title=new StackPanel();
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
            var heading=Label(headings[i],13,"#C3D9EE",true);heading.MinHeight=w>=900?23:38;cell.Children.Add(heading);
            var value=Strong(amounts[i],22,colors[i]??"White");value.TextAlignment=TextAlignment.Left;cell.Children.Add(value);
            row.Children.Add(cell);
        }
        body.Children.Add(row);return row;
    }
    static int Tier(decimal gap,decimal capacity){return capacity<0?3:gap>=0?0:gap>=-0.10m*capacity?1:2;}
    static string Tone(decimal gap,decimal capacity){return new[]{Forest,"#825300",Scarlet,Muted}[Tier(gap,capacity)];}
    static string Shade(decimal gap,decimal capacity){return new[]{"#DAF5E8","#FFF0B5","#FFE1E1","#EDF1F5"}[Tier(gap,capacity)];}
    static string Signed(decimal n){return n.ToString("+#,##0;-#,##0;0");}
    static string Balance(decimal n){return n==0?"Balanced":(n<0?"Shortfall ":"Surplus ")+Num(Math.Abs(n));}
    static Border Pill(string title,decimal gap,decimal cap){
        return new Border{CornerRadius=new CornerRadius(12),Margin=new Thickness(0,4,8,4),Padding=new Thickness(11,5,11,5),
            Background=Ink(gap<0?"#FFE1E1":"#DAF5E8"),Child=Label(cap<0?"Capacity unavailable":title+Balance(gap),13,gap<0?Scarlet:Forest,true)};
    }
    void Outcome(StackPanel body,PointValue v,string shift,string route){
        if(shift!="")body.Children.Add(Label(shift,13,"#C3D9EE"));
        var pills=new WrapPanel{Margin=new Thickness(0,9,0,4)};
        if(v.Support!=0)pills.Children.Add(Pill("Before IUT   ",v.Cap-v.Need,v.Cap));
        if(v.Cap>=0)pills.Children.Add(Pill(v.Support==0?"":"Net   ",v.Cap+v.Support-v.Need,v.Cap));
        body.Children.Add(pills);
        if(v.Cap<0)return;
        AdviceNumbers(body,new[]{"Service demand","Active capacity","IUT in / out","Utilization"},
            new[]{Num(v.Need),Num(v.Cap),Signed(v.Support),v.Util},new string[]{null,null,"#FFCE75",null});
        var track=new Grid{Height=6,Margin=new Thickness(0,3,0,8),Background=Ink("#385A7C")};
        decimal scale=Math.Max(1,Math.Max(v.Cap,v.Need));
        foreach(decimal n in new[]{v.Need,scale-v.Need})track.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength((double)n,GridUnitType.Star)});
        track.Children.Add(new Border{Background=Ink(v.Short>0?"#FFAAA1":"#83EDCA"),CornerRadius=new CornerRadius(3)});
        body.Children.Add(track);
        if(route!="")body.Children.Add(Label(route,14,"#FFCE75",true));

    }
    void TransferSummary(StackPanel body,MonthPlan plan){
        int south=plan.H1+plan.Ennore;
        body.Children.Add(Strong("H-Series   /   "+plan.Direction(3),15,"#FFCE75"));
        body.Children.Add(Label("North   "+Balance(plan.Lines[3].Gap)+"     /     South   "+Balance(plan.Lines[4].Gap)+"     /     H1 + Ennore   "+Num(south),14,"#D6E7F7"));
    }
    void MachiningSummary(StackPanel body,ResourceValue v){
        body.Children.Add(Label("Current Capacity -> Actual Needed",14,"#BED8F4",true));
        body.Children.Add(Strong("("+v.Cap.ToString("0")+" -> "+v.Need.ToString("0")+") p.m.",21,"White"));
        AdviceNumbers(body,new[]{"Demand","Serviced demand","Surplus","Shortfall"},
            new[]{Num(v.Need),Num(v.Need-v.Short),Num(v.Surplus),Num(v.Short)},
            new string[]{null,null,"#83EDCA",v.Short>0?"#FFAAA1":"#83EDCA"});
        body.Children.Add(Label(v.Short>0?"Procure "+Num(v.Short)+" engines from North or South to cover the shortfall. Confirm availability before ordering.":"No procurement from North or South is required.",15,v.Short>0?"#FFCE75":"#83EDCA",true));
    }
    void TrialOutcome(Border host,CapacityAdvice advice,ResourceValue prior,MonthPlan plan,int key,string shift,int[] demand){
        var v=advice.Current;
        string unit=" "+advice.Unit;
        string headline=v.Unknown?"Confirm supply":v.Short>0?Num(v.Short)+unit+" short":
            v.Surplus>0?Num(v.Surplus)+unit+" spare":"Demand fully covered";
        var body=AdvicePanel(host,headline,LineTitle(key)+"   ·   "+months[plan.Month]+(shift==""?"":"   ·   "+shift));
        AdviceNumbers(body,new[]{"Working plan demand","Scenario demand","Capacity","Net balance"},
            new[]{Num(prior.Need),Num(v.Need),v.Capacity,v.Unknown?"—":Signed(v.Gap)},new string[]{null,null,null,advice.Tone});
        if(key>=3&&key<=6){
            int peer=key<=4?7-key:11-key;
            string region=peer==3||peer==5?"North":"South";
            decimal gap=plan.Lines[peer].Gap;
            string peerResult=gap==0?"fully covered":Num(Math.Abs(gap))+unit+(gap<0?" short":" spare");
            body.Children.Add(Label(plan.Direction(key)+"     ·     "+region+" after transfers   "+peerResult,15,"#D6E7F7"));
        }
        if(key>=7&&key<=10){
            bool zd=key>=9;
            int local=zd?EditorUnits(demand,17):demand[16],psb=demand[zd?44:25];
            body.Children.Add(Label(LineTitle(key)+" needs "+Num(local)+" LCV engines and "+Num(psb)+" PSB engines.",15,"#D6E7F7"));
        }
        var next=advice.Action();
        if(!v.Unknown&&v.Short>0){
            next="With the current shifts, this line needs "+Num(v.Short)+" more"+unit+" of capacity to reach "+Num(advice.Target)+".";
            if(advice.Other!=null&&advice.Reduction>0)
                next="Switching this line to "+advice.OtherShift+" shifts would "+(advice.Other.Short==0?"cover demand":"reduce the shortfall to "+Num(advice.Other.Short)+unit)+" at a capacity of "+Num(advice.Other.Cap)+unit+".";
            if(key==11||key==12||key==14)next="Confirm whether the supplier can cover "+Num(v.Short)+" additional engines this month.";
        }
        if(key==14&&shift=="All met · assumed")next="The supplier limit is blank. Capacity is assumed to match demand.";
        var recommendation=Label(next,16,"White",true);recommendation.Margin=new Thickness(0,10,0,8);
        body.Children.Add(recommendation);
        var link=AdviceLink(key,advice);link.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(link);
    }
    void RenderInference(Border host,int[] raw,MonthPlan plan,int k,ResourceValue baselineValue=null){
        var advice=AssessLine(raw,plan,k);var v=advice.Current;
        var x=Adjusted(raw,plan.Month);
        string shift=k==14&&raw[29]<0?"All met · assumed":ShiftLabel(k,plan.Month);
        if(baselineValue!=null){TrialOutcome(host,advice,baselineValue,plan,k,shift,x);return;}
        bool h=k==3||k==4;
        bool machining=processes[1].Contains(k);
        var body=AdvicePanel(host,"Capacity analysis outcome",
            (tab==0?Scope:LineTitle(k))+"   /   "+months[plan.Month]+"   /   "+shift+"   /   "+advice.Unit);
        Outcome(body,At(raw,plan,k),"",k==5||k==6?plan.Direction(k)+"   ·   Counterpart "+Balance(plan.Lines[11-k].Gap)+" slots":"");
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
        body.Children.Add(new Border{Height=1,Background=Ink("#325573"),Margin=new Thickness(0,11,0,9)});
        body.Children.Add(Strong((tab==0?Scope:LineTitle(k))+"   ·   "+advice.State,15,advice.Tone));
        body.Children.Add(Label((machining&&v.Short>0?"In-house alternative · ":"")+advice.Action(),15,"White",true));
        var link=AdviceLink(k,advice);link.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(link);
    }
    void RenderGroupInference(Border host,int[] raw,MonthPlan plan,ResourceValue[] lines){
        var body=AdvicePanel(host,"Capacity analysis outcome",reportTitles[breakTab]+"   /   "+months[plan.Month]);
        body.Children.Add(Label("Each recommendation applies to one line at a time. Surplus and shortfalls are shown separately.",14,"#C3D9EE"));
        foreach(var line in lines){
            var advice=AssessLine(raw,plan,line.Key);
            body.Children.Add(new Border{Height=1,Background=Ink("#325573"),Margin=new Thickness(0,9,0,7)});
            var heading=new WrapPanel();
            heading.Children.Add(Strong(LineTitle(line.Key)+"   ·   "+StatusText(line)+"     ",15,advice.Tone));
            heading.Children.Add(AdviceLink(line.Key,advice));body.Children.Add(heading);
            string shift=ShiftLabel(line.Key,plan.Month);
            if(processes[1].Contains(line.Key)){
                body.Children.Add(Label(shift,14,"#C3D9EE"));
                MachiningSummary(body,line);
            }
            else body.Children.Add(Label(shift+"   /   Demand "+Num(line.Need)+"   /   Capacity "+line.Capacity+
                (line.Support==0?"":line.Support>0?"   /   Received "+Num(line.Support):"   /   Sent "+Num(-line.Support))+"   /   "+advice.Unit,14,"#C3D9EE"));
            body.Children.Add(Label((processes[1].Contains(line.Key)&&line.Short>0?"In-house alternative · ":"")+advice.Action(),14,"White",true));
        }
        if(breakTab==1)TransferSummary(body,plan);
        if(lines.Any(l=>l.Key==5||l.Key==6))body.Children.Add(Label(plan.Direction(5),14,"#FFCE75",true));
    }
}
