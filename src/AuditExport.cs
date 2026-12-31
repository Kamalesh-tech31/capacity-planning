using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using System.Globalization;
using System.Threading.Tasks;

public partial class Planner {
    async void ChooseExport(bool pdf){
        if(audit==null||busy)return;
        var dialog=new Microsoft.Win32.SaveFileDialog{Filter=pdf?"PDF document|*.pdf":"Excel workbook|*.xlsx",
            FileName="Planner audit "+audit.When.ToString("yyyyMMdd-HHmmss"),AddExtension=true,OverwritePrompt=true};
        if(dialog.ShowDialog(this)!=true)return;
        string path=dialog.FileName;
        if(!String.Equals(Path.GetExtension(path),pdf?".pdf":".xlsx",StringComparison.OrdinalIgnoreCase)||new Uri(path).IsUnc){
            Notice("Choose a local file with the selected report extension.");return;
        }
        if(ActiveEvidence.Elements("input").Any(e=>String.Equals((string)e.Attribute("file"),Path.GetFileName(path),StringComparison.OrdinalIgnoreCase))){
            Notice("Choose a report name different from an input workbook.");return;
        }
        try{
            busy=true;root.IsEnabled=false;Notice("Preparing audit report…");
            var report=AuditSheets();
            await Task.Run(()=>WriteReport(report,path,pdf));
            Notice("Saved "+Path.GetFileName(path));
        }catch(Exception ex){Notice("Could not save report. "+ex.Message);}
        finally{busy=false;root.IsEnabled=true;}
    }
    sealed class Sheet {
        public string Title;
        public List<string[]> Data=new List<string[]>();
        public Sheet(string title,params string[] header){Title=title;Add(header);}
        public void Add(params string[] row){Data.Add(row);}
    }
    static string Raw(decimal? v){return v.HasValue?Exact(v.Value):"";}
    Sheet[] AuditSheets(){
        var summary=new Sheet("Summary","Verification scope","Recorded value");
        summary.Add("Engine Planner","FY 2026–27   /   Rule set "+RuleVersion+"   /   Build "+typeof(Planner).Assembly.GetName().Version);
        summary.Add("Checked locally",audit.When.ToString("yyyy-MM-dd HH:mm:ss zzz"));
        summary.Add("Plan",(dirty?"Temporary scenario":trialTitle)+"   /   "+ScenarioTitle);
        summary.Add("Demand",Path.GetFileName(scenarioDemand??demandName));
        summary.Add("Capacity",Path.GetFileName(scenarioCapacity??book)+(Practice?"   /   FICTIONAL PRACTICE LIMITS":""));
        summary.Add("Stored rule version",loadedVersion??"Unavailable. Recalculated under current rules.");
        summary.Add("Scope",formulas.Length+" registered definitions, 12 months, 14 scheduled lines and H2 supplier checks");
        foreach(string s in new[]{"Failed","Unverifiable","Not applicable","Passed"})
            summary.Add(s,audit.Rows.Count(c=>c.Status==s).ToString());
        summary.Add("Interpretation","Checks compare formula results with the captured plan. Passing arithmetic does not approve business assumptions.");
        summary.Add("Evidence","Source checks use retained import evidence. References may be incomplete. No original files are attached.");
        summary.Add("Units","Engines unless stated. A assembly loads use A6 slots. Percentages use percentage points. Fiscal periods start at April = 1.");
        summary.Add("Scope notes","Unknown H2 limits are excluded from known shortfalls. Group totals cover all plants. Empty values are unavailable.");
        var register=new Sheet("Formula register","ID","Calculation","Formula","Excel template","C# method","C# expression","Input formulas","Status","Explanation");
        var usage=new Sheet("Formula usage","ID","Calculation","Screen","Component","Relationship");
        foreach(var f in formulas){
            register.Add(f.Id,f.Name,f.Display,"="+f.Expression,f.Method,f.Code,String.Join(", ",f.Parents),GroupStatus(audit.Rows.Where(c=>c.Rule==f)),f.Explanation);
            foreach(string key in f.Uses){
                var pair=locations[key].Split('/');
                usage.Add(f.Id,f.Name,pair[0].Trim(),pair[1].Trim(),key=="trace"?"Intermediate":key=="revisions"?"Saved scope":"Calculation or input");
            }
        }
        var sources=new Sheet("Source inputs","Period","Input","File","Reference","Parsed","Accepted","Current","Adjusted","Origin");
        for(int m=0;m<12;m++){
            var x=ParseRow(edits[m]);var y=Adjusted(x,m);
            var evidence=ActiveEvidence.Elements("input").Where(e=>(int)e.Attribute("month")==m).ToDictionary(e=>(int)e.Attribute("field"));
            for(int i=0;i<x.Length;i++){
                XElement item;
                evidence.TryGetValue(i,out item);
                sources.Add(months[m],FieldTitle(i),item==null?"":(string)item.Attribute("file"),item==null?NoReference:item.Value,
                    item==null?"":(string)item.Attribute("parsed"),item==null?"":Quantity((int)item.Attribute("accepted")),Quantity(x[i]),Quantity(y[i]),
                    item==null?"Unavailable":item.Attribute("retained")==null?"Imported":"Retained");
            }
        }
        var monthly=new Sheet("Monthly calculations","Period","ID","Calculation","Resource or input","Substituted equation","Parameter values","App");
        var checks=new Sheet("Independent checks","Period","ID","Scope","Expected","Application","Difference","Status","Note");
        var exceptions=new Sheet("Exceptions","Period","ID","Scope","Expected","Application","Difference","Status","Reason");
        foreach(var row in audit.Rows){
            monthly.Add(row.Period,row.Rule.Id,row.Rule.Name,row.Scope,row.Excel,row.Inputs,Raw(row.Actual));
            string[] record={row.Period,row.Rule.Id,row.Scope,Raw(row.Expected),Raw(row.Actual),Raw(row.Delta),row.Status,row.Note};
            checks.Add(record);
            if(row.Status=="Failed"||row.Status=="Unverifiable")exceptions.Add(record);
        }
        if(exceptions.Data.Count==1)exceptions.Add("No exceptions","","","","","","","");
        var rules=new Sheet("Business rules","Formula ID","Business assumption to review","Approval","Reviewer","Remarks");
        foreach(var f in formulas)rules.Add(f.Id,f.Name+"   /   "+f.Display,"Pending","","");
        var sign=new Sheet("Sign-off","Master review","Complete after reviewing evidence and exceptions");
        foreach(string label in new[]{"Reviewer and role","Decision (approve / reject / return)","Unresolved exceptions","Remarks","Date","Signature"})sign.Add(label,"");
        return new[]{summary,register,usage,sources,monthly,checks,exceptions,rules,sign};
    }
    static void WriteReport(Sheet[] sheets,string file,bool pdf){
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                if(pdf)WriteAuditPdf(stream,sheets);else WriteAuditBook(stream,sheets);
            }
            if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static void PartText(ZipArchive zip,string name,string xml){
        using(var w=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false)))w.Write(xml);
    }
    const string spreadsheet="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    static void WriteAuditBook(Stream output,Sheet[] sheets){
        const string rel="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string links="<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">";
        const string mime="application/vnd.openxmlformats-officedocument.spreadsheetml.";
        using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true)){
            PartText(zip,"_rels/.rels",links+"<Relationship Id=\"rId1\" Type=\""+rel+"/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            string types="<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\""+mime+"sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\""+mime+"styles+xml\"/>";
            string book="<workbook xmlns=\""+spreadsheet+"\" xmlns:r=\""+rel+"\"><sheets>";
            string relationships=links+"<Relationship Id=\"style\" Type=\""+rel+"/styles\" Target=\"styles.xml\"/>";
            for(int i=0;i<sheets.Length;i++){
                string id=(i+1).ToString(),part="worksheets/sheet"+id+".xml";
                types+="<Override PartName=\"/xl/"+part+"\" ContentType=\""+mime+"worksheet+xml\"/>";
                relationships+="<Relationship Id=\"rId"+id+"\" Type=\""+rel+"/worksheet\" Target=\""+part+"\"/>";
                book+="<sheet name=\""+sheets[i].Title+"\" sheetId=\""+id+"\" r:id=\"rId"+id+"\"/>";
                using(var stream=zip.CreateEntry("xl/"+part).Open())WriteAuditSheet(stream,sheets,i);
            }
            PartText(zip,"xl/workbook.xml",book+"</sheets><calcPr calcId=\"0\" fullCalcOnLoad=\"1\"/></workbook>");
            PartText(zip,"[Content_Types].xml",types+"</Types>");
            PartText(zip,"xl/_rels/workbook.xml.rels",relationships+"</Relationships>");
            PartText(zip,"xl/styles.xml",@"<styleSheet xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"">
<fonts count=""3""><font><sz val=""11""/><name val=""Calibri""/></font><font><b/><color rgb=""FFFFFFFF""/></font><font><b/><color rgb=""FF054D95""/></font></fonts>
<fills count=""3""><fill><patternFill patternType=""none""/></fill><fill><patternFill patternType=""gray125""/></fill><fill><patternFill patternType=""solid""><fgColor rgb=""FF092848""/></patternFill></fill></fills>
<borders count=""1""><border/></borders><cellStyleXfs count=""1""><xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0""/></cellStyleXfs>
<cellXfs count=""3""><xf xfId=""0"" applyAlignment=""1""><alignment vertical=""center"" wrapText=""1""/></xf><xf xfId=""0"" fontId=""1"" fillId=""2"" applyFont=""1"" applyFill=""1""/><xf xfId=""0"" fontId=""2"" applyFont=""1"" applyAlignment=""1""><alignment vertical=""center"" wrapText=""1""/></xf></cellXfs>
<cellStyles count=""1""><cellStyle name=""Normal"" xfId=""0"" builtinId=""0""/></cellStyles></styleSheet>");
        }
    }
    static void WriteAuditSheet(Stream stream,Sheet[] sheets,int index){
        int[][] widths={new[]{34,105},new[]{14,37,58,58,38,80,44,20,85},new[]{14,40,25,42,28},new[]{17,32,38,90,17,17,17,17,20},
            new[]{18,14,40,40,60,85,17},new[]{18,14,44,18,18,18,22,52},new[]{18,14,44,18,18,18,22,52},new[]{17,90,18,25,44},new[]{40,96}};
        var data=sheets[index].Data;var sizes=widths[index];
        using(var w=XmlWriter.Create(stream,new XmlWriterSettings{Encoding=new UTF8Encoding(false)})){
            w.WriteStartElement("worksheet",spreadsheet);
            w.WriteRaw("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><cols>");
            for(int c=0;c<sizes.Length;c++)w.WriteRaw("<col min=\""+(c+1)+"\" max=\""+(c+1)+"\" width=\""+sizes[c]+"\" customWidth=\"1\"/>");
            w.WriteRaw("</cols>");w.WriteStartElement("sheetData",spreadsheet);
            for(int i=0;i<data.Count;i++){
                int n=i+1;var fields=data[i];
                int height=i==0?26:Math.Min(400,Math.Max(index==8?50:24,fields.Select((s,j)=>18*(1+(s??"").Length/(sizes[j]-4))).Max()));
                w.WriteStartElement("row",spreadsheet);w.WriteAttributeString("r",n.ToString());w.WriteAttributeString("ht",height.ToString());w.WriteAttributeString("customHeight","1");
                for(int j=0;j<fields.Length;j++){
                    var value=fields[j]??"";
                    w.WriteStartElement("c",spreadsheet);w.WriteAttributeString("r",((char)('A'+j)).ToString()+n);
                    w.WriteAttributeString("s",i==0?"1":index==1&&j==2||index==4&&j==4||index==5&&j==3?"2":"0");
                    if(i>0&&index==5&&fields[3]!=""&&j>=3&&j<=6){
                        if(j==6)w.WriteAttributeString("t","str");
                        if(j!=4)w.WriteElementString("f",spreadsheet,j==3?sheets[4].Data[i][4]:j==5?"E"+n+"-D"+n:"IF(ABS(F"+n+")<0.0000001,\"Passed\",\"Failed\")");
                        w.WriteElementString("v",spreadsheet,value);
                    }else{
                        w.WriteAttributeString("t","inlineStr");w.WriteStartElement("is",spreadsheet);
                        w.WriteElementString("t",spreadsheet,value);w.WriteEndElement();
                    }
                    w.WriteEndElement();
                }
                w.WriteEndElement();
            }
            w.WriteEndElement();
            if(index>0&&index<8)w.WriteRaw("<autoFilter ref=\"A1:"+((char)('A'+sizes.Length-1))+data.Count+"\"/>");
            w.WriteEndElement();
        }
    }
    // A text-only PDF keeps the audit printable offline without Office or a printer.
    sealed class AuditPdf {
        readonly Stream output;
        readonly Encoding enc=Encoding.GetEncoding(1252);
        readonly List<long> offsets=new List<long>{0};
        readonly List<string> pages=new List<string>();
        readonly StringBuilder content=new StringBuilder();
        string section;
        int y;
        public AuditPdf(Stream output){
            this.output=output;
            Put("%PDF-1.4\n");
            Obj("<< /Type /Catalog /Pages 2 0 R >>");
            offsets.Add(0);
            foreach(string face in new[]{"Helvetica","Helvetica-Bold","Courier"})
                Obj("<< /Type /Font /Subtype /Type1 /Encoding /WinAnsiEncoding /BaseFont /"+face+" >>");
        }
        void Put(string text){var bytes=enc.GetBytes(text);output.Write(bytes,0,bytes.Length);}
        void Obj(string body){
            int id=offsets.Count;offsets.Add(output.Position);
            Put(id+" 0 obj\n"+body+"\nendobj\n");
        }
        void Text(string text,int x,int top,int font,int size,string color){
            string safe=text.Replace("–","-").Replace("—","-").Replace("→","->").Replace("−","-").Replace("≥",">=").Replace("≤","<=").Replace("Δ","Delta")
                .Replace("\\","\\\\").Replace("(","\\(").Replace(")","\\)").Replace("\r"," ").Replace("\n"," ");
            content.AppendFormat(CultureInfo.InvariantCulture,"BT {0} rg /F{1} {2} Tf {3} {4} Td ({5}) Tj ET\n",color,font,size,x,top,safe);
        }
        void EndPage(){
            if(content.Length==0)return;
            Text("Engine Planner   /   "+RuleVersion+"      •      Offline audit    /    Check unresolved evidence before approval",35,24,1,9,".27 .36 .47");
            Text((pages.Count+1).ToString(),535,24,2,9,".1 .2 .3");
            int id=offsets.Count;
            pages.Add(id+" 0 R");
            Obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R /F2 4 0 R /F3 5 0 R >> >> /Contents "+(id+1)+" 0 R >>");
            string data=content.ToString();
            Obj("<< /Length "+enc.GetByteCount(data)+" >>\nstream\n"+data+"endstream");
            content.Clear();
        }
        public void Page(string title){
            EndPage();section=title;
            content.Append("0.035 0.157 0.282 rg 0 776 595 66 re f\n");
            Text("ENGINE PLANNER     /     FORMULA AUDIT                                      FY 2026–27",35,820,2,9,".7 .85 1");
            Text(title,35,792,2,17,"1 1 1");y=751;
        }
        public void Space(int height){if(y-height<40)Page(section);}
        public void Line(string text,int style=0){
            if(String.IsNullOrWhiteSpace(text))return;
            int length=style==0?104:style==1?72:84;
            while(text.Length>0){
                Space(13);
                int end=Math.Min(length,text.Length);
                if(end<text.Length&&text.LastIndexOf(' ',end)>length/2)end=text.LastIndexOf(' ',end);
                Text(text.Substring(0,end),35,y,style==0?3:2,style==0?8:style==1?11:10,
                    style==0?".10 .18 .26":style==1?".01 .30 .58":".05 .15 .25");
                text=text.Substring(end).TrimStart();y-=style==0?11:15;
            }
        }
        public void Gap(int height=6){y-=height;}
        public void Finish(){
            EndPage();offsets[2]=output.Position;
            Put("2 0 obj\n<< /Type /Pages /Count "+pages.Count+" /Kids ["+String.Join(" ",pages)+"] >>\nendobj\n");
            long start=output.Position;
            Put("xref\n0 "+offsets.Count+"\n0000000000 65535 f \n");
            foreach(long offset in offsets.Skip(1))Put(offset.ToString("0000000000",CultureInfo.InvariantCulture)+" 00000 n \n");
            Put("trailer\n<< /Size "+offsets.Count+" /Root 1 0 R >>\nstartxref\n"+start+"\n%%EOF\n");
        }
    }
    static void WriteAuditPdf(Stream stream,Sheet[] sheets){
        var doc=new AuditPdf(stream);
        doc.Page("01    Verification summary");
        foreach(var row in sheets[0].Data.Skip(1)){doc.Line(row[0],1);doc.Line(row[1]);doc.Gap(8);}
        doc.Page("02    Exceptions and missing evidence");
        foreach(var row in sheets[6].Data.Skip(1)){
            doc.Space(36);doc.Line(String.Join("   ",row.Take(3))+"   /   "+row[6],2);
            doc.Line(row[7]??"Expected "+row[3]+"    Application "+row[4]+"    Difference "+row[5]);doc.Gap();
        }
        doc.Page("03    Planning master sign-off");
        doc.Line("Review the formula register, calculations and exceptions before signing.",1);
        doc.Line("Approval applies only to the plan and version shown on page 1.");doc.Gap(28);
        foreach(var row in sheets[8].Data.Skip(1)){doc.Line(row[0],1);doc.Gap(47);doc.Line(new string('_',100));doc.Gap(20);}
        doc.Page("04    Formula register and locations");
        foreach(var row in sheets[1].Data.Skip(1)){
            doc.Space(130);doc.Line(row[0]+"    "+row[1]+"    /    "+row[7],1);doc.Line(row[2],2);doc.Line(row[8]);
            doc.Line("Excel    "+row[3]);doc.Line("C#       "+row[4]+"    "+row[5]);
            doc.Line("Used in  "+Usage(byId[row[0]]));if(row[6]!="")doc.Line("Inputs   "+row[6]);doc.Gap(12);
        }
        doc.Page("05    Input evidence");
        foreach(var row in sheets[3].Data.Skip(1)){
            doc.Space(65);doc.Line(row[0]+"   "+row[1]+"   /   "+row[8],1);
            doc.Line(row[2]+"    "+row[3]);doc.Line("Parsed "+row[4]+"    Accepted "+row[5]+"    Current "+row[6]+"    Adjusted "+row[7]);doc.Gap();
        }
        doc.Page("06    Calculations    /    Expected, app and difference");
        for(int i=1;i<sheets[5].Data.Count;i++){
            var a=sheets[5].Data[i];var b=sheets[4].Data[i];
            doc.Space(40);doc.Line(a[0]+"    "+a[1]+"    "+a[2]+"    /    "+a[6],2);
            doc.Line(b[4]==null?a[7]:"="+b[4]+"    Expected "+a[3]+"    App "+a[4]+"    Difference "+a[5]);doc.Gap(3);
        }
        doc.Finish();
    }
}
