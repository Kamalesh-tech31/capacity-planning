using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Data.OleDb;

public partial class Planner {
    static readonly int[] demandFields={0,1,2,3,4,5,6,7,16,17,24,25,26,27,28,44};
    static int[][] CopyPlan(int[][] original,bool clearDemand=false){
        return Enumerable.Range(0,12).Select(m=>{
            var row=original==null?Enumerable.Repeat(-1,fields.Length).ToArray():(int[])original[m].Clone();
            if(clearDemand||original==null)foreach(int i in demandFields)row[i]=0;
            return row;
        }).ToArray();
    }
    static string ImportKey(string s){return Regex.Replace((s??"").ToUpperInvariant(),@"[^A-Z0-9]","");}
    static XElement XmlPart(ZipArchive zip,string name){
        var entry=zip.GetEntry(name);
        if(entry==null)throw new InvalidDataException("Missing part "+name);
        using(var stream=entry.Open())
        using(var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8000000}))
            return XElement.Load(reader);
    }
    static string[] OrderedParts(ZipArchive zip,string folder,string name,string tag,string sheet=null){
        XNamespace rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        var links=XmlPart(zip,folder+"/_rels/"+name+".xml.rels").Elements()
            .Where(e=>(string)e.Attribute("TargetMode")!="External")
            .ToDictionary(e=>(string)e.Attribute("Id"),e=>(string)e.Attribute("Target"));
        return XmlPart(zip,folder+"/"+name+".xml").Descendants().Where(e=>e.Name.LocalName==tag&&
            (sheet==null||ImportKey((string)e.Attribute("name"))==sheet)).Select(e=>{
                string path=links[(string)e.Attribute(rel+"id")];
                return path.StartsWith("/")?path.Substring(1):folder+"/"+path;
            }).ToArray();
    }
    static int Units(string value,string at,bool capacity=false){
        decimal n;
        if(!decimal.TryParse(value,NumberStyles.Float|NumberStyles.AllowThousands,CultureInfo.InvariantCulture,out n)
            ||n<0||n>9999999)throw new InvalidDataException("Check quantity at "+at+".");
        if(Math.Abs(n-Math.Round(n))<0.000001m)n=Math.Round(n);
        if(!capacity&&n!=Math.Floor(n))throw new InvalidDataException("Whole engines required at "+at+".");
        return (int)Math.Floor(n);
    }

    // Match the supplied variant catalogue independently of row position and fill colour.
    static readonly Dictionary<string,string> variants=VariantCatalogue();
    static Dictionary<string,string> VariantCatalogue(){
        var map=new Dictionary<string,string>();
        Action<string,string> add=(family,labels)=>{
            foreach(var name in labels.Split('|'))map.Add(ImportKey(name),family);
        };
        add("H4","H4CTI3KE3-120HPIL(A)|H4CTI3KE3-120HPIL(B)|H4E3N95/5-130HP-CB18|H4E4SD95-130HP(CRS)-CB18-EGR|H4E6GT95-95HP(CNG)|H4E6GTN14-144HP(CNG)|H4E6NGT15-144HP(CNG)|H4E6T15-150HP-UPCRS(H4 2V)|H4E6T18-180HP");
        add("H62","H6E3N118E-160HP(CRS)-CB18|H6E3N135/1-180HPIL(B)|H6E4ED118-160HP(EGR)-CB18|H6E4ED132-180HP(CRS) EGR-CB18|H6E4ED135D/1-180HP(CRS) EGR-CB18|H6E4ED165-230HP(CRS) EGR-CB28|H6E4ED165E-225HP(EGR)-CB28|H6E4ED165E-230HP(EGR)-CB28|H6E5SD123-165HP(CRS)-CB28-SCR|H6E5SD165E-225HP(CRS)-CB28-SCR|H6E6GT13/5-130HP(CNG)|H6E6GT22-220HP[CNG]|H6E6NGT13/1-130HP(CNG)|H6E6T20-200HP-CB28(H6 2V)|H6ETI3KE3-160HPIL|H6ETI3UE3-180HPIL|HA57L165E3-230HP(CRS)-CB28");
        add("H64","H6E6F25-250HP-Denso(H6 4V)|H6E6F28-280HP-Denso(H6 4V)");
        add("A4","A4E6F25-250HP-Denso");
        add("A6","A6E3-360HP E3|A6E3-450HP E3|A6E4ED169-320HP(EGR)-CP4.1|A6E6F32-320HP-Denso|A6E6SF32-320HP-Denso(SCR)|A6E6SF36-360HP-Denso(SCR)");
        return map;
    }
    // Only legacy binary slides need a conversion. The existing PPTX reader stays authoritative.
    static int[][] ReadPowerPoint(string file,int[][] current){return ParsePowerPoint(file,current,null);}
    static int[][] ParsePowerPoint(string file,int[][] current,Dictionary<string,string> trace){
        return WithSlides(file,presentation=>ModelSlideTable(presentation,current,trace)??SectionDemand(SlideSheets(presentation),current,trace)??ReadSlides(presentation,current,trace));
    }
    static T WithSlides<T>(string file,Func<string,T> read){
        if(!Path.GetExtension(file).Equals(".ppt",StringComparison.OrdinalIgnoreCase))return read(file);
        string converter=new[]{"ProgramW6432","ProgramFiles","ProgramFiles(x86)"}
            .Select(key=>Path.Combine(Environment.GetEnvironmentVariable(key)??"",@"LibreOffice\program\soffice.com"))
            .FirstOrDefault(f=>Path.IsPathRooted(f)&&File.Exists(f));
        if(converter==null)throw new InvalidDataException("Legacy .ppt requires LibreOffice. Save the deck as .pptx and import it directly.");
        string folder=Path.Combine(Path.GetTempPath(),"EnginePlanner-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try{
            string profile=new Uri(Path.Combine(folder,"profile")).AbsoluteUri;
            string args="-env:UserInstallation="+profile+" --headless --norestore --convert-to pptx --outdir \""+folder+"\" \""+file+"\"";
            var info=new System.Diagnostics.ProcessStartInfo(converter,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            using(var process=System.Diagnostics.Process.Start(info)){
                process.BeginOutputReadLine();process.BeginErrorReadLine();
                if(!process.WaitForExit(90000))throw new InvalidDataException("PPT conversion timed out. Import a .pptx copy.");
                var output=Path.Combine(folder,Path.GetFileNameWithoutExtension(file)+".pptx");
                if(process.ExitCode!=0||!File.Exists(output))throw new InvalidDataException("Cannot convert this presentation. Import a .pptx copy.");
                ValidatePlanFile(output);
                return read(output);
            }
        }finally{
            try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    static int[][] ReadSlides(string file,int[][] original,Dictionary<string,string> trace){
        var output=CopyPlan(original,true);
        XNamespace a="http://schemas.openxmlformats.org/drawingml/2006/main";
        var data=new Dictionary<string,int[]>();
        var components=new Dictionary<string,List<int[]>>();
        Action<string,string,int,int,int[]> capture=(rule,label,m,actual,parts)=>{
            if(trace!=null)trace["#"+trace.Count]=new XElement("ppt",new XAttribute("rule",rule),
                new XAttribute("ref",label),new XAttribute("month",m),new XAttribute("actual",actual),String.Join(",",parts)).ToString();
        };
        var seen=new HashSet<string>();
        string area="";
        using(var stream=File.OpenRead(file))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
            int slide=0;
            foreach(string part in OrderedParts(zip,"ppt","presentation","sldId")){
                slide++;int tableIndex=0;
                foreach(var table in XmlPart(zip,part).Descendants(a+"tbl")){
                    tableIndex++;int r=0; int[] columns=null;
                    foreach(var tr in table.Elements(a+"tr")){
                        string at="slide "+slide+", table "+tableIndex+", row "+(++r);
                        var cells=tr.Elements(a+"tc").Select(c=>String.Concat(c.Descendants(a+"t").Select(t=>t.Value)).Trim()).ToArray();
                        if(cells.All(String.IsNullOrWhiteSpace))continue;
                        if(cells.Length!=14)throw new InvalidDataException("Expected an engine, 12 months and FY total at "+at);
                        string label=ImportKey(cells[0]);
                        if(columns==null){
                            if(label=="ENGINECATEGORYWISE")area="Summary";
                            else if(label!="ENGINE")throw new InvalidDataException("Unrecognized table at "+at);
                            columns=months.Select(s=>Array.FindIndex(cells,c=>ImportKey(c)==ImportKey(s.Substring(0,3)+s.Substring(6)))).ToArray();
                            if(columns.Any(i=>i<=0||i>=13)||ImportKey(cells[13])!="FY2627")throw new InvalidDataException("Check FY27 month headers at "+at);
                            continue;
                        }
                        if(label=="MHCV"||label=="LCVENGINES"||label=="PSBENGINES"){
                            if(cells.Skip(1).Any(c=>c.Length!=0)||!seen.Add(label))throw new InvalidDataException("Unexpected section at "+at);
                            area=label.Replace("ENGINES",""); continue;
                        }
                        if(area=="MHCV" && (label=="H6E6F25250HPDENSO"||label=="H6E6F28280HPDENSO"))label+="H64V";
                        string id=area+"/"+label;
                        if(!seen.Add(id))throw new InvalidDataException("Duplicate "+cells[0]+" at "+at);
                        string group;
                        bool variant=area=="MHCV"&&variants.TryGetValue(label,out group);
                        if(variant)id="Variant/"+variants[label];
                        else if(id!="PSB/ZD30"&&!knownRows.Contains(id))throw new InvalidDataException("New engine or extra row at "+at+" — "+cells[0]+". Review the source before importing.");
                        int[] values=columns.Select((c,m)=>Units(cells[c],at+" "+months[m])).ToArray();
                        if(values.Sum()!=Units(cells[13],at+" FY"))throw new InvalidDataException("Annual total mismatch at "+at+" ("+cells[0]+").");
                        capture("IMP05",at+" · "+cells[0],-1,Units(cells[13],at),values);
                        if(!components.ContainsKey(id))components[id]=new List<int[]>();
                        components[id].Add(values);
                        if(trace!=null)for(int m=0;m<12;m++){
                            string key=id+"@"+m;
                            trace[key]=(trace.ContainsKey(key)?trace[key]+" + ":"")+cells[0]+" ("+at+") "+Num(values[m]);
                        }
                        if(trace!=null)trace[id]=trace.ContainsKey(id)?trace[id]+" · "+at:at;
                        if(!data.ContainsKey(id))data[id]=new int[12];
                        for(int m=0;m<12;m++)data[id][m]+=values[m];
                    }
                }
            }
        }
        foreach(string id in knownRows)if(!data.ContainsKey(id))throw new InvalidDataException("Missing "+id);
        foreach(string label in variants.Keys)if(!seen.Contains("MHCV/"+label))throw new InvalidDataException("Missing variant "+label);
        for(int m=0;m<12;m++){
            int[] x=output[m];
            Func<string,int> v=k=>data[k][m];
            Action<string,int> check=(k,n)=>{if(v(k)!=n)throw new InvalidDataException(months[m]+" mismatch for "+k+" — expected "+v(k)+", calculated "+n+".");};
            x[0]=v("MHCV/H4TOTAL"); x[2]=v("Variant/H64");x[1]=v("MHCV/H6TOTAL")-x[2];
            x[3]=v("Variant/A4");x[4]=v("MHCV/A6TOTAL");x[26]=v("MHCV/ZD30ENGINE");
            check("Variant/H4",x[0]);check("Variant/H62",x[1]);check("Variant/A6",x[4]);
            x[16]=v("LCV/P15");x[17]=v("LCV/ZD30");
            x[5]=v("PSB/H2");x[6]=v("PSB/H4");x[7]=v("PSB/H6");x[24]=v("PSB/A6");x[25]=v("PSB/P15");x[44]=data.ContainsKey("PSB/ZD30")?v("PSB/ZD30"):0;
            x[27]=v("Summary/SPDENG");x[28]=v("Summary/CYLBLOCKFORSPD");
            check("MHCV/MHCVENGTOTALWOEV",x.Take(5).Sum()+x[26]);
            check("LCV/LCVTOTALWOELCV",x[16]+x[17]);
            check("PSB/TOTALPSBENGINE",Psb(x)+x[24]+x[25]+x[44]);
            check("Summary/P15",x[16]+x[25]);check("Summary/ZD30",Zd(x));
            check("Summary/H2",x[5]);check("Summary/H4",x[0]+x[6]);check("Summary/H6",x[1]+x[2]+x[7]);
            check("Summary/A4",x[3]);check("Summary/A6",x[4]+x[24]);
            check("Summary/GRANDTOTAL",Lcv(x)+AutoTotal(x)+Psb(x)+x[27]);
            foreach(var pair in components.Where(part=>part.Key.StartsWith("Variant/")))
                capture("IMP03",pair.Key,m,v(pair.Key),pair.Value.Select(part=>part[m]).ToArray());
            capture("IMP04","H6 2V",m,x[1],new[]{v("MHCV/H6TOTAL"),x[2]});
            Action<string,int[]> verify=(key,parts)=>capture("VAL07",key,m,v(key),parts);
            verify("MHCV/MHCVENGTOTALWOEV",x.Take(5).Concat(new[]{x[26]}).ToArray());
            verify("LCV/LCVTOTALWOELCV",new[]{x[16],x[17]});
            verify("PSB/TOTALPSBENGINE",new[]{x[5],x[6],x[7],x[24],x[25],x[44]});
            verify("Summary/P15",new[]{x[16],x[25]});verify("Summary/ZD30",new[]{x[17],x[26],x[44]});
            verify("Summary/H2",new[]{x[5]});verify("Summary/H4",new[]{x[0],x[6]});
            verify("Summary/H6",new[]{x[1],x[2],x[7]});verify("Summary/A4",new[]{x[3]});verify("Summary/A6",new[]{x[4],x[24]});
            verify("Summary/GRANDTOTAL",demandFields.Where(i=>i!=28).Select(i=>x[i]).ToArray());
        }
        return output;
    }
    static readonly string[] knownRows={
        "MHCV/H4TOTAL","MHCV/H6TOTAL","MHCV/A6TOTAL","MHCV/ZD30ENGINE","MHCV/MHCVENGTOTALWOEV",
        "LCV/P15","LCV/ZD30","LCV/LCVTOTALWOELCV","PSB/P15","PSB/H2","PSB/H4","PSB/H6","PSB/A6","PSB/TOTALPSBENGINE",
        "Summary/P15","Summary/ZD30","Summary/H2","Summary/H4","Summary/H6","Summary/A4","Summary/A6",
        "Summary/SPDENG","Summary/GRANDTOTAL","Summary/CYLBLOCKFORSPD"};

    // A blank capacity means unavailable, never zero. Only supplier H2 may be wholly unspecified.
    sealed class Limit {
        public string Name; public int Two,Three;
        public Limit(string name,int two,int three){Name=name;Two=two;Three=three;}
    }
    static readonly Limit[] limits={
        new Limit("H6 2V machining All units",40,14),new Limit("H6 4V machining All units",41,15),
        new Limit("H4 machining BOF",-1,22),new Limit("H assembly+test PNR",8,32),
        new Limit("H assembly+test H1",9,33),new Limit("H assembly+test Ennore",10,34),
        new Limit("H assembly PSB H1",30,31),new Limit("A assembly+test PNR",11,35),
        new Limit("A assembly+test Ennore",12,36),new Limit("A6 machining SPU",39,13),
        new Limit("A4 machining BOF",-1,23),new Limit("P15 machining L1+L2 H1",42,18),
        new Limit("P15 assembly L1+L2 H1",19,37),new Limit("ZD30 machining H1",43,20),
        new Limit("ZD30 assembly H1",21,38),new Limit("H2 machining BOF",-1,29)};
    static string DemandHeader(string text){
        string key=ImportKey(text).Replace("VALVES","V").Replace("VALVE","V");
        switch(key){
            case "MONTH":case "FISCALMONTH":case "DATE":return "PERIOD";
            case "H4":case "MHCVH4":return "AUTOH4";
            case "H62V":case "MHCVH62V":return "AUTOH62V";
            case "H64V":case "MHCVH64V":return "AUTOH64V";
            case "AUTOA4":return "A4";
            case "AUTOA6":return "A6";
            case "PSBH62V":return "PSBH6";
            case "LCVP15":return "P15";
            case "LCVZD30":return "ZD30";
            default:return key;
        }
    }
    static bool InputHeader(IEnumerable<string> cells,string kind){
        var keys=cells.Select(c=>kind=="DEMAND"?DemandHeader(c):ImportKey(c)).ToArray();
        return kind=="CAPACITY"?keys.Contains("ENGINEAGGREGATE")&&keys.Contains("PLANT"):
            keys.Contains("PERIOD")&&keys.Contains("AUTOH4");
    }
    // Prefer the named tab, then accept a unique matching table on a renamed tab.
    static string InputSheet(ZipArchive zip,string kind,string[] strings){
        var named=OrderedParts(zip,"xl","workbook","sheet",kind);
        if(named.Length==1)return named[0];
        var matches=new List<string>();
        foreach(string part in OrderedParts(zip,"xl","workbook","sheet")){
            var rows=XmlPart(zip,part).Descendants(sheetNs+"row").Take(50);
            if(rows.Any(r=>InputHeader(r.Elements(sheetNs+"c").Select(c=>GetCell(c,strings)),kind)))matches.Add(part);
        }
        if(matches.Count>1)throw new InvalidDataException("Multiple tables match. Name the intended worksheet "+kind+".");
        if(matches.Count==0&&kind=="CAPACITY")throw new InvalidDataException("No capacity table found. Check Engine aggregate and Plant headers.");
        return matches.FirstOrDefault();
    }
    static string SheetName(ZipArchive zip,string part){
        int i=Array.IndexOf(OrderedParts(zip,"xl","workbook","sheet"),part);
        return i<0?part:(string)Part(zip,"workbook").Descendants(sheetNs+"sheet").ElementAt(i).Attribute("name");
    }
    static IEnumerable<string[]> LegacyRows(string file,string kind,Dictionary<string[],string> locations=null){
        using(var db=Connect(false,file,false)){
            var schema=db.GetOleDbSchemaTable(OleDbSchemaGuid.Tables,null);
            var names=schema.Rows.Cast<System.Data.DataRow>().Select(r=>r["TABLE_NAME"].ToString().Trim('\''))
                .Where(n=>n.EndsWith("$")&&!n.Contains("]")&&!n.Contains("[")).ToArray();
            var named=names.Where(n=>ImportKey(n)==kind).ToArray();
            if(named.Length==1)names=named;
            List<string[]> match=null;
            foreach(string name in names){
                using(var cmd=db.CreateCommand()){
                    cmd.CommandText="SELECT * FROM ["+name+"]";
                    using(var reader=cmd.ExecuteReader()){
                        var records=new List<string[]>();
                        while(reader.Read()){
                            var cells=Enumerable.Range(0,reader.FieldCount).Select(i=>Convert.ToString(reader[i],CultureInfo.InvariantCulture).Trim()).ToArray();
                            if(records.Count==0&&!InputHeader(cells,kind))continue;
                            if(cells.All(String.IsNullOrEmpty))continue;
                            if(records.Count>200)throw new InvalidDataException("More than 200 input rows.");
                            if(locations!=null)locations[cells]=name.TrimEnd('$')+" · record "+(records.Count+1);
                            records.Add(cells);
                        }
                        if(records.Count==0)continue;
                        if(match!=null)throw new InvalidDataException("Multiple tables match. Name the intended worksheet "+kind+".");
                        match=records;
                    }
                }
            }
            if(match==null)throw new InvalidDataException("No matching "+kind+" table found. Check worksheet headers.");
            return match;
        }
    }
    static IEnumerable<string[]> WorkbookRows(string file,string kind="CAPACITY",Dictionary<string[],string> locations=null){
        if(Path.GetExtension(file).Equals(".xls",StringComparison.OrdinalIgnoreCase)){
            foreach(var cells in LegacyRows(file,kind,locations))yield return cells;
            yield break;
        }
        using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var strings=zip.GetEntry("xl/sharedStrings.xml")==null?new string[0]:Part(zip,"sharedStrings").Elements(ns+"si").Select(x=>x.Value).ToArray();
            string part=InputSheet(zip,kind,strings);
            if(part==null)yield break;
            string worksheet=SheetName(zip,part);
            foreach(var row in XmlPart(zip,part).Descendants(ns+"row")){
                var cells=new string[256];
                foreach(var c in row.Elements(ns+"c")){
                    string address=(string)c.Attribute("r"),type=(string)c.Attribute("t"),v=(string)c.Element(ns+"v");
                    int col=0;
                    foreach(char ch in address.TakeWhile(Char.IsLetter))col=col*26+ch-'A'+1;
                    if(col<1||col>cells.Length)continue;
                    if(type=="s")v=strings[int.Parse(v)];
                    if(type=="inlineStr")v=c.Value;
                    if(v==null&&c.Element(ns+"f")!=null)v="Uncached formula";
                    cells[col-1]=v;
                }
                if(locations!=null)locations[cells]=worksheet+" row "+(string)row.Attribute("r");
                yield return cells;
            }
        }
    }
    static void ReadCapacity(string file,int[][] rows,Dictionary<string,string> trace=null){
        int name=-1,plant=-1,two=-1,three=-1;
        var found=new HashSet<Limit>();
        var locations=new Dictionary<string[],string>();
        foreach(var cells in WorkbookRows(file,"CAPACITY",locations)){
            if(name<0){
                name=Array.FindIndex(cells,c=>ImportKey(c)=="ENGINEAGGREGATE");
                if(name<0)continue;
                plant=Array.FindIndex(cells,c=>ImportKey(c)=="PLANT");
                two=Array.FindIndex(cells,c=>ImportKey(c).Replace("CAPCITY","CAPACITY")=="CAPACITYMONTH2S");
                three=Array.FindIndex(cells,c=>ImportKey(c).Replace("CAPCITY","CAPACITY")=="CAPACITYMONTH3S");
                if(plant<0||two<0||three<0)throw new InvalidDataException("Check Plant and monthly 2S / 3S headers.");
                continue;
            }
            string label=(cells[name]+" "+cells[plant]).Trim();
            if(label==""&&String.IsNullOrWhiteSpace(cells[two])&&String.IsNullOrWhiteSpace(cells[three]))continue;
            var line=limits.SingleOrDefault(l=>ImportKey(l.Name)==ImportKey(label));
            if(line==null||!found.Add(line))throw new InvalidDataException("New or duplicate capacity row — "+label);
            int a=String.IsNullOrWhiteSpace(cells[two])?-1:Units(cells[two],label+" 2S",true);
            int b=String.IsNullOrWhiteSpace(cells[three])?-1:Units(cells[three],label+" 3S",true);
            if(line.Two<0&&a>=0&&b>=0&&a!=b)throw new InvalidDataException("Supply one BOF reference for "+label);
            if(trace!=null){
                string at=(locations.ContainsKey(cells)?locations[cells]:label)+" · column ";
                if(line.Two>=0)trace[line.Two.ToString()]=at+(two+1)+" · "+cells[two];
                trace[line.Three.ToString()]=at+(line.Two<0&&b<0?two+1:three+1)+" · "+(line.Two<0&&b<0?cells[two]:cells[three]);
            }
            foreach(var x in rows){
                if(line.Two>=0)x[line.Two]=a;
                x[line.Three]=line.Two<0?Math.Max(a,b):b;
            }
        }
        foreach(var l in limits)if(!found.Contains(l)&&l.Three!=29)throw new InvalidDataException("Missing Capacity row — "+l.Name);
        foreach(var x in rows)ValidateLimits(x);
    }
    static void ValidateLimits(int[] x){
        foreach(var l in limits){
            int a=l.Two<0?-1:x[l.Two],b=x[l.Three];
            if(a<0&&b<0&&l.Three!=29)throw new InvalidDataException("Missing limit for "+l.Name);
            if(b>=0&&a>b)throw new InvalidDataException("3S must cover at least 2S for "+l.Name);
        }
    }
}
