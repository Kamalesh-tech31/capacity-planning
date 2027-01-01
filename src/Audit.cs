using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using System.Text.RegularExpressions;

[assembly:System.Reflection.AssemblyVersion("2.0.0.0")]
public partial class Planner {
    sealed class Formula {
        public string Id,Name,Expression,Method,Code,Explanation;
        public string[] Uses,Parents;
        public string Category {get{return Id.Substring(0,Id.Length-2);}}
        public string Display {get{return Expression.Replace("*"," × ").Replace("/"," ÷ ").Replace("+"," + ").Replace("-"," − ").Replace(",",", ");}}
        public Formula(string line){
            var s=line.Split(new[]{'|'},8);
            Id=s[0];Name=s[1];Expression=s[2];Method=s[3];Explanation=s[6];Code=s[7];
            Uses=s[4].Split(' ');Parents=s[5].Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        }
    }
    static Formula[] ReadFormulas(){
        using(var reader=new StreamReader(typeof(Planner).Assembly.GetManifestResourceStream("FormulaCatalog"))){
            var items=reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(s=>new Formula(s)).ToArray();
            var keys=items.ToDictionary(f=>f.Id);
            foreach(var f in items)foreach(var key in f.Parents)if(!keys.ContainsKey(key))throw new InvalidDataException(key);
            return items;
        }
    }
    static readonly Formula[] formulas=ReadFormulas();
    static readonly Dictionary<string,Formula> byId=formulas.ToDictionary(f=>f.Id);
    static string Exact(decimal n){return n.ToString("0.############################",CultureInfo.InvariantCulture);}
    static string Show(decimal? n){return n.HasValue?Num(n.Value):"—";}
    // Evaluate only the bundled arithmetic subset. Workbook text is never executed.
    sealed class Equation {
        readonly string text;
        int pos;
        public Equation(string text){this.text=text;}
        bool Take(char c){if(pos>=text.Length||text[pos]!=c)return false;pos++;return true;}
        public decimal Value(){
            decimal v=Sum();
            if(pos!=text.Length)throw new InvalidDataException(text);
            return v;
        }
        decimal Sum(){
            decimal n=Product();
            while(true){
                if(Take('+'))n+=Product();
                else if(Take('-'))n-=Product();
                else if(Take('>')){if(!Take('='))throw new InvalidDataException(text);n=n>=Product()?1:0;}
                else if(Take('='))n=n==Product()?1:0;
                else return n;
            }
        }
        decimal Product(){
            decimal n=Atom();
            while(true){
                if(Take('*'))n*=Atom();
                else if(Take('/'))n/=Atom();
                else return n;
            }
        }
        decimal Atom(){
            if(Take('-'))return -Atom();
            int start=pos;
            while(pos<text.Length&&Char.IsLetter(text[pos]))pos++;
            if(Take('(')){
                string op=text.Substring(start,pos-start-1);
                var a=new List<decimal>();
                do{a.Add(Sum());}while(Take(','));
                if(!Take(')'))throw new InvalidDataException(text);
                switch(op){
                    case "":return a[0];
                    case "IF":return a[0]!=0?a[1]:a[2];
                    case "SUM":return a.Sum();
                    case "MIN":return a.Min();
                    case "MAX":return a.Max();
                    case "INT":return decimal.Floor(a[0]);
                    case "ROUND":return decimal.Round(a[0],(int)a[1],MidpointRounding.AwayFromZero);
                    case "ROUNDUP":return decimal.Ceiling(a[0]);
                    case "SIGN":return Math.Sign(a[0]);
                    default:throw new InvalidDataException(op);
                }
            }
            while(pos<text.Length&&(Char.IsDigit(text[pos])||text[pos]=='.'))pos++;
            return decimal.Parse(text.Substring(start,pos-start),CultureInfo.InvariantCulture);
        }
    }
    sealed class AuditResult {
        public Formula Rule;
        public int Month,Line,Group;
        public string Scope,Excel,Inputs,Note;
        public decimal? Actual,Expected;
        public decimal? Delta {get{return Actual-Expected;}}
        public string Status {get{return Note=="N/A"?"Not applicable":!Delta.HasValue?"Unverifiable":Delta==0?"Passed":"Failed";}}
        public string Period {get{return Month<0?"FY 2026–27":months[Month];}}
    }
    static readonly Regex operand=new Regex(@"[A-Za-z][A-Za-z0-9]*(?![A-Za-z0-9(])");
    sealed class AuditRun {
        public readonly DateTime When=DateTime.Now;
        public readonly List<AuditResult> Rows=new List<AuditResult>();
        public int M,K,G=-1;
        public string Scope;
        public void Skip(string id,string reason){
            Rows.Add(new AuditResult{Rule=byId[id],Month=M,Line=K,Group=G,Scope=Scope,Note=reason});
        }
        public void Check(string id,decimal actual,params decimal[] values){
            var f=byId[id];
            var names=operand.Matches(f.Expression).Cast<Match>().Select(t=>t.Value).Distinct().ToArray();
            if(values.Length==0||names.Length!=values.Length&&names.Length!=1)throw new InvalidDataException("Check operands for "+id);
            var terms=values.Select(Exact).ToArray();
            string expr=operand.Replace(f.Expression,t=>names.Length==1?String.Join(",",terms):terms[Array.IndexOf(names,t.Value)]);
            var inputs=names.Length==1?names[0]+" = "+String.Join(", ",terms):String.Join("   ·   ",names.Select((n,i)=>n+" = "+terms[i]));
            Rows.Add(new AuditResult{Rule=f,Month=M,Line=K,Group=G,Scope=Scope,Excel=expr,Inputs=inputs,Actual=actual,Expected=new Equation(expr).Value()});
        }
    }
    static decimal PercentValue(string text){
        return decimal.Parse(text.Replace(CultureInfo.CurrentCulture.NumberFormat.PercentSymbol,"").Trim(),CultureInfo.CurrentCulture);
    }
    static readonly string[] lineIds={"MCH01","MCH02","MCH03","REG03","REG04","AAS03","AAS03","MCH04","LCV01","MCH05","LCV02","BOF01","BOF02","PSB01","BOF03"};
    static readonly int[][] routes={new[]{4,24},new[]{1,7},new[]{2},new[]{0,1,2},new[]{0,1,2},new[]{3,4,24},new[]{3,4,24},
        new[]{16,25},new[]{16,25},new[]{17,26,44},new[]{17,26,44},new[]{0,6},new[]{3},new[]{5,6,7},new[]{5}};
    static decimal ReferenceNeed(int[] x,int k,int[] weights=null){
        if(weights!=null&&k>=3&&k<=6){
            var sites=Distribution(x,weights);
            int n=sites[0]+sites[3]+sites[6];
            if(k<=4)return k==3?n:x[0]+x[1]+x[2]-n;
            return k==5?sites[12]+decimal.Ceiling(sites[9]*100m/124):sites[14]+decimal.Ceiling(sites[11]*100m/142);
        }
        decimal q=routes[k].Sum(i=>(decimal)x[i]);
        if(k==3||k==4)return k==3?decimal.Ceiling(q/2):decimal.Floor(q/2);
        if(k!=5&&k!=6)return q;
        Func<decimal,decimal> share=n=>k==5?decimal.Round(n*.6m):n-decimal.Round(n*.6m);
        return share(q-x[3])+decimal.Ceiling(share(x[3])*100/(k==5?124:142));
    }
    static int SelectedLimit(int[] raw,Limit l,int shift){
        if(l.Two<0||raw[l.Two]<0)return raw[l.Three];
        return shift==2||raw[l.Three]<0?raw[l.Two]:raw[l.Three];
    }
    AuditRun VerifyPlan(){
        if(source==null||invalid>=0)return null;
        var run=new AuditRun();
        var inputs=edits.Select(ParseRow).ToArray();
        var adjusted=inputs.Select(Adjusted).ToArray();
        var plans=inputs.Select(Plan).ToArray();
        var values=new ResourceValue[12][];
        for(int m=0;m<12;m++){
            run.M=m;run.K=-1;run.G=-1;run.Scope="Planning engines";
            var raw=inputs[m];var x=adjusted[m];var p=plans[m];
            var pre=PreviewValues(x);
            var before=Working(m);
            var working=new MonthPlan(before,true,BaseOrders(),baseShifts,m,baseSites[m]);
            run.Check("WIF06",Lcv(before)+AutoTotal(before)+Psb(before),demandFields.Where(i=>i!=27&&i!=28).Select(i=>(decimal)before[i]).ToArray());
            var unscaled=PreviewValues(raw);
            int[] previewIndex={13,10,11,14,15,16,17,6,6,7,7,9,12,18,8};
            run.Check("DEM01",pre[1],x[0],x[1],x[2],x[3],x[4],x[24]);
            run.Check("DEM02",pre[0],x[16]+x[25],x[17]+x[26]+x[44]);
            run.Check("DEM03",pre[2],x[5],x[6],x[7]);
            run.Check("DEM04",pre[3],pre[1],pre[0],pre[2]);
            run.Check("DEM05",AutoTotal(x)+Lcv(x)+Psb(x)+x[27],pre[3],x[27]);
            run.Check("VAL06",pre[3],demandFields.Where(i=>i!=27&&i!=28).Select(i=>(decimal)x[i]).ToArray());
            run.Check("RTE01",pre[13],x[4],x[24]);run.Check("RTE02",pre[6],x[16],x[25]);run.Check("RTE03",pre[7],x[17],x[26],x[44]);
            foreach(int i in demandFields){
                run.Scope=FieldTitle(i);run.K=inputLines[i];
                if(i==27||i==28)run.Check("GRW02",x[i],raw[i]);
                else run.Check("GRW01",x[i],Math.Abs(overrides[m,i]??raw[i]),IsActual(m)||growth== -100&&overrides[m,i]<0?0:growth);
            }
            for(int i=0;i<raw.Length;i++)if(raw[i]>=0&&baseline[m][i]>=0&&raw[i]!=baseline[m][i]){
                run.Scope=FieldTitle(i);run.K=inputLines[i];
                run.Check("WIF01",raw[i]-baseline[m][i],raw[i],baseline[m][i]);
            }
            var weights=siteWeights[m];
            for(int i=0;i<5;i++)if(HasWeights(weights,i)){
                int prior=0,total=weights[3*i]+weights[3*i+1]+weights[3*i+2];
                foreach(int j in eligiblePlants[i<3?0:1]){
                    run.K=i<3?(j==0?3:4):(j==0?5:6);run.Scope=poolNames[i]+" · "+plantNames[j];
                    int next=prior+weights[3*i+j];
                    run.Check("REG07",p.Sites[i*3+j],x[i]+(i==4?x[24]:0),next,total,prior);
                    prior=next;
                }
            }
            AuditDispatch(run,x,p);
            values[m]=Enumerable.Range(0,15).Select(k=>ResourceAt(k,raw,p)).ToArray();
            for(int k=0;k<15;k++){
                run.K=k;run.Scope=LineTitle(k);var v=At(raw,p,k);
                decimal need=v.Need,cap=v.Cap,incoming=Math.Max(0,v.Support),outgoing=Math.Max(0,-v.Support);
                decimal assigned=k==14?need:p.Lines[k].demand;
                if(k==3||k==4){
                    if(siteWeights[m]==null||!Enumerable.Range(0,3).Any(i=>HasWeights(siteWeights[m],i)))run.Check(lineIds[k],need,x[0]+x[1]+x[2]);
                    else run.Check("REG08",need,(k==3?p.North:p.South).Select(q=>(decimal)q).ToArray());
                }
                else if(k==5||k==6){
                    var a=k==5?p.ANorth:p.ASouth;
                    run.Check("AAS03",need,a.A6,Slots(a.A4,k==5?124:142));
                }else if(k==8||k==10)run.Check(lineIds[k],need,ReferenceNeed(x,k));
                else run.Check(lineIds[k],need,routes[k].Select(i=>(decimal)x[i]).ToArray());
                var sites=limits.Where(l=>inputLines[l.Three]==k).ToArray();
                int selected=k==14?0:shifts[14*m+k];
                if(k!=14){
                    run.Check("CAP06",Slot(k,m),m,14,k);
                    if(legacyShift!=0&&!dirty)run.Check("REV03",selected,legacyShift);
                    run.Check("CAP07",FixedLimit(raw,k)?1:0,sites.Count(l=>l.Two>=0&&raw[l.Two]>=0&&raw[l.Three]>=0));
                }
                foreach(var site in sites){
                    run.Scope=site.Name;
                    decimal actual=site.Three==33?p.H1:site.Three==34?p.Ennore:cap;
                    if(actual<0){run.Skip("CAP04","Supplier limit unknown");continue;}
                    if(site.Two<0||raw[site.Two]<0||raw[site.Three]<0)run.Check("CAP04",actual,k==14&&raw[29]<0?x[5]:SelectedLimit(raw,site,selected));
                    else{
                        run.Check("CAP03",actual,selected,raw[site.Three],raw[site.Two]);
                        run.Check("VAL09",1,raw[site.Three],raw[site.Two]);
                    }
                }
                run.Scope=LineTitle(k);
                if(k==4)run.Check("CAP05",cap,p.H1,p.Ennore);
                run.Check("KPI01",v.Original,ReferenceNeed(raw,k,siteWeights[m]));
                run.Check("KPI07",need,assigned,incoming,outgoing);
                var trial=TrialValue(p,x,k);var prior=TrialValue(working,before,k);
                decimal priorIn=Math.Max(0,prior.Support),priorOut=Math.Max(0,-prior.Support);
                run.Check("WIF02",trial.Need,assigned,incoming,outgoing);
                run.Check("WIF04",prior.Need,k==14?before[5]:working.Lines[k].demand,priorIn,priorOut);
                if(!prior.Unknown)run.Check("WIF05",prior.Gap,prior.Cap,priorIn,priorOut,prior.Need);
                run.Check("VAL10",v.Need,values[m][k].Need);
                run.Check("VAL12",v.Original,siteWeights[m]!=null&&k>=3&&k<=6?ReferenceNeed(raw,k,siteWeights[m]):unscaled[previewIndex[k]]);
                if(cap<0){
                    foreach(string id in new[]{"INF01","BOF04","KPI02","KPI03","KPI04","KPI05","KPI06","WIF03","VAL04","VAL05"})run.Skip(id,"H2 supplier limit unknown");
                    continue;
                }
                var advice=AssessLine(raw,p,k);
                run.Check("INF01",advice.Target,cap,v.Short);
                if(advice.Other!=null){
                    run.Check("INF02",advice.OtherShift,selected);
                    run.Check("INF03",advice.Other.Short,need,advice.Other.Cap,advice.Other.Support);
                    run.Check("INF04",advice.Reduction,v.Short,advice.Other.Short);
                    if(k==4)run.Check("INF05",advice.NorthImpact,Math.Max(0,p.North.Sum()-p.Pnr-advice.OtherTransfer),p.NorthShort);
                }
                if(k==14)run.Check("BOF04",v.Short,x[5],raw[29]<0?x[5]:raw[29]);
                run.Check("KPI02",cap,k==14&&raw[29]<0?x[5]:sites.Sum(l=>SelectedLimit(raw,l,selected)));
                run.Check("KPI03",v.Cover,need,cap,incoming,outgoing);
                run.Check("KPI05",v.Surplus,cap,incoming,outgoing,need);
                run.Check("KPI06",v.Short,need,cap,incoming,outgoing);
                run.Check("WIF03",trial.Gap,cap,incoming,outgoing,need);
                run.Check("KPI08",v.Cover+v.Surplus,cap,incoming,outgoing);
                run.Check("KPI09",values[m][k].Gap,v.Surplus,v.Short);
                run.Check("BRK09",Math.Min(need,cap),need,v.Short,incoming-outgoing);
                run.Check("COV02",v.Cover-incoming,v.Cover,incoming);
                run.Check("VAL04",need,v.Cover,v.Short);
                run.Check("VAL05",cap,v.Cover-incoming,outgoing,v.Surplus);
                if(need>0)run.Check("COV01",PercentValue(CoverageText(v)),v.Cover,need);else run.Skip("COV01","N/A");
                if(cap>0)run.Check("KPI04",PercentValue(v.Util),need,cap);else run.Skip("KPI04","N/A");
                if(k==14)continue;
                var load=p.Lines[k];
                run.Check("VAL11",trial.Gap,load.Gap);
                if(cap==0)run.Check("HTM05",load.Gap<0?1:0,assigned);
                if(need>0){
                    for(int segment=0;segment<3;segment++){
                        if(segment==1&&incoming==0)continue;
                        decimal part=segment==0?v.Cover-incoming:segment==1?incoming:v.Short;
                        run.Scope=LineTitle(k)+" · "+new[]{"local","incoming","unmet"}[segment];
                        run.Check("COV03",100*(part/need),part,need);
                    }
                    run.Scope=LineTitle(k);
                }
                run.Check("ASN01",assigned,need,incoming,outgoing);
                run.Check("ASN02",load.Gap,cap,assigned);
                if(cap>0)run.Check("HTM01",PercentValue(load.Use),assigned,cap);else run.Skip("HTM01","N/A");
                run.Check("HTM02",Tier(load.Gap,cap),cap,assigned);
            }
            run.K=-1;run.Scope="Supply checks";
            run.Check("VAL08",p.SupplyWarning.Split(new[]{" shortfall of "},StringSplitOptions.None).Length-1,
                new[]{0,1,2,7,9,11,12,14}.Select(k=>values[m][k].Unknown||values[m][k].Short>0?1m:0m).ToArray());
        }
        AuditYear(run,adjusted,plans,values);
        run.M=-1;run.G=-1;
        for(int k=0;k<resources.Length;k++){
            run.K=k;run.Scope=LineTitle(k);
            var monthsAtLine=values.Select(row=>row[k]).ToArray();
            var sum=PointValue.Sum(plans.Select((plan,i)=>At(inputs[i],plan,k)).ToArray());
            run.Check("ANN10",sum.Need,monthsAtLine.Select(v=>v.Need).ToArray());
            run.Check("ANN11",sum.Cap,monthsAtLine.Select(v=>v.Cap).ToArray());
            run.Check("ANN12",sum.Cover,sum.Need,sum.Cap,sum.Support);
            run.Check("ANN13",sum.Surplus,sum.Cap,sum.Support,sum.Need);
            run.Check("ANN17",sum.Short,sum.Need,sum.Cap,sum.Support);
            for(int month=0;month<12;month++){
                run.M=month;
                run.Check("ANN18",Skew(monthsAtLine[month].Need,sum.Need),sum.Need,monthsAtLine[month].Need);
            }
            run.M=-1;
            if(sum.Cap>0)run.Check("ANN14",PercentValue(sum.Util),sum.Need,sum.Cap);
            if(sum.Need>0)run.Check("ANN15",PercentValue(CoverageText(sum)),sum.Cover,sum.Need);
            run.Check("ANN16",sum.Original,inputs.Select((row,m)=>ReferenceNeed(row,k,siteWeights[m])).ToArray());
            if(k==3||k==4)run.Check("REV01",sum.Sent,monthsAtLine.Select(v=>Math.Abs(v.Support)).ToArray());
        }
        run.K=-1;
        AuditSources(run);
        return run;
    }
    void AuditDispatch(AuditRun r,int[] x,MonthPlan p){
        r.K=3;r.Scope="North H";
        int n=p.North.Sum(),s=p.South.Sum(),limit=p.H1+p.Ennore;
        r.Check("VAL01",x[0]+x[1]+x[2],n,s);
        r.Check("HAS02",p.BaseShort,n,p.Pnr);
        r.Check("TRF01",p.Transfer,p.BaseShort,limit-p.SouthBuilt.Sum());
        r.Check("TRF05",p.Reverse,s,limit,p.Pnr,n);
        r.Check("VAL13",p.Transfer,n-p.PnrBuilt.Sum(),limit-p.SouthBuilt.Sum());
        r.Check("TRF03",p.NorthShort,n,p.Pnr,p.Transfer);
        r.Check("VAL03",0,n-p.Lines[3].demand,p.Lines[4].demand-s);
        r.K=4;r.Scope="South H";
        r.Check("HAS03",p.SouthSpare+p.Transfer,limit,s);
        r.Check("HAS04",s-p.SouthBuilt.Sum(),s,limit);
        r.Check("TRF04",p.SouthSpare,limit,s,p.Transfer);
        int leftN=p.Pnr,leftS=limit,surplus=limit-p.SouthBuilt.Sum();
        foreach(int i in orders.Auto){
            r.K=3;r.Scope="North · "+fields[i];
            if(!HasWeights(siteWeights[p.Month],i))r.Check("REG01",p.North[i],x.Take(i).Sum(),x[i]);
            else r.Check("VAL01",x[i],p.North[i],p.Sites[3*i+1]+p.Sites[3*i+2]);
            r.Check("HAS01",p.PnrBuilt[i],p.North[i],leftN);
            r.Check("TRF02",p.Sent[i],p.North[i],p.PnrBuilt[i],surplus);
            r.Check("HAS05",p.PnrBuilt[i]+p.Sent[i],p.PnrBuilt[i],p.Sent[i]);
            r.Check("HAS06",p.North[i]-p.PnrBuilt[i]-p.Sent[i],p.North[i],p.PnrBuilt[i]+p.Sent[i]);
            leftN-=p.PnrBuilt[i];surplus-=p.Sent[i];
            r.K=4;r.Scope="South · "+fields[i];
            r.Check("REG02",p.South[i],x[i],p.North[i]);
            r.Check("HAS01",p.SouthBuilt[i],p.South[i],leftS);
            r.Check("HAS06",p.South[i]-p.SouthBuilt[i]-p.ToSouth[i],p.South[i],p.SouthBuilt[i]+p.ToSouth[i]);
            leftS-=p.SouthBuilt[i];
        }
        foreach(int i in new[]{3,4}){
            int count=x[i]+(i==4?x[24]:0),north=i==3?p.ANorth.A4:p.ANorth.A6,south=i==3?p.ASouth.A4:p.ASouth.A6;
            r.K=5;r.Scope=i==3?"A4":"Pooled A6";
            if(!HasWeights(siteWeights[p.Month],i))r.Check("REG05",north,count);
            r.Check("VAL02",count,north,south);
            r.K=6;r.Check("REG06",south,count,north);
        }
        for(int k=5;k<=6;k++){
            r.K=k;r.Scope=LineTitle(k);var a=k==5?p.ANorth:p.ASouth;
            int factor=k==5?124:142;decimal cap=p.Lines[k].capacity;
            r.Check(k==5?"AAS01":"AAS02",p.Lines[k].demand+p.Support(k)-a.A6,a.A4);
            r.Check("AAS06",a.Reserved,orders.A4First?1:0,a.A6,cap);
            r.Check("AAS04",a.Built4,a.A4,cap,a.Reserved,factor);
            r.Check("AAS05",a.Built6,a.A6,cap,a.Built4,factor);
            r.Scope=LineTitle(k)+" · A4";r.Check("AAS07",a.A4-a.Built4,a.A4,a.Built4);
            r.Scope=LineTitle(k)+" · A6";r.Check("AAS07",a.A6-a.Built6,a.A6,a.Built6);
        }
        if(p.Flow(5)!=0){
            r.K=p.Flow(5)>0?6:5;r.Scope="A-Series IUT sender";
            r.Check("TRF06",-p.Support(r.K),Math.Abs(p.A4Flow),r.K==5?124:142,Math.Abs(p.A6Flow));
            r.K=11-r.K;r.Scope="A-Series IUT receiver";
            r.Check("TRF07",p.Support(r.K),r.K==5?p.ANorth.A4:p.ASouth.A4,r.K==5?124:142,Math.Abs(p.A4Flow),Math.Abs(p.A6Flow));
        }
        if(orders.Psb!=null){
            decimal remaining=p.Lines[13].capacity;
            foreach(int i in orders.Psb){
                r.K=13;r.Scope=fields[5+i];
                r.Check("PSB02",p.PsbBuilt[i],x[5+i],remaining);remaining-=p.PsbBuilt[i];
                r.Check("PSB03",x[5+i]-p.PsbBuilt[i],x[5+i],p.PsbBuilt[i]);
            }
        }
    }
    void AuditYear(AuditRun r,int[][] year,MonthPlan[] plans,ResourceValue[][] values){
        r.K=-1;r.G=-1;r.M=-1;r.Scope=heatKeys.Length+" heatmap lines";
        var counts=HeatCounts(plans);
        var cells=values.SelectMany(row=>heatKeys.Select(k=>{
            int first=k==OverallH?3:k==OverallA?5:k;
            var lines=row.Skip(first).Take(k<0?2:1);
            return new Load(lines.Sum(v=>v.Need-v.Support),lines.Sum(v=>v.Cap));
        })).ToArray();
        r.Check("HTM03",counts[1],cells.Select(c=>c.Gap*10< -c.capacity?1m:0m).ToArray());
        r.Check("HTM04",counts[2],cells.Select(c=>c.Gap<0&&c.Gap*10>= -c.capacity?1m:0m).ToArray());
        r.Scope="H assembly";r.K=3;
        r.Check("REV01",plans.Sum(p=>p.Transfer+p.Reverse),plans.Select(p=>Math.Abs(p.North.Sum()-p.Lines[3].demand)).ToArray());
        r.K=-1;
        var totals=year.Select(PreviewValues).ToArray();
        decimal all=totals.Sum(t=>(decimal)t[3]);
        for(int i=0;i<4;i++){
            r.Scope=PreviewLabels[i];decimal total=totals.Sum(t=>(decimal)t[i]);
            r.Check("ANN01",total,totals.Select(t=>(decimal)t[i]).ToArray());
            if(i<3&&all>0)r.Check("DEM06",decimal.Round(total/all*100,1,MidpointRounding.AwayFromZero),total,all);
        }
        r.Check("REV02",all,year.Select(x=>demandFields.Where(i=>i!=27&&i!=28).Sum(i=>(decimal)x[i])).ToArray());
        r.Scope="SPU";r.K=0;
        r.Check("ANN08",plans.Sum(p=>p.Lines[0].capacity),values.Select(a=>a[0].Cap).ToArray());
        r.Check("ANN09",plans.Sum(p=>p.Lines[0].demand),values.Select(a=>a[0].Need).ToArray());
        r.Check("ANN07",plans.Sum(p=>p.Lines[0].Gap),plans.Sum(p=>p.Lines[0].capacity),plans.Sum(p=>p.Lines[0].demand));
        for(int index=-15;index<groupKeys.Length;index++){
            r.G=index<0?-1:index;r.K=index<0?-index-1:-1;
            r.Scope=index<0?LineTitle(r.K):reportTitles[index];
            int[] keys=index<0?new[]{r.K}:groupKeys[index];
            var shortfalls=new decimal[12];
            for(int m=0;m<12;m++){
                r.M=m;
                var lines=keys.Select(k=>values[m][k]).ToArray();
                var v=ResourceValue.Sum(lines,r.Scope);
                shortfalls[m]=v.Short;
                if(index>=0){
                    var lead=lines.OrderByDescending(t=>t.Short).ThenByDescending(t=>t.Unknown).ThenByDescending(t=>t.Need).First();
                    if(lead.Short>0)r.Check("BRK10",lead.Short,lines.Select(l=>l.Short).ToArray());
                    else if(!lead.Unknown)r.Check("BRK11",lead.Need,lines.Select(l=>l.Need).ToArray());
                    r.Check("BRK01",v.Need,lines.Select(l=>l.Need).ToArray());
                    r.Check("BRK03",v.Support,lines.Select(l=>l.Support).ToArray());
                    r.Check("BRK04",v.Short,lines.Select(l=>l.Short).ToArray());
                    r.Check("BRK05",v.Surplus,lines.Select(l=>l.Surplus).ToArray());
                    if(!v.Unknown)r.Check("BRK02",v.Cap,lines.Select(l=>l.Cap).ToArray());
                    else r.Skip("BRK02","Incomplete group capacity");
                }
                if(v.Unknown){r.Skip("BRK06","Unknown supplier excluded");continue;}
                r.Check("BRK06",v.Gap,v.Cap,v.Support,v.Need);
                if(v.Cap>0)r.Check("BRK07",PercentValue(v.Ratio),v.Need,v.Cap);
                r.Check("BRK08",v.Need-v.Short,v.Need,v.Short);
            }
            r.M=-1;
            if(r.K==14&&values.Any(v=>v[14].Unknown)){r.Skip("ANN02","Incomplete H2 limits");continue;}
            r.Check("ANN02",shortfalls.Sum(),shortfalls);
            r.Check("ANN03",shortfalls.Count(q=>q>0),shortfalls.Select(q=>q>0?1m:0m).ToArray());
            r.Check("ANN04",shortfalls.Max(),shortfalls);
            if(shortfalls.Max()>0){
                var periods=Enumerable.Range(1,12);
                r.Check("ANN05",Array.FindIndex(shortfalls,q=>q>0)+1,periods.Where(i=>shortfalls[i-1]>0).Select(i=>(decimal)i).ToArray());
                r.Check("ANN06",Array.IndexOf(shortfalls,shortfalls.Max())+1,periods.Where(i=>shortfalls[i-1]==shortfalls.Max()).Select(i=>(decimal)i).ToArray());
            }
        }
    }
    void AuditSources(AuditRun r){
        r.G=-1;
        for(int m=0;m<12;m++){
            r.M=m;
            var evidence=ActiveEvidence.Elements("input").Where(e=>(int)e.Attribute("month")==m).ToDictionary(e=>(int)e.Attribute("field"));
            foreach(int i in Enumerable.Range(0,fields.Length)){
                r.K=inputLines[i];r.Scope=FieldTitle(i);
                XElement e;
                if(!evidence.TryGetValue(i,out e)){
                    if(baseline[m][i]>=0)r.Skip(demandFields.Contains(i)?"IMP01":"IMP02",NoReference);
                    continue;
                }
                decimal parsed;
                if(!decimal.TryParse((string)e.Attribute("parsed"),NumberStyles.Float,CultureInfo.InvariantCulture,out parsed))continue;
                if(e.Value.Contains(NoReference)){r.Skip(demandFields.Contains(i)?"IMP01":"IMP02",NoReference);continue;}
                if(demandFields.Contains(i)){
                    r.Check("IMP01",parsed,parsed);
                    if(e.Attribute("reconcile")!=null)
                        r.Check("IMP08",parsed,Numbers((string)e.Attribute("reconcile")).Select(n=>(decimal)n).ToArray());
                    if(e.Value.StartsWith("Sheet 4")){
                        var nums=Regex.Matches(e.Value,@"\(([0-9,]+)\)").Cast<Match>().Select(t=>decimal.Parse(t.Groups[1].Value,CultureInfo.InvariantCulture)).ToArray();
                        if(nums.Length>0)r.Check("IMP06",parsed,nums);
                    }
                }else{
                    int accepted=(int)e.Attribute("accepted");
                    if(accepted>=0)r.Check("CAP02",AnnualizedLimit(accepted),accepted);
                    if(e.Value.Contains("floor(2S")){
                        var l=limits.First(a=>a.Three==i);
                        if(evidence.ContainsKey(l.Two))r.Check("CAP01",accepted,(int)evidence[l.Two].Attribute("accepted"));
                        else r.Skip("CAP01",NoReference);
                    }else {
                        decimal raw;
                        if(decimal.TryParse((string)e.Attribute("raw"),NumberStyles.Float|NumberStyles.AllowThousands,CultureInfo.InvariantCulture,out raw))
                            r.Check("IMP02",parsed,raw);
                        else r.Check("IMP02",decimal.Floor(parsed),parsed);
                    }
                }
                if(e.Value.StartsWith("Mapped")){
                    decimal cell;
                    if(decimal.TryParse(e.Value.Split(' ').Last(),NumberStyles.Float|NumberStyles.AllowThousands,CultureInfo.InvariantCulture,out cell))
                        r.Check("IMP07",parsed,cell);
                    else r.Skip("IMP07","Raw mapped quantity unavailable");
                }
            }
        }
        r.K=-1;r.M=-1;r.Scope="PowerPoint";
        var rows=ActiveEvidence.Elements("ppt").ToArray();
        if(rows.Length==0&&ActiveEvidence.Elements("input").Any(e=>e.Value.Contains("slide ")))
            foreach(string id in new[]{"IMP03","IMP04","IMP05","VAL07"})r.Skip(id,"Slide totals were not retained in this revision");
        foreach(var row in rows){
            r.Scope=(string)row.Attribute("ref");
            r.M=(int)row.Attribute("month");
            r.Check((string)row.Attribute("rule"),(decimal)row.Attribute("actual"),Numbers(row.Value).Select(v=>(decimal)v).ToArray());
        }
        foreach(var f in formulas.Where(f=>!r.Rows.Any(c=>c.Rule==f))){
            r.K=r.M=r.G=-1;r.Scope="Current plan";r.Skip(f.Id,"N/A");
        }
    }
#if !DEMO
    public static string CheckAudit(){
        var run=new AuditRun();
        run.Check("KPI06",392,5306,4480,434,0);
        run.Check("KPI06",393,5306,4480,434,0);
        run.Check("KPI06",1672,5306,3200,434,0);
        run.Check("KPI04",118.4m,5306,4480);
        run.Check("HTM01",108.8m,4872,4480);
        run.Check("AAS01",2,2);
        run.Check("GRW01",17,15,10);
        if(run.Rows.Count(t=>t.Status=="Failed")!=1||run.Rows[1].Delta!=1)throw new InvalidDataException("Audit mismatch detection");
        foreach(var f in formulas){
            if(!categories.Any(c=>c.StartsWith(f.Category+" "))||f.Uses.Any(u=>!locations.ContainsKey(u))||String.IsNullOrWhiteSpace(f.Explanation))
                throw new InvalidDataException("Unmapped formula "+f.Id);
        }
        return "Verified "+formulas.Length+" formula definitions, location keys, rounding and deliberate mismatch.";
    }
#endif
}
