using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;

public partial class Planner {
    const string GenericPlan="Demand";
    static readonly string[] planTypes={GenericPlan,"3+9","6+6","9+3","Rolling","MPB","Corporate"};
    string activeKind=GenericPlan,workingKind=GenericPlan;
    static int ActualMonths(string kind){
        switch(kind){
            case "3+9":return 3;
            case "6+6":return 6;
            case "9+3":return 9;
            default:return 0;
        }
    }
    static string SavedKind(XElement entry){
        string kind=(string)entry.Attribute("plan")??GenericPlan;
        if(!planTypes.Contains(kind))throw new InvalidDataException("Unknown plan type in revision history.");
        return kind;
    }
    static string PeriodRule(string kind){
        int n=ActualMonths(kind);
        return n==0?"12 projection months":
            "Apr–"+months[n-1].Substring(0,3)+" actual   /   "+months[n].Substring(0,3)+"–Mar projection";
    }
    bool IsActual(int m){return m>=0&&m<ActualMonths(activeKind);}
    static string SuggestedKind(string file){
        string candidate=Regex.Replace(Path.GetFileNameWithoutExtension(file),@"(?<=\d)plus(?=\d)","+",RegexOptions.IgnoreCase);
        var matches=planTypes.Skip(1).Where(k=>Regex.IsMatch(candidate,
            @"(?<![a-z0-9])"+Regex.Escape(k).Replace(@"\+",@"\s*\+\s*")+@"(?![a-z0-9])",RegexOptions.IgnoreCase)).ToArray();
        return matches.Length==1?matches[0]:GenericPlan;
    }

    sealed class PlanImport {
        public string Kind=GenericPlan;
        public string Rule {get{return PeriodRule(Kind);}}
    }
    // The menu offers one current revision per category. History retains the rest.
    XElement[] PlanCategories(){
        return HistoryRows().Where(x=>(string)x.Attribute("kind")=="Demand import"&&
            x.Attribute("plan")!=null&&planTypes.Contains((string)x.Attribute("plan"))&&
            !String.IsNullOrWhiteSpace((string)x.Attribute("demand")))
            .GroupBy(SavedKind).Select(g=>g.First()).OrderBy(x=>Array.IndexOf(planTypes,SavedKind(x))).ToArray();
    }
    // Old Phase 1 imports had no plan metadata. Keep the old XML intact and
    // store a typed revision only after the planner confirms the month split.
    void SelectSavedPlan(XElement entry){
        if(entry.Attribute("plan")!=null){OpenSavedDemand(entry);return;}
        try{
            var body=new StackPanel();
            string file=(string)entry.Attribute("demand");
            body.Children.Add(Label(file,16,Navy,true));
            body.Children.Add(Label("This earlier import has no plan type. Choose its original split once. The archived file stays unchanged.",14,Muted));
            var kind=Choice(body,"Saved demand",240,planTypes,Array.IndexOf(planTypes,SuggestedKind(file)));
            var hint=Label(PeriodRule((string)kind.SelectedItem),14,Ocean,true);body.Children.Add(hint);
            kind.SelectionChanged+=delegate{hint.Text=PeriodRule((string)kind.SelectedItem);};
            if(!Dialog("Identify saved plan",body,"Use as baseline",460))return;
            string selected=(string)kind.SelectedItem;
            var copy=new XElement(entry);
            copy.SetAttributeValue("plan",selected);
            copy.SetAttributeValue("classifiedFrom",(string)entry.Attribute("id"));
            copy.SetAttributeValue("classifiedAt",DateTime.UtcNow.ToString("o"));
            copy.SetAttributeValue("id",NewRevisionId());
            string path=Path.Combine(ArchiveFolder,(string)copy.Attribute("id")+".xml");
            copy.Save(path+".tmp");File.Move(path+".tmp",path);
            OpenSavedDemand(copy);
        }catch(Exception ex){Notice("Cannot identify saved plan. "+ex.Message);}
    }
    PlanImport SelectPlanType(string path){
        var body=new StackPanel();
        var kind=Choice(body,"Plan category",250,planTypes,Array.IndexOf(planTypes,SuggestedKind(path)));
        var rule=Label(PeriodRule((string)kind.SelectedItem),14,Ocean,true);
        body.Children.Add(rule);
        body.Children.Add(Label("Actual months are locked. Growth applies only to projections.",14,Muted));
        kind.SelectionChanged+=delegate{rule.Text=PeriodRule((string)kind.SelectedItem);};
        if(!Dialog("Import demand",body,"Review file",430))return null;
        return new PlanImport{Kind=(string)kind.SelectedItem};
    }
    static void ValidatePlanFile(string path){
        if(new FileInfo(path).Length>25*1024*1024)throw new InvalidDataException("Choose a file under 25 MB.");
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(ext==".xls"||ext==".ppt")return;
        if(ext!=".xlsx"&&ext!=".pptx")throw new InvalidDataException("Choose Excel or PowerPoint.");
        using(var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
        using(var zip=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Read)){
            if(zip.Entries.Count>2000||zip.Entries.Sum(e=>e.Length)>80000000)
                throw new InvalidDataException("Office document exceeds the import limit.");
        }
    }
    static int[][] ModelSlideTable(string file,int[][] current,Dictionary<string,string> trace){
        XNamespace a="http://schemas.openxmlformats.org/drawingml/2006/main";
        var records=new List<string[]>();
        bool other=false;
        using(var stream=File.OpenRead(file))
        using(var zip=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Read)){
            foreach(string part in OrderedParts(zip,"ppt","presentation","sldId"))
            foreach(var table in XmlPart(zip,part).Descendants(a+"tbl")){
                var rows=table.Elements(a+"tr").Select(tr=>tr.Elements(a+"tc").Select(c=>
                    String.Concat(c.Descendants(a+"t").Select(t=>t.Value)).Trim()).ToArray()).ToArray();
                if(rows.Length==0||!InputHeader(rows[0],"DEMAND")){other=true;continue;}
                if(records.Count>0)throw new InvalidDataException("Use a single monthly Period table.");
                records.AddRange(rows);
            }
        }
        if(records.Count==0)return null; // Fall back to the reconciled FY27 deck.
        if(other)throw new InvalidDataException("Remove unrelated tables from the monthly presentation.");
        var locations=new Dictionary<string[],string>();
        for(int i=1;i<records.Count;i++)locations.Add(records[i],"PowerPoint table row "+(i+1));
        return ParseModelTable(records.ToArray(),current,trace,locations);
    }
}
