using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Data.OleDb;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public partial class Planner : Window {
    static readonly string[] fields = {"H4","H6 2V","H6 4V","A4","A6","PSB H2","PSB H4","PSB H6 2V",
        "H North / PNR","H South / H1","H South / Ennore","A North / PNR","A South / Ennore","A6 / SPU","H6 2V / pooled","H6 4V / pooled",
        "P15","ZD30","P15 machining 3S","P15 assembly 2S","ZD30 machining 3S","ZD30 assembly 2S","H4 BOF","A4 BOF",
        "PSB A6","PSB P15","MHCV ZD30","SPD engines","SPD blocks","H2 BOF (optional)","H1 PSB 2S","H1 PSB 3S",
        "H PNR 3S","H H1 3S","H Ennore 3S","A PNR 3S","A Ennore 3S","P15 assembly 3S","ZD30 assembly 3S",
        "A6 SPU 2S","H6 2V 2S","H6 4V 2S","P15 machining 2S","ZD30 machining 2S","PSB ZD30"};
    static readonly string[] months = Enumerable.Range(0,12).Select(i=>new DateTime(2026,4,1).AddMonths(i).ToString("MMM yyyy",CultureInfo.InvariantCulture)).ToArray();
    int[][] source;
    readonly string[][] edits = new string[12][];
    readonly TextBox[] inputs = new TextBox[fields.Length];
    readonly StackPanel results = new StackPanel();
    ComboBox period;

    bool loading;
    int[][] sample;
    static string SamplePath { get {return Path.Combine(Path.GetDirectoryName(typeof(Planner).Assembly.Location),"Sample-Demand.xls");} }
    static OleDbConnection Connect(bool create,string file=null,bool header=true){
        var b=new OleDbConnectionStringBuilder{Provider="Microsoft.Jet.OLEDB.4.0",DataSource=file??SamplePath};
        b["Extended Properties"]=header?"Excel 8.0;HDR=YES":"Excel 8.0;HDR=NO;IMEX=1";
        if(!create)b["Mode"]="Read";
        var db=new OleDbConnection(b.ConnectionString);db.Open();return db;
    }
    static string MonthKey(int m){return new DateTime(2026,4,1).AddMonths(m).ToString("yyyy-MM",CultureInfo.InvariantCulture);}
    public static void MakeSample(){
        if(File.Exists(SamplePath))throw new IOException("Sample already exists");
        using(var db=Connect(true))
        using(var cmd=db.CreateCommand()){
            cmd.CommandText="CREATE TABLE Demand ([Period] VARCHAR(7), [AutoH4] DOUBLE, [AutoH6_2V] DOUBLE, [AutoH6_4V] DOUBLE, [A4] DOUBLE, [A6] DOUBLE, [PSB_H2] DOUBLE, [PSB_H4] DOUBLE, [PSB_H6] DOUBLE, [P15] DOUBLE, [ZD30] DOUBLE)";
            cmd.ExecuteNonQuery();
            for(int i=0;i<12;i++){
                var v=new[]{1200+250*i,1400+390*i,i==0?0:700+420*i,350+110*i,i==7?1600:500+150*i,75+7*i,250+35*i,410+47*i,4000+540*i,400+60*i};
                cmd.CommandText="INSERT INTO [Demand$] VALUES ('"+MonthKey(i)+"',"+String.Join(",",v)+")";cmd.ExecuteNonQuery();
            }
        }
    }
    static int[][] ReadDemand(string file,int[][] source){return ParseDemand(file,source,null);}
    static int[][] ParseDemand(string file,int[][] source,System.Collections.Generic.Dictionary<string,string> trace){
        var locations=new Dictionary<string[],string>();
        var records=WorkbookRows(file,"DEMAND",locations).Where(r=>r.Any(c=>!String.IsNullOrWhiteSpace(c)))
            .SkipWhile(r=>!InputHeader(r,"DEMAND")).Take(14).ToArray();
        if(records.Length==0&&Path.GetExtension(file).Equals(".xlsx",StringComparison.OrdinalIgnoreCase))return SectionDemand(ReadMappingSheets(file),source,trace)??ReadBookInputs(file,source,trace);
        return ParseModelTable(records,source,trace,locations);
    }
    static int[][] ParseModelTable(string[][] records,int[][] source,Dictionary<string,string> trace,Dictionary<string[],string> locations){
        var names=new[]{"Period","AutoH4","AutoH6_2V","AutoH6_4V","A4","A6","PSB_H2","PSB_H4","PSB_H6","P15","ZD30","PSB_A6","PSB_P15","MHCV_ZD30","SPD_Eng","SPD_Blocks","PSB_ZD30"};
        var data=CopyPlan(source,true);
        if(records.Length!=13)throw new InvalidDataException("Expected a Period header and 12 monthly demand rows.");
        var keys=names.Select(ImportKey).ToArray();
        var headers=records[0].Select(DemandHeader).ToArray();
        if(records.Skip(1).Any(r=>r.Length!=headers.Length||r.Where((v,i)=>!String.IsNullOrWhiteSpace(v)&&headers[i]=="").Any()))
            throw new InvalidDataException("Check for missing headers or inconsistent columns.");
        if(headers.Any(h=>h!=""&&!keys.Contains(h)))throw new InvalidDataException("Unexpected column in demand table.");
        if(headers.Where(h=>h!="").GroupBy(h=>h).Any(g=>g.Count()>1))throw new InvalidDataException("Duplicate demand column.");
        var columns=keys.Select(k=>Array.IndexOf(headers,k)).ToArray();
        for(int j=0;j<=10;j++)if(columns[j]<0)throw new InvalidDataException("Missing demand column "+names[j]);
        var seen=new HashSet<int>();
        foreach(var row in records.Skip(1)){
            string periodKey=(row[columns[0]]??"").Trim();
            int m=MonthIndex(periodKey);
            if(m<0||!seen.Add(m))throw new InvalidDataException("Duplicate or invalid FY27 period: "+periodKey+". Use YYYY-MM.");
            for(int j=1;j<names.Length;j++){
                if(trace!=null)trace[demandFields[j-1].ToString()]=columns[j]<0?"Optional column absent · zero":names[j]+"  /  column "+(columns[j]+1);
                if(columns[j]<0)continue;
                if(trace!=null&&locations.ContainsKey(row))trace[demandFields[j-1]+"@"+m]=locations[row]+" · "+trace[demandFields[j-1].ToString()];
                data[m][demandFields[j-1]]=Units(row[columns[j]],names[j]+" "+MonthKey(m));
            }
        }
        return data;
    }

    // Read only the supplied template. Rebuild totals from numeric detail cells.
    static XElement Part(ZipArchive zip,string name) {
        return XmlPart(zip,"xl/"+name+".xml");
    }
    static int[][] ReadBook(string file) {return ReadBookInputs(file,null);}
    static int[][] ReadBookInputs(string file,int[][] capacity,Dictionary<string,string> trace=null) {
        var source=new int[12][];
        using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)) {
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var strings=Part(zip,"sharedStrings").Elements(ns+"si").Select(x=>x.Value).ToArray();
            var sheets=new Dictionary<string,string>[5];
            for(int i=1;i<=4;i++) {
                var sheet=sheets[i]=new Dictionary<string,string>();
                foreach(var cell in Part(zip,"worksheets/sheet"+i).Descendants(ns+"c")) {
                    var v=(string)cell.Element(ns+"v");
                    if(v==null || cell.Element(ns+"f")!=null) continue;
                    var t=(string)cell.Attribute("t");
                    if(t==null || t=="n" || t=="s") sheet.Add((string)cell.Attribute("r"),t=="s"?strings[int.Parse(v)].Trim():v);
                }
            }
            Action<int,string,string> check=(n,key,expected)=>{
                string actual;
                if(!sheets[n].TryGetValue(key,out actual) || actual!=expected)
                    throw new InvalidDataException("Unexpected template at sheet "+n+", "+key+". Expected "+expected);
            };
            Func<int,string,int> qty=(n,key)=>{
                decimal v; string cell;
                if(!sheets[n].TryGetValue(key,out cell) || !decimal.TryParse(cell,NumberStyles.Float,CultureInfo.InvariantCulture,out v)
                    || v<0 || v>9999999 || Math.Abs(v-Math.Round(v))>0.000001m)
                    throw new InvalidDataException("Check numeric input on sheet "+n+", "+key);
                return (int)Math.Round(v);
            };
            check(2,"B3","P15");check(2,"B4","ZD30");check(2,"B11","A4");check(2,"B12","A6");
            check(4,"C13","H4 Total");check(4,"C33","H6 Total");
            for(int r=3;r<=5;r++) check(3,"C"+r,new[]{"H2","H4","H6"}[r-3]);
            for(int m=0;m<12;m++) {
                string a=((char)('D'+m)).ToString(), b=((char)('C'+m)).ToString();
                string header=months[m].Substring(0,3)+"'"+months[m].Substring(6);
                check(2,b+"2",header);check(3,a+"2",header);check(4,a+"2",header);
                int[] x=source[m]=new int[fields.Length];
                for(int r=4;r<=32;r++) {
                    if(r==13) continue;
                    string label=sheets[4]["C"+r];
                    bool four=label.Contains("H6 4V");
                    if(four!=(r==24 || r==25) || (r<13)!=label.StartsWith("H4"))
                        throw new InvalidDataException("Review Auto variant at C"+r);
                    int index=r<13?0:four?2:1;
                    int value=qty(4,a+r);x[index]+=value;
                    if(trace!=null){
                        string key=index+"@"+m;
                        trace[key]=(trace.ContainsKey(key)?trace[key]+" + ":"Sheet 4 · ")+a+r+" ("+Num(value)+")";
                    }
                }
                if(trace!=null){
                    foreach(int i in demandFields)if(i>=3)trace[i+"@"+m]="Legacy combined fields · no separate input";
                    foreach(int i in new[]{3,4,16,17})trace[i+"@"+m]="Sheet 2 · "+b+(i<5?i+8:i-13)+(i==3?"":" · pooled");
                    for(int j=0;j<3;j++)trace[(5+j)+"@"+m]="Sheet 3 · "+a+(3+j);
                }
                x[3]=qty(2,b+"11");x[4]=qty(2,b+"12");
                for(int j=0;j<3;j++) x[5+j]=qty(3,a+(3+j));
                x[16]=qty(2,b+"3");x[17]=qty(2,b+"4");
                x[29]=-1;
            }
        }
        if(capacity==null)ReadCapacity(file,source,trace);
        else for(int m=0;m<12;m++)foreach(int i in capacityFields)source[m][i]=capacity[m][i];
        return source;
    }
    void Reset(int m) { siteWeights[m]=baseSites[m]; foreach(int i in demandFields)overrides[m,i]=baseOverrides[m,i]; edits[m]=baseline[m].Select(v=>v<0?"":v.ToString()).ToArray(); }
    static int[] Split(int[] x) {
        // Keep the total balanced, giving North the first odd unit in priority order.
        int[] north=new int[3]; int prior=0;
        for(int i=0;i<3;i++){north[i]=(prior+x[i]+1)/2-(prior+1)/2;prior+=x[i];}
        return north;
    }
    static int[] Allocate(int[] need,int available,int[] order=null) {
        int[] built=new int[3];
        foreach(int i in order??new[]{0,1,2}){built[i]=Math.Min(need[i],available);available-=built[i];}
        return built;
    }
    static Brush Ink(string c) {return (Brush)new BrushConverter().ConvertFromString(c);}
    static TextBlock Label(string s,int size,string color,bool strong=false) {
        return new TextBlock{Text=s,FontSize=size,Foreground=Ink(color),FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
    }
    static void Section(StackPanel p,string s) {
        var t=Label(s,15,Ocean,true); t.Margin=new Thickness(0,14,0,7);p.Children.Add(t);
    }
    void Row(string name,string demand,string limit,string gap,bool alert=false,bool heading=false) {
        var g=new Grid();
        foreach(int w in new[]{37,21,21,21}) g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)});
        var values=new[]{name,demand,limit,gap};
        for(int i=0;i<4;i++){
            var t=Label(values[i],heading?12:14,heading?"#536879":i==3&&alert?"#AE321F":"#183447",heading||i==3);
            t.TextAlignment=i==0?TextAlignment.Left:TextAlignment.Right;
            t.Margin=new Thickness(6,5,6,5);Grid.SetColumn(t,i);g.Children.Add(t);
        }
        if(alert)g.Background=Ink("#FFF1E9");
        results.Children.Add(g);
    }
    void Gap(string name,decimal load,decimal capacity) {
        Row(name,load.ToString("#,##0.##"),capacity.ToString("#,##0.##"),(capacity-load).ToString("+#,##0.##;-#,##0.##;0"),load>capacity);
    }
    void Calculate() {
        results.Children.Clear();
        int[] x;
        try{x=ParseRow(edits[period.SelectedIndex]);}
        catch(Exception ex){Section(results,"CHECK INPUT");results.Children.Add(Label(ex.Message,15,Warn));return;}
        var raw=x;
        var plan=Plan(raw,period.SelectedIndex);x=Adjusted(raw,period.SelectedIndex);
        if(tab!=2&&invalid<0){
            Section(results,"Selected scope");
            var scoped=PointValue.Sum(matches.Select(k=>OverviewPoint(raw,plan,k)).ToArray());
            results.Children.Add(Label(DetailsText(scoped,months[period.SelectedIndex]),16,Dark,true));
        }
        Section(results,months[period.SelectedIndex]+"    /    Assembly demand · all engines");
        Row("LCV","Auto","PSB","Total",false,true);
        Row(Num(Lcv(x)),Num(AutoTotal(x)),Num(Psb(x)),Num(Lcv(x)+AutoTotal(x)+Psb(x)));
        Section(results,"MACHINING   /   SHARED DEMAND");
        Row("Resource","Demand","Capacity","Gap",false,true);
        for(int i=0;i<3;i++)Gap(fields[13+i],plan.Lines[i].demand,plan.Lines[i].capacity);
        if((tab==2?breakTab==1:IsH)&&plan.Flow(3)!=0){
        Section(results,"H ASSEMBLY + TEST     /     NORTH AND SOUTH");
        results.Children.Add(Label(plan.NorthText,15,plan.NorthShort>0?Warn:Green,true));
        results.Children.Add(Label(plan.SouthText,15,Muted));
        if(plan.SupplyWarning.Length>0)results.Children.Add(Label(plan.SupplyWarning,14,Warn,true));
        Row("North priority","Required","PNR","From South",false,true);
        foreach(int i in orders.Auto)Row(fields[i],Num(plan.North[i]),Num(plan.PnrBuilt[i]),Num(plan.Sent[i]));
        Row("North result","Required","Covered","Shortfall",false,true);
        foreach(int i in orders.Auto){
            int covered=plan.PnrBuilt[i]+plan.Sent[i],gap=plan.North[i]-covered;
            Row(fields[i],Num(plan.North[i]),Num(covered),Num(gap),gap>0);
        }
        Row("South local","Required","Covered","Shortfall",false,true);
        foreach(int i in orders.Auto){
            int gap=plan.South[i]-plan.SouthBuilt[i]-plan.ToSouth[i];
            Row(fields[i],Num(plan.South[i]),Num(plan.SouthBuilt[i]+plan.ToSouth[i]),Num(gap),gap>0);
        }
        }
        Section(results,"A ASSEMBLY     /     WHOLE A6-EQUIVALENT SLOTS");
        Row("Share / factor","Load","Capacity","Gap",false,true);
        Gap("North / 1.24",plan.Lines[5].demand,plan.Lines[5].capacity);
        Gap("South / 1.42",plan.Lines[6].demand,plan.Lines[6].capacity);
        results.Children.Add(Label(plan.Direction(5),14,Ocean,true));
        foreach(var a in new[]{plan.ANorth,plan.ASouth}){
            Row(a==plan.ANorth?"North":"South","Required","Covered","Shortfall",false,true);
            foreach(int i in orders.A4First?new[]{3,4}:new[]{4,3}){
                int required=i==3?a.A4:a.A6,covered=i==3?a.Built4:a.Built6;
                covered+=Math.Max(0,(a==plan.ANorth?1:-1)*(i==3?plan.A4Flow:plan.A6Flow));
                Row(fields[i],Num(required),Num(covered),Num(required-covered),covered<required);
            }
        }
        Section(results,"PSB ASSEMBLY    /    H1");
        Row("Resource","Demand","Capacity","Gap",false,true);
        Gap("H1 PSB",Psb(x),plan.Lines[13].capacity);
        if(orders.Psb==null)results.Children.Add(Label("Choose PSB priority in What-if Analysis for engine-level allocation.",15,Warn));
        else{
            Row("PSB priority","Required","Covered","Shortfall",false,true);
            foreach(int i in orders.Psb){
                int gap=x[5+i]-plan.PsbBuilt[i];
                Row(fields[5+i],Num(x[5+i]),Num(plan.PsbBuilt[i]),Num(gap),gap>0);
            }
        }
        Section(results,"BOF    /    BOUGHT OUT FINISHED");
        Row("Supplier","Required","Reference","Gap",false,true);
        if(x[29]<0)Row("H2",Num(x[5]),Num(x[5]),"All met");else Gap("H2",x[5],x[29]);
        Gap("H4",x[0]+x[6],x[22]);Gap("A4",x[3],x[23]);
        Section(results,"LCV    /    H1");
        Row("Resource","Demand","Capacity","Gap",false,true);
        for(int i=7;i<=10;i++)Gap(resources[i],plan.Lines[i].demand,plan.Lines[i].capacity);
        Section(results,"REFERENCE ONLY    /    EXCLUDED FROM CAPACITY");
        results.Children.Add(Label("SPD engines   "+Num(x[27])+"     ·     Cylinder blocks   "+Num(x[28]),15,Muted));
        Section(results,"FY 2026–27     /     A6 MACHINING");
        int total=0,cap=0,shortfall=0;
        for(int m=0;m<12;m++){
            if(invalid>=0)return;
            var line=Plan(ParseRow(edits[m]),m).Lines[0];
            int d=(int)line.demand,c=(int)line.capacity;
            total+=d;cap+=c;shortfall+=Math.Max(0,d-c);
        }
        Row("SPU","Demand","Capacity","Net gap",false,true);Gap("Full year",total,cap);
        results.Children.Add(Label("Sum of monthly shortfalls: "+shortfall.ToString("N0")+" engines",14,"#183447",true));
        Section(results,"PLANNING ASSUMPTIONS");
        results.Children.Add(Label("Assembly assumes available parts. Shift selection uses available line limits. Capacity rounds down and A-equivalent slots round up. Verify machining and purchased supply before scheduling.",13,"#536879"));
    }
    void ShowMonth(){
        loading=true;
        int m=period.SelectedIndex;
        int[] x=null;
        try{x=Adjusted(ParseRow(edits[m]),m);}catch(InvalidDataException){}
        for(int i=0;i<inputs.Length;i++) inputs[i].Text=x!=null&&demandFields.Contains(i)?EditorUnits(x,i).ToString():edits[m][i];
        if(x==null&&Valid(edits[m][17])&&Valid(edits[m][26])){
            var pair=new int[fields.Length];pair[17]=int.Parse(edits[m][17]);pair[26]=int.Parse(edits[m][26]);
            inputs[17].Text=EditorUnits(Adjusted(pair,m),17).ToString();
        }
        Ui<System.Windows.Controls.Primitives.UniformGrid>("Fields").IsEnabled=!IsActual(m);
        Ui<StackPanel>("DemandTools").IsEnabled=!IsActual(m);
        Btn("Reset").IsEnabled=!IsActual(m);
        loading=false;RefreshView();
    }
    [STAThread] public static void Main(){
        try{new Application().Run(new Planner());}
        catch(Exception e){MessageBox.Show(e.Message,"Cannot open engine planner");}
    }
#if !DEMO
    public static string CheckFY27(string deck,string workbook){
        var original=ReadBook(workbook);
        var rows=ReadSlides(deck,original,null);
        int[] monthly={19259,19727,20464,20912,21058,23927,23975,24432,26772,27336,27979,30565};
        if(rows.Sum(x=>Lcv(x))!=89465||rows.Sum(x=>AutoTotal(x))!=160020||rows.Sum(x=>Psb(x))!=36921||
           rows.Sum(x=>x[27])!=4350||rows.Sum(x=>x[28])!=9600||rows.Sum(x=>x[24])!=457||
           rows.Sum(x=>x[25])!=2622||rows.Sum(x=>x[26])!=278)throw new Exception("FY27 source mapping");
        for(int m=0;m<12;m++){
            var x=rows[m];
            if(Lcv(x)+Psb(x)+AutoTotal(x)!=monthly[m]||x[29]!=-1||x[13]!=1600||x[35]!=2028||x[32]!=2646)
                throw new Exception("Demand or limits for "+months[m]);
            if(!PreviewValues(original[m]).Take(4).SequenceEqual(PreviewValues(x).Take(4)))throw new Exception("Workbook comparison");
            foreach(var auto in permutations)foreach(var psb in permutations)foreach(bool first in new[]{true,false}){
                var p=new MonthPlan(x,true,new Orders{Auto=auto,Psb=psb,A4First=first});
                if(p.Lines[1].demand!=x[1]+x[7]||p.Lines[11].demand!=x[0]+x[6]||p.Lines[0].demand!=x[4]+x[24]||
                    p.Lines[7].demand+p.Lines[9].demand!=Lcv(x)||p.PsbBuilt.Sum()!=Math.Min(Psb(x),4410)||
                    p.ANorth.A6+p.ASouth.A6!=x[4]+x[24]||p.North.Sum()+p.South.Sum()!=x[0]+x[1]+x[2])
                    throw new Exception("Conservation "+months[m]);
                if(p.Lines[13].capacity!=(Psb(x)>3150?4410:3150))throw new Exception("PSB monthly shift");
            }
        }
        var t=(int[])rows[0].Clone();
        var april=new MonthPlan(t,true);
        if(april.Transfer!=1948||april.Lines[5].demand!=605||april.Lines[6].demand!=384||
           april.Lines[11].Gap!=-252||april.PsbBuilt!=null||april.Lines[1].demand!=4965)
            throw new Exception("April result");
        t[11]=100;t[35]=120;t[30]=100;t[31]=120;t[29]=0;
        var a=new MonthPlan(t,true,new Orders{Psb=permutations[0]});
        var b=new MonthPlan(t,true,new Orders{Psb=permutations[5],A4First=false,Auto=permutations[5]});
        if(a.ANorth.Built4!=148||a.ANorth.Built6!=0||b.ANorth.Built6!=120||b.ANorth.Built4!=0||
           a.PsbBuilt[0]!=120||b.PsbBuilt[2]!=120||a.PnrBuilt[0]!=1740||b.PnrBuilt[2]!=1111||
           !a.SupplyWarning.Contains("H2 BOF shortfall"))throw new Exception("Allocation priorities");
        t[8]=-1;t[32]=2456;t[27]=999;t[28]=999;
        if(new MonthPlan(t,false).Pnr!=2456||new MonthPlan(t,true).Pnr!=2456||Lcv(t)+AutoTotal(t)+Psb(t)!=19259)
            throw new Exception("3S only or reference exclusion");
        return "FY27 passed. All 12 months, 864 priority combinations, actual shift limits, supply checks and source reconciliation.";
    }
    public static string Check(){
        var p=new Planner(Path.Combine(Path.GetTempPath(),"PlannerCheck-"+Guid.NewGuid().ToString("N")));
        p.source=ReadBook(DefaultBook);p.savedCapacity=CopyPlan(p.source,true);p.Activate(null,Path.GetFileName(DefaultBook));
        CheckPlanning();
        var april=new MonthPlan(p.source[0],true);
        var july=new MonthPlan(p.source[3],true);
        if(april.Transfer!=1948||april.NorthShort!=0||april.SouthSpare!=884||july.NorthShort!=541)throw new Exception("H monthly plan mismatch");
        if(p.processBox.SelectedItem.ToString()!="Machining"||p.familyBox.SelectedIndex!=0||p.shifts.Any(i=>i!=2))throw new Exception("Startup filters");
        p.processBox.SelectedIndex=1;
        p.ChangeShift(SelectedLines,3,3);
        for(int k=0;k<resources.Length;k++){
            int expected=p.matches.Contains(k)&&!FixedLimit(p.source[3],k)?3:2;
            if(p.shifts[Slot(k,3)]!=expected||p.shifts[Slot(k,4)]!=2)throw new Exception("Grouped monthly shifts");
        }
        p.ChangeShift(SelectedLines,-1,2);
        if(p.shifts.Any(n=>n!=2))throw new Exception("Grouped annual shifts");
        p.OpenLine(3,3);
        if(p.matches.Length!=1||p.FocusKey!=3)throw new Exception("North selection failed");
        p.OpenLine(14,0);
        var h2=p.At(p.source[0],p.Plan(p.source[0],0),14);
        if(h2.Need!=h2.Cap||h2.Short!=0)throw new Exception("H2 assumed capacity");
        p.OpenLine(4,0);
        p.plantBox.SelectedItem="H1";
        var splitRow=new[]{100,100,100}.Concat(p.source[0].Skip(3)).ToArray();
        var splitPlan=p.Plan(splitRow,0);
        if(p.AssemblyNeed(4,splitRow,splitPlan)!=90)throw new Exception("H1 share");
        p.plantBox.SelectedItem="Ennore";
        if(p.AssemblyNeed(4,splitRow,splitPlan)!=60)throw new Exception("Ennore share");
        p.processBox.SelectedIndex=0;
        if(!p.matches.SequenceEqual(new[]{11,1,2}))throw new Exception("H machining scope");
        p.familyBox.SelectedItem="A";
        if(!p.matches.SequenceEqual(new[]{12,0}))throw new Exception("A machining scope");
        splitRow[29]=0;
        if(p.At(splitRow,p.Plan(splitRow,0),14).Short!=splitRow[5])throw new Exception("Explicit H2 zero limit");
        p.OpenLine(3,0);
        var x=p.source[11];
        if(x[4]-x[13]!=425 || Equivalent(x,true)!=1506 || Equivalent(x,false)!=980 ||
            p.source.Sum(v=>v[1])!=55274 || p.source.Sum(v=>v[5]+v[6]+v[7])!=36921 ||
            !Allocate(new[]{4000,4500,3000},10000).SequenceEqual(new[]{4000,4500,1500})) throw new Exception("Fixture mismatch");
        for(int m=0;m<12;m++){
            p.period.SelectedIndex=m;
            if(p.results.Children.Count<20 || Split(p.source[m]).Sum()!=(p.source[m].Take(3).Sum()+1)/2)throw new Exception("Month failed");
        }
        p.inputs[13].Text="1650";
        if(!p.results.Children.OfType<Grid>().First(g=>g.Children.OfType<TextBlock>().Any(t=>t.Text=="A6 / SPU")).Children.OfType<TextBlock>().Any(t=>t.Text=="-375")) throw new Exception("Edit failed");
        p.inputs[13].Text="-1";if(p.results.Children.Count!=2)throw new Exception("Invalid value accepted");
        p.Reset(11);p.ShowMonth();
        p.Measure(new Size(1000,820));p.Arrange(new Rect(0,0,1000,820));
        p.Activate(ReadDemand(SamplePath,p.source),Path.GetFileName(SamplePath));
        p.Ui<Grid>("Plot").Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(p.period.SelectedIndex!=0 || !p.Txt("Hint").Text.Contains("Apr 2026"))throw new Exception("Chart month failed");
        var filter=p.Ui<CheckBox>("Filter");filter.IsChecked=true;p.Draw();
        if(p.Ui<StackPanel>("Lines").Children.OfType<Button>().Any(b=>System.Windows.Automation.AutomationProperties.GetName(b).Contains("Surplus")))throw new Exception("Filter failed");
        p.period.SelectedIndex=11;
        p.Ui<StackPanel>("Lines").Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(p.resourceBox.SelectedIndex==0)throw new Exception("Line selection failed");
        p.Navigate(1);p.inputs[4].Text="-1";p.Navigate(0);
        if(p.Ui<StackPanel>("Summary").Visibility!=Visibility.Collapsed)throw new Exception("Stale summary");
        p.Navigate(1);p.Reset(11);p.ShowMonth();p.Navigate(0);
        if(p.sample[0][2]!=0 || p.sample[7][4]!=1600 || p.sample[11][4]!=2150 || p.sample[11][13]!=1600)throw new Exception("Fake data mismatch");
        p.Reset(11);p.ShowMonth();p.SetGrowth(0);p.RefreshView();
        if(p.inputs[4].Text!="2150" || !p.results.Children.OfType<Grid>().Any(g=>g.Children.OfType<TextBlock>().Any(t=>t.Text=="-550")))throw new Exception("Sample preview failed");
        p.shifts=Schedule(3);p.RefreshView();
        if(!p.results.Children.OfType<Grid>().Any(g=>g.Children.OfType<TextBlock>().Any(t=>t.Text=="2,028")))throw new Exception("Shift multiplier failed");
        return "Passed monthly shifts, PNR-first transfers, conservation, site allocations, H2 assumptions, XLS, all months, H priority, external totals, A equivalents, edits and validation.";
    }
    static void CheckPlanning(){
        if(Skew(229,2400)!=-15||Skew(171,2400)!=15||Skew(0,0)!=0)throw new Exception("Monthly Skew rounding");
        if(Tier(0,0)!=0||Tier(-10,100)!=1||Tier(-11,100)!=2||Tier(-1,0)!=2||Tier(0,-1)!=3)throw new Exception("Traffic thresholds");
        var net=PointValue.Sum(new[]{Service(0,120,100,0,0),Service(0,80,100,0,0)});
        if(net.Short!=0||net.Surplus!=0||net.Cover!=200)throw new Exception("Annual balance");
        if(DisplayShare(100,90,120)!=75||DisplayShare(100,30,120)!=25||DisplayShare(0,0,0)!=0)
            throw new Exception("Proportional serviced demand");
        var incoming=Service(120,120,100,15,15);
        var outgoing=Service(70,70,100,15,-15);
        if(!BarParts(incoming).SequenceEqual(new decimal[]{100,0,5,15})||
           !BarParts(outgoing).SequenceEqual(new decimal[]{70,15,0,15})||
           !BarParts(Service(105,105,100,0,0)).SequenceEqual(new decimal[]{100,0,5,0}))
            throw new Exception("Monthly status bars");
        var sampleRow=new int[45];sampleRow[3]=1000;
        sampleRow[11]=600;sampleRow[12]=200;
        var reverse=new MonthPlan(sampleRow,true,null,Schedule(2));
        var combinedA=HeatLoad(reverse,OverallA);
        if(heatKeys.Length!=15||combinedA.Gap!=reverse.Lines[5].Gap+reverse.Lines[6].Gap)
            throw new Exception("Overall A Assembly after transfers");
        if(reverse.A4Flow!=-116||reverse.NorthSlots!=-94||reverse.SouthSlots!=82||reverse.Lines[6].Gap!=0)throw new Exception("PNR A4 export");
        sampleRow[11]=400;sampleRow[12]=400;
        var forward=new MonthPlan(sampleRow,true,null,Schedule(2));
        if(forward.A4Flow!=104||forward.SouthSlots!=-74||forward.NorthSlots!=84||forward.Lines[5].Gap!=0)throw new Exception("Ennore A4 export");
        sampleRow[12]=100;
        if(new MonthPlan(sampleRow,true,null,Schedule(2)).Flow(5)!=0)throw new Exception("Both short");
        // North and South each need 100. PNR can build 70 after its own shift.
        var x=new int[fields.Length];
        x[0]=120;x[1]=40;x[2]=40;x[8]=50;x[9]=70;x[10]=80;
        x[32]=70;x[33]=98;x[34]=112;
        var p=new MonthPlan(x,true);
        if(p.Pnr!=70||p.Transfer!=30||p.SouthSpare!=20||p.NorthShort!=0||!p.Sent.SequenceEqual(new[]{0,10,20}))throw new Exception("PNR-first priority");
        var baseline=new MonthPlan(x,false);
        if(baseline.Transfer!=0||baseline.NorthShort!=50||baseline.Shifts.Count!=0)throw new Exception("Baseline");
        x[10]=40;x[34]=56;p=new MonthPlan(x,true);
        if(p.Transfer!=10||p.NorthShort!=20||p.Lines[4].Gap!=0||p.Shifts.Count!=1)throw new Exception("South surplus limit");
        x[8]=100;x[9]=50;x[10]=50;p=new MonthPlan(x,true);
        if(p.Shifts.Count!=0||p.Transfer!=0)throw new Exception("Exact capacity");
        x[8]=200;x[9]=10;x[10]=20;x[33]=14;x[34]=28;p=new MonthPlan(x,true);
        if(p.Reverse!=58||p.SouthBuilt.Sum()!=42||p.Shifts.Count!=2)throw new Exception("Reverse transfer");
        x[8]=50;x[9]=45;x[10]=50;x[33]=63;x[34]=70;p=new MonthPlan(x,true);
        if(p.H1!=63||p.Ennore!=50||p.Transfer!=13||p.SouthBuilt.Sum()!=100)throw new Exception("South protection");
        x[3]=1;x[4]=1;x[11]=3;x[12]=8;x[5]=7777;
        p=new MonthPlan(x,true);
        if(p.Lines[5].demand!=2||p.Lines[6].demand!=0||p.Transfer!=13||p.Lines[5].capacity!=3)throw new Exception("Regional rounding");
        for(int n=0;n<=101;n++){
            x[0]=n;x[1]=101-n;x[2]=n*2;x[8]=n;x[9]=101-n;x[10]=n/2;
            p=new MonthPlan(x,true);
            if(p.Lines[3].demand+p.Lines[4].demand!=101+n*2||p.Transfer+p.SouthBuilt.Sum()+p.SouthSpare!=p.H1+p.Ennore||
               p.PnrBuilt.Sum()+p.Transfer+p.NorthShort!=p.North.Sum())throw new Exception("H volume conservation");
        }
    }
#endif
}
