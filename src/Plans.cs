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
    static readonly string[] planTypes={GenericPlan,"3+9","6+6","9+3","Corporate"};
    string activeKind=GenericPlan,workingKind=GenericPlan,pendingKind=GenericPlan;
    static string PlanTitle(string kind){return ActualMonths(kind)>0?"MPB "+kind:kind;}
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

    string SelectPlanType(string path){
        string suggested=SuggestedKind(path);
        var panel=new StackPanel();
        panel.Children.Add(Label(Path.GetFileName(path),16,Navy,true));
        var category=Choice(panel,"Category",240,new[]{"MPB","Corporate","Demand"},ActualMonths(suggested)>0?0:suggested=="Corporate"?1:2);
        var options=new StackPanel();
        panel.Children.Add(options);
        var split=Choice(options,"MPB split",240,new[]{"3+9","6+6","9+3"},Math.Max(0,ActualMonths(suggested)/3-1));
        var hint=Label("",14,Ocean,true);
        panel.Children.Add(hint);
        Func<string> selected=()=>category.SelectedIndex==0?(string)split.SelectedItem:(string)category.SelectedItem;
        Action sync=()=>{
            options.Visibility=category.SelectedIndex==0?Visibility.Visible:Visibility.Collapsed;
            hint.Text=PeriodRule(selected())+(category.SelectedIndex==0?" · Actuals are locked.":"");
        };
        category.SelectionChanged+=delegate{sync();};split.SelectionChanged+=delegate{sync();};sync();
        return Dialog("Import demand",panel,"Review file")?selected():null;
    }
    XElement[] PlanCategories(){
        return HistoryRows().Where(e=>(string)e.Attribute("kind")=="Demand import"&&e.Attribute("plan")!=null&&
            !String.IsNullOrWhiteSpace((string)e.Attribute("demand")))
            .GroupBy(SavedKind).Select(g=>g.First()).OrderBy(x=>Array.IndexOf(planTypes,SavedKind(x))).ToArray();
    }
    void BuildPlanHeader(){
        Btn("Baseline").Click+=delegate{
            var menu=new ContextMenu{PlacementTarget=Btn("Baseline"),Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
            foreach(var entry in PlanCategories()){
                var option=new MenuItem{Header=PlanTitle(SavedKind(entry))+"   ·   "+(string)entry.Attribute("demand")+"   ·   "+(string)entry.Attribute("when"),IsChecked=(string)entry.Attribute("id")==revision};
                option.Click+=delegate{if(DiscardTrial())OpenSavedDemand(entry);};
                menu.Items.Add(option);
            }
            if(menu.Items.Count==0)menu.Items.Add(new MenuItem{Header="Import a demand plan first",IsEnabled=false});
            menu.IsOpen=true;
        };
        BuildComparison();
    }
    void RefreshDemandPicker(){
        Btn("Baseline").Content=(source==null?"Select baseline":"Baseline   "+PlanTitle(activeKind))+"   ▾";
        Btn("Baseline").IsEnabled=savedCapacity!=null;
        Btn("Baseline").ToolTip=source==null?"Choose a saved demand":scenarioDemand??demandName;
        UpdateComparisonControls();
    }
    void OpenSavedDemand(XElement entry){
        int[][] data;
        XElement evidence;
        try{
            // Historical rows also hold old capacity limits. Only restore demand and its sources.
            var saved=Rows(entry);
            data=CopyPlan(savedCapacity);
            for(int m=0;m<data.Length;m++)foreach(int i in demandFields)data[m][i]=saved[m][i];
            var prior=entry.Element("evidence")??new XElement("evidence");
            evidence=new XElement("evidence",
                baseEvidence.Elements("input").Where(e=>!demandFields.Contains((int)e.Attribute("field"))),
                prior.Elements("input").Where(e=>demandFields.Contains((int)e.Attribute("field"))),
                prior.Elements("ppt"));
        }catch(Exception ex){Notice("Cannot open this demand. "+ex.Message);return;}
        var schedule=source==null?null:baseShifts;
        if(basePriority!=null)SetPriorities(basePriority);
        scenarioHistory=false;
        revision=(string)entry.Attribute("id")??"";
        demandName=(string)entry.Attribute("demand");
        workingKind=SavedKind(entry);
        inputNote=PlanTitle(workingKind)+" · "+PeriodRule(workingKind);
        baseEvidence=evidence;source=data;
        Activate(data,demandName);
        baselineVersion=loadedVersion=(string)entry.Attribute("rules");
        if(schedule!=null){
            baseShifts=schedule;shifts=(int[])schedule.Clone();ShowMonth();
        }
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
        if(records.Count==0)return null; // Try sectioned demand or the reconciled FY27 deck.
        if(other)throw new InvalidDataException("Remove unrelated tables from the monthly presentation.");
        var locations=new Dictionary<string[],string>();
        for(int i=1;i<records.Count;i++)locations.Add(records[i],"PowerPoint table row "+(i+1));
        return ParseModelTable(records.ToArray(),current,trace,locations);
    }
}
