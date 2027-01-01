using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Xml.Linq;
using System.Globalization;

public partial class Planner {
    static int MonthIndex(string text){
        var key=ImportKey(text);
        for(int m=0;m<12;m++){
            var d=new DateTime(2026,4,1).AddMonths(m);
            foreach(string pattern in new[]{"MMM","MMMM","MMMyy","MMMMyy","MMMyyyy","MMMMyyyy","yyyyMM"})
                if(key==ImportKey(d.ToString(pattern,CultureInfo.InvariantCulture)))return m;
            double date;
            if(double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out date)&&date>=d.ToOADate()&&date<d.AddMonths(1).ToOADate())return m;
        }
        return -1;
    }
    static MappedSheet[] SlideSheets(string file){
        return WithSlides(file,path=>{
            XNamespace a="http://schemas.openxmlformats.org/drawingml/2006/main";
            var sheets=new List<MappedSheet>();
            using(var stream=File.OpenRead(path))
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
                int page=0;
                foreach(string part in OrderedParts(zip,"ppt","presentation","sldId")){
                    int id=0;page++;
                    foreach(var table in XmlPart(zip,part).Descendants(a+"tbl")){
                        var sheet=new MappedSheet{Name="Slide "+page+" table "+(++id)};
                        int r=0;
                        foreach(var row in table.Elements(a+"tr")){
                            int col=0;r++;
                            foreach(var cell in row.Elements(a+"tc")){
                                string value=String.Concat(cell.Descendants(a+"t").Select(t=>t.Value)).Trim();
                                if(value!="")sheet.Cells.Add(OffsetCell("A"+r,true,col),value);
                                col++;
                            }
                        }
                        sheets.Add(sheet);
                    }
                }
            }
            if(sheets.Count==0)throw new InvalidDataException("Use editable slide tables. No table cells were found.");
            return sheets.ToArray();
        });
    }
    static string SectionName(string text){
        switch(ImportKey(text)){
            case "MACHINING":case "MACHININGDEMAND":case "MACHINE":case "MACH":return "Machining";
            case "MHCV":case "MHCVASSEMBLY":case "MHCVAUTO":case "AUTO":case "AUTOASSEMBLY":return "Auto";
            case "PSB":case "PSBENGINES":case "PSBASSEMBLY":return "PSB";
            default:return null;
        }
    }
    static int SectionField(string area,string text){
        string key=ImportKey(text).Replace("ENGINES","").Replace("ENGINE","").Replace("VALVES","V").Replace("VALVE","V");
        // 45–47 are temporary source keys for machining totals, outside the saved 45 fields.
        string[] models={"H2","H4","H62V","H64V","A4","A6","P15","ZD30"};
        int j=Array.IndexOf(models,key);
        if(j<0)return -1;
        return (area=="Machining"?new[]{5,45,46,47,3,4,16,17}:area=="Auto"?new[]{-1,0,1,2,-1,-1,-1,-1}:new[]{5,6,7,-1,-1,-1,-1,-1})[j];
    }
    static int[][] SectionDemand(MappedSheet[] sheets,int[][] current,Dictionary<string,string> trace){
        if(!sheets.Any(s=>SectionName(s.Name)=="Machining"||s.Cells.Values.Any(v=>SectionName(v)=="Machining")))return null;
        var data=CopyPlan(current,true);
        var machine=new int[12,3];
        var seen=new HashSet<string>();
        foreach(var sheet in sheets){
            string area=SectionName(sheet.Name);
            Dictionary<int,string> cols=null;
            string total=null;
            foreach(var row in sheet.Cells.GroupBy(c=>int.Parse(new string(c.Key.Where(Char.IsDigit).ToArray()))).OrderBy(g=>g.Key)){
                var cells=row.OrderBy(c=>c.Key.Length).ThenBy(c=>c.Key).ToArray();
                string title=SectionName(cells[0].Value);
                if(title!=null){area=title;cols=null;continue;}
                if(area==null)continue;
                string at=sheet.Name+"!"+cells[0].Key;
                var headers=SectionField(area,cells[0].Value)>=0?new KeyValuePair<string,string>[0]:cells.Where(c=>MonthIndex(c.Value)>=0).ToArray();
                if(headers.Length>=6){
                    if(headers.Length!=12||headers.Select(c=>MonthIndex(c.Value)).Distinct().Count()!=12)
                        throw new InvalidDataException("Duplicate or missing FY27 month near "+at);
                    cols=headers.ToDictionary(c=>MonthIndex(c.Value),c=>new string(c.Key.TakeWhile(Char.IsLetter).ToArray()));
                    var fy=cells.Where(c=>new[]{"FY27","FY2627","FY202627","TOTAL","ANNUAL","FYTOTAL"}.Contains(ImportKey(c.Value))).ToArray();
                    if(fy.Length>1)throw new InvalidDataException("Multiple annual columns near "+at);
                    total=fy.Length==0?null:new string(fy[0].Key.TakeWhile(Char.IsLetter).ToArray());
                    continue;
                }
                if(cells.Length==1&&SectionField(area,cells[0].Value)<0){
                    decimal n;
                    if(decimal.TryParse(cells[0].Value,out n))throw new InvalidDataException("Unmapped quantity at "+at);
                    continue;
                }
                int field=SectionField(area,cells[0].Value);
                if(cols==null||field<0)throw new InvalidDataException("Check "+area+" row "+at+" ("+cells[0].Value+"). Use field mapping for other layouts.");
                if(!seen.Add(area+"/"+field))throw new InvalidDataException("Duplicate model at "+at);
                int sum=0;
                for(int m=0;m<12;m++){
                    string address=cols[m]+row.Key,refName=sheet.Name+"!"+address;
                    int value=Units(sheet.Get(address),refName);
                    if(field==5&&seen.Contains("PSB/5")&&seen.Contains("Machining/5")&&data[m][5]!=value)
                        throw new InvalidDataException("H2 differs between PSB and machining at "+refName);
                    if(field>=45)machine[m,field-45]=value;else data[m][field]=value;
                    sum+=value;
                    if(trace!=null){
                        string key=field+"@"+m;
                        trace[key]=(trace.ContainsKey(key)?trace[key]+" / ":"")+area+" "+refName;
                        trace[field.ToString()]=area+" "+at;
                    }
                }
                if(total!=null&&Units(sheet.Get(total+row.Key),sheet.Name+"!"+total+row.Key)!=sum)
                    throw new InvalidDataException("Annual total mismatch at "+sheet.Name+"!"+total+row.Key+" · expected "+sum);
                foreach(var c in cells.Skip(1)){
                    string col=new string(c.Key.TakeWhile(Char.IsLetter).ToArray());
                    if(!cols.ContainsValue(col)&&col!=total)throw new InvalidDataException("Unmapped value at "+sheet.Name+"!"+c.Key);
                }
            }
        }
        if(seen.Count!=14)throw new InvalidDataException("Expected 8 machining, 3 Auto and 3 PSB rows. Found "+seen.Count+". Check sections or use field mapping.");
        // Match each H model within the same month. PSB is a separately supplied order.
        int added=0,excess=0;
        for(int m=0;m<12;m++)for(int i=0;i<3;i++){
            int original=data[m][i],psb=i==2?0:data[m][6+i],machining=machine[m,i];
            if(machining<psb)throw new InvalidDataException(months[m]+" "+fields[i]+" machining is below PSB. Check the input before allocating Auto.");
            int delta=machining-original-psb;
            data[m][i]=machining-psb;
            added+=Math.Max(0,delta);
            excess+=Math.Max(0,-delta);
            if(trace!=null){
                string key=i+"@"+m;
                trace[key]+=" ("+Num(original)+") · "+trace[(45+i)+"@"+m]+" ("+Num(machining)+")"+
                    (i==2?"":" · "+trace[(6+i)+"@"+m]+" ("+Num(psb)+")")+" · Auto change "+(delta>0?"+":"")+Num(delta);
                trace["reconcile"+key]=String.Join(",",machining,psb);
            }
        }
        if(trace!=null){
            foreach(int i in demandFields.Where(i=>!trace.ContainsKey(i.ToString())))trace[i.ToString()]="Optional split absent · zero";
            trace["section"]="14 rows verified · Auto = machining less PSB by H model. Added "+Num(added)+", removed "+Num(excess)+" · net "+Num(added-excess)+". PSB unchanged. See Source check for monthly details.";
        }
        return data;
    }
}
