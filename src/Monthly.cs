using System;
using System.Linq;
using System.Collections.Generic;

public partial class Planner {
    // Priorities affect dispatch only. Editing them must never move regional demand.
    sealed class Orders {
        public int[] Auto={0,1,2}, Psb;
        public bool A4First=true;
    }
    readonly Orders orders=new Orders();
    static int Zd(int[] x){return x[17]+x[26]+x[44];}
    static int Lcv(int[] x){return x[16]+x[25]+Zd(x);}
    static int AutoTotal(int[] x){return x.Take(5).Sum()+x[24];}
    static int Psb(int[] x){return x[5]+x[6]+x[7];}
    static int AShare(int count,bool north){
        int n=(count*3+2)/5;
        return north?n:count-n;
    }
    static int Slots(int a4,int factor){return (int)(((long)a4*100+factor-1)/factor);}
    static int Equivalent(int[] x,bool north){
        return AShare(x[4]+x[24],north)+Slots(AShare(x[3],north),north?124:142);
    }
    sealed class AAllocation {
        public readonly int A4,A6,Built4,Built6,Reserved;
        public AAllocation(int[] sites,bool north,int available,bool first){
            int factor=north?124:142;
            A4=sites[north?9:11]; A6=sites[north?12:14];
            int reserved=Reserved=first?0:Math.Min(A6,available);
            Built4=Math.Min(A4,(available-reserved)*factor/100);
            Built6=Math.Min(A6,available-Slots(Built4,factor));
        }
    }
    static string DirectionText(decimal flow){
        return flow==0?"No IUT required":(flow>0?"IUT · South → North   ":"IUT · North → South   ")+Num(Math.Abs(flow))+" engines";
    }
    sealed class MonthPlan {
        public readonly int[] Sites;
        public readonly int[] North,South,PnrBuilt,SouthBuilt,Sent,PsbBuilt;
        public readonly AAllocation ANorth,ASouth;
        public readonly int Pnr,H1,Ennore,Transfer,Reverse;
        public readonly int[] ToSouth;
        public int A4Flow,A6Flow,NorthSlots,SouthSlots;
        public int Flow(int k){return k==3||k==4?Transfer-Reverse:k==5||k==6?A4Flow+A6Flow:0;}
        public int Support(int k){return k==3?Flow(k):k==4?-Flow(k):k==5?NorthSlots:k==6?SouthSlots:0;}
        public string Direction(int k){return DirectionText(Flow(k));}
        // Sender consumes its own whole slots. Receiver releases slots for orders served elsewhere.
        void RouteA(bool fromNorth,bool first){
            int sender=fromNorth?5:6, receiver=11-sender;
            var target=fromNorth?ASouth:ANorth;
            int free=(int)Lines[sender].Gap, factor=fromNorth?124:142;
            if(free<=0||Lines[receiver].Gap>=0)return;
            int six=target.A6-target.Built6;
            int four=Math.Min(target.A4-target.Built4,Math.Max(0,free-(first?0:six))*factor/100);
            six=Math.Min(six,free-Slots(four,factor));
            int used=Slots(four,factor)+six;
            int other=fromNorth?142:124;
            int released=Slots(target.A4,other)-Slots(target.A4-four,other)+six;
            NorthSlots=fromNorth?-used:released;
            SouthSlots=fromNorth?released:-used;
            A4Flow=fromNorth?-four:four; A6Flow=fromNorth?-six:six;
            foreach(int k in new[]{5,6})Lines[k]=new Load(Lines[k].demand-Support(k),Lines[k].capacity);
        }
        public readonly Load[] Lines;
        public readonly List<string> Shifts=new List<string>();
        public int NorthShort {get{return Math.Max(0,North.Sum()-Pnr-Transfer);}}
        public int SouthSpare {get{return Math.Max(0,H1+Ennore-South.Sum()-Transfer);}}
        public int BaseShort {get;private set;}
        public readonly string SupplyWarning;
        public string ShiftText {get{return Shifts.Count==0?"No additional shifts":"Third shift at "+String.Join(", ",Shifts);}}
        static int Base(int two,int three){return two<0?three:two;}
        int Capacity(int two,int three,int demand,bool auto,string line){
            if(two<0||!auto||demand<=two||three<=two)return Base(two,three);
            Shifts.Add(line);return three;
        }
        public readonly int Month;
        public MonthPlan(int[] x,bool auto,Orders order=null,int[] schedule=null,int month=0,int[] weights=null) {
            Month=month;
            order=order??new Orders();
            // An explicit shift fixes the limits before dispatch. Single limits stay fixed.
            if(schedule!=null){
                x=(int[])x.Clone();
                foreach(var l in limits.Where(l=>l.Two>=0)){
                    int shift=schedule[Slot(inputLines[l.Three],month)];
                    int value=shift==3 && x[l.Three]>=0?x[l.Three]:Base(x[l.Two],x[l.Three]);
                    x[l.Two]=x[l.Three]=value;
                }
            }
            Sites=Distribution(x,weights);
            North=new[]{Sites[0],Sites[3],Sites[6]};
            South=Enumerable.Range(0,3).Select(i=>x[i]-North[i]).ToArray();
            int n=North.Sum(),s=South.Sum();
            BaseShort=Math.Max(0,n-Base(x[8],x[32]));
            Pnr=Capacity(x[8],x[32],n,auto,"PNR (H)");
            H1=Base(x[9],x[33]);Ennore=Base(x[10],x[34]);
            int deficit=s-H1-Ennore;
            if(auto&&deficit>0){
                int a=Math.Max(0,x[33]-H1),b=Math.Max(0,x[34]-Ennore);
                bool both=a<deficit && b<deficit;
                bool first=a>=deficit && (b<deficit||a<=b);
                if(a>0&&(both||first)){H1+=a;Shifts.Add("H1 (H)");}
                if(b>0&&(both||!first)){Ennore+=b;Shifts.Add("Ennore (H)");}
            }
            PnrBuilt=Allocate(North,Pnr,order.Auto);
            SouthBuilt=Allocate(South,H1+Ennore,order.Auto);
            var left=North.Zip(PnrBuilt,(need,built)=>need-built).ToArray();
            Sent=Allocate(left,auto?H1+Ennore-SouthBuilt.Sum():0,order.Auto);
            Transfer=Sent.Sum();
            ToSouth=Allocate(South.Zip(SouthBuilt,(need,built)=>need-built).ToArray(),auto?Pnr-PnrBuilt.Sum():0,order.Auto);
            Reverse=ToSouth.Sum();
            int an=Sites[12]+Slots(Sites[9],124),asouth=Sites[14]+Slots(Sites[11],142);
            int p15=x[16]+x[25],zd=Zd(x);
            int psbCap=Capacity(x[30],x[31],Psb(x),auto,"H1 (PSB)");
            if(order.Psb!=null)PsbBuilt=Allocate(new[]{x[5],x[6],x[7]},psbCap,order.Psb);
            Lines=new[]{
                new Load(x[4]+x[24],Capacity(x[39],x[13],x[4]+x[24],auto,"SPU")),
                new Load(x[1]+x[7],Capacity(x[40],x[14],x[1]+x[7],auto,"H6 2V")),
                new Load(x[2],Capacity(x[41],x[15],x[2],auto,"H6 4V")),
                new Load(n-Transfer+Reverse,Pnr),new Load(s+Transfer-Reverse,H1+Ennore),
                new Load(an,Capacity(x[11],x[35],an,auto,"PNR (A)")),
                new Load(asouth,Capacity(x[12],x[36],asouth,auto,"Ennore (A)")),
                new Load(p15,Capacity(x[42],x[18],p15,auto,"P15 machining")),
                new Load(p15,Capacity(x[19],x[37],p15,auto,"H1 (P15)")),
                new Load(zd,Capacity(x[43],x[20],zd,auto,"ZD30 machining")),
                new Load(zd,Capacity(x[21],x[38],zd,auto,"H1 (ZD30)")),
                new Load(x[0]+x[6],x[22]),new Load(x[3],x[23]),new Load(Psb(x),psbCap)};
            ANorth=new AAllocation(Sites,true,(int)Lines[5].capacity,order.A4First);
            ASouth=new AAllocation(Sites,false,(int)Lines[6].capacity,order.A4First);
            if(auto)RouteA(Lines[5].Gap>0,order.A4First);
            var risks=new List<string>();
            foreach(int i in new[]{0,1,2,7,9,11,12})if(Lines[i].Gap<0)risks.Add(resources[i]+" shortfall of "+Num(-Lines[i].Gap));
            if(x[29]>=0&&x[5]>x[29])risks.Add("H2 BOF shortfall of "+Num(x[5]-x[29]));
            SupplyWarning=risks.Count==0?"":"Supply checks   ·   "+String.Join("  ·  ",risks);
        }
        public string NorthText {
            get{return String.Format("North demand {0:N0}   ·   PNR builds {1:N0}   ·   {2}   ·   Remaining shortfall {3:N0}",North.Sum(),PnrBuilt.Sum(),Direction(3),NorthShort);}
        }
        public string SouthText {
            get{return String.Format("H1 {0:N0} + Ennore {1:N0} capacity   ·   {2:N0} for South   ·   {3:N0} surplus after transfer",H1,Ennore,SouthBuilt.Sum(),SouthSpare);}
        }
    }
}
