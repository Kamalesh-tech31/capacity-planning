using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;

public partial class Planner {
    int[][] baseline;
    int[] basePriority,dispatch=new int[3];
    decimal baseGrowth;

    string trialTitle="Working plan",revision="";
    string testArchive=null;
    string scenarioDemand,scenarioCapacity;
    int legacyShift;
    void RestoreSource(){
        if(activeKind!=workingKind)ClearComparison();activeKind=workingKind;
        legacyShift=0;scenarioEvidence=null;scenarioValues=null;loadedVersion=baselineVersion;scenarioDemand=scenarioCapacity=null;
        Txt("Source").Text="Demand   "+demandName+"     /     Capacity   "+Path.GetFileName(book);
        Txt("InputNote").Text=inputNote;
    }
    string ArchiveFolder {get{return testArchive??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "EnginePlanner",startedInDemo?"Demo":"FY27");}}
    bool DiscardTrial(){
        return !dirty||MessageBox.Show(this,"Discard unsaved scenario changes?","Temporary scenario",MessageBoxButton.OKCancel)==MessageBoxResult.OK;
    }
    void CaptureSettings(){basePriority=(int[])dispatch.Clone();}
    Orders BaseOrders(){return new Orders{Auto=permutations[basePriority[0]],A4First=basePriority[1]==0,Psb=basePriority[2]==0?null:permutations[basePriority[2]-1]};}
    void SetGrowth(decimal percent){
        loading=true;growth=percent;
        growthBox.SelectedIndex=percent==0?0:percent==10?1:percent==20?2:percent==33?3:4;
        custom.Text=percent.ToString();custom.Background=Ink("White");loading=false;
    }
    void SetPriorities(int[] values){
        dispatch=(int[])values.Clone();
        orders.Auto=permutations[values[0]];orders.A4First=values[1]==0;
        orders.Psb=values[2]==0?null:permutations[values[2]-1];
    }
    void ResetTrial(){
        if(!DiscardTrial())return;
        for(int m=0;m<12;m++)Reset(m);
        RestoreSource();SetPriorities(basePriority);shifts=(int[])baseShifts.Clone();SetGrowth(baseGrowth);dirty=false;trialTitle="Working plan";ShowMonth();
    }
    string Difference(int[][] values,int[] schedule,decimal percent,int[] priority,int[][] allocations=null,decimal?[,] amounts=null){
        var diff=new StringBuilder();
        for(int m=0;m<12;m++){
            if(baseSites[m]==null&&(allocations??siteWeights)[m]==null)continue;
            var prior=Distribution(Working(m),baseSites[m]);
            var next=Distribution(WithEdits(values[m],percent,m,amounts??overrides,activeKind), (allocations??siteWeights)[m]);
            for(int j=0;j<15;j++)if(prior[j]!=next[j])
                diff.AppendLine(months[m]+"   "+poolNames[j/3]+" · "+plantNames[j%3]+"   "+Num(prior[j])+" → "+Num(next[j]));
        }
        for(int m=0;m<12;m++)for(int k=0;k<resources.Length;k++){
            int slot=Slot(k,m);
            if(schedule[slot]!=baseShifts[slot]&&!FixedLimit(values[m],k))
                diff.AppendLine(months[m]+"   "+resources[k]+"   "+baseShifts[slot]+"S → "+schedule[slot]+"S");
        }
        if(percent!=baseGrowth)diff.AppendLine("Demand growth   "+baseGrowth+"% → "+percent+"%");
        if(!priority.SequenceEqual(basePriority))diff.AppendLine("Saved dispatch settings differ.");
        for(int m=0;m<12;m++)for(int i=0;i<fields.Length;i++){
            var old=baseline[m][i];var next=values[m][i];
            if(old!=next)diff.AppendLine(months[m]+"   "+FieldTitle(i)+"   "+(old<0?"—":Num(old))+" → "+(next<0?"—":Num(next)));
        }
        return diff.Length==0?"No input changes.":diff.ToString();
    }
    static int[] Numbers(string text){return text.Split(',').Select(int.Parse).ToArray();}
    static int[][] Rows(XElement item){
        var rows=item.Elements("month").Select(x=>Numbers(x.Value)).ToArray();
        if(rows.Length!=12||rows.Any(r=>r.Length!=fields.Length))throw new InvalidDataException("Unrecognized revision format.");
        foreach(var r in rows)ParseRow(r.Select(n=>n<0?"":n.ToString()).ToArray());
        return rows;
    }
    bool Record(string kind,string title,bool snapshot,string changes=null){
        try{
            Directory.CreateDirectory(ArchiveFolder);
            string id=DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6);
            var entry=new XElement("revision",new XAttribute("id",id),new XAttribute("kind",kind),new XAttribute("title",title),
                new XAttribute("user",Environment.UserName),new XAttribute("when",DateTime.Now.ToString("dd MMM yyyy  HH:mm:ss")),new XAttribute("base",revision));
            if(kind=="Scenario"||kind=="Capacity import"||kind=="Capacity update"||kind=="Demand import")
                entry.Add(new XAttribute("stream",kind=="Scenario"?"scenario":"import"));
            if(snapshot||kind=="Capacity import")entry.Add(new XAttribute("rules",RuleVersion),new XElement(ActiveEvidence));
            if(snapshot){
                entry.Add(new XAttribute("plan",activeKind));
                var data=edits.Select(ParseRow).ToArray();
                for(int month=0;month<12;month++)foreach(int i in demandFields)if(overrides[month,i].HasValue)
                    entry.Add(new XElement("adjustedBase",new XAttribute("month",month),new XAttribute("field",i),overrides[month,i].Value));
                for(int m=0;m<12;m++)if(siteWeights[m]!=null)
                    entry.Add(new XElement("allocation",new XAttribute("month",m),String.Join(",",siteWeights[m])));
                var prefs=(int[])dispatch.Clone();
                bool h2=kind=="Scenario"&&tab==1&&Ui<ComboBox>("ImpactLine").SelectedIndex==14;
                if(h2)entry.Add(new XAttribute("h2",true));
                entry.Add(new XAttribute("shift",2),new XElement("shifts",String.Join(",",shifts)),new XAttribute("growth",growth),new XAttribute("priority",String.Join(",",prefs)),
                    new XAttribute("source",Txt("Source").Text),new XAttribute("demand",scenarioDemand??demandName),new XAttribute("capacity",scenarioCapacity??Path.GetFileName(book)),new XAttribute("month",period.SelectedIndex),new XAttribute("line",resourceBox.SelectedIndex),
                    new XAttribute("engine",0),new XAttribute("view",0),
                    new XAttribute("scope",(h2?"H2 BOF":Scope)+"   /   "+months[period.SelectedIndex]+"   /   "+ScenarioTitle),
                    new XAttribute("transfer",h2?0:data.Select(Plan).Sum(p=>Math.Abs(p.Flow(resourceBox.SelectedIndex)))),new XElement("changes",changes??Difference(data,shifts,growth,prefs)));
                if(kind=="Demand import")entry.Add(new XAttribute("total",Num(data.Sum(x=>AutoTotal(x)+Lcv(x)+Psb(x)))+" engines"));
                if(kind=="Demand import"&&parsedDemand!=null){
                    var audit=new XElement("review");
                    for(int m=0;m<12;m++)foreach(int i in demandFields)
                        if(parsedDemand[m][i]!=data[m][i])audit.Add(new XElement("edit",months[m]+"   "+FieldTitle(i)+"   "+Num(parsedDemand[m][i])+" → "+Num(data[m][i])));
                    entry.Add(audit);parsedDemand=null;
                }
                foreach(var row in data)entry.Add(new XElement("month",String.Join(",",row)));
            }
            string path=Path.Combine(ArchiveFolder,id+".xml");
            entry.Save(path+".tmp");File.Move(path+".tmp",path);
            if(kind=="Working plan"||kind=="Demand import"||kind=="Capacity update")revision=id;
            return true;
        }catch(Exception e){Notice("Revision could not be saved. "+e.Message);return false;}
    }
    XElement[] HistoryRows(){
        if(!Directory.Exists(ArchiveFolder))return new XElement[0];
        var good=new System.Collections.Generic.List<XElement>();
        int skipped=0;
        foreach(var file in Directory.GetFiles(ArchiveFolder,"*.xml").OrderByDescending(s=>s)){
            try{
                var item=XElement.Load(file);
                if((string)item.Attribute("kind")=="Demand import"){SavedKind(item);Rows(item);}
                good.Add(item);
            }catch(Exception){skipped++;}
        }
        if(skipped>0)Notice(skipped+" unreadable history entries skipped. Files left unchanged.");
        return good.ToArray();
    }
    static int[] SavedSchedule(XElement entry){
        var node=entry.Element("shifts");
        var schedule=node==null?Schedule((int)entry.Attribute("shift")):Numbers(node.Value);
        if(schedule.Length!=resources.Length*12||schedule.Any(n=>n!=2&&n!=3))throw new InvalidDataException("Invalid monthly shift schedule.");
        return schedule;
    }
    static decimal?[,] SavedAdjustments(XElement entry){
        var values=new decimal?[12,fields.Length];
        foreach(var e in entry.Elements("adjustedBase")){
            int m=(int)e.Attribute("month"),i=(int)e.Attribute("field");
            if(m<0||m>=12||!demandFields.Contains(i)||(decimal)e< -9999999||(decimal)e>20000000000000m)throw new InvalidDataException("Invalid demand adjustment");
            values[m,i]=(decimal)e;
        }
        return values;
    }
    void LoadRevision(XElement entry,bool working){
        var data=Rows(entry);var prefs=Numbers((string)entry.Attribute("priority"));
        int shift=(int)entry.Attribute("shift");decimal percent=(decimal)entry.Attribute("growth");
        if(percent< -100||percent>GrowthLimit()||shift<2||shift>3||prefs.Length!=3||Enumerable.Range(0,3).Any(i=>prefs[i]<0||prefs[i]>=new[]{6,2,7}[i]))
            throw new InvalidDataException("Review revision settings and growth limit.");
        int line=(int)entry.Attribute("line"),month=(int)entry.Attribute("month"),engine=(int)entry.Attribute("engine"),view=(int)entry.Attribute("view");
        if(line<0||line>=resources.Length||month<0||month>=12||view<0||view>1||engine<0||engine>(engines[line].Contains(",")?engines[line].Split(',').Length:0))throw new InvalidDataException("Unknown saved scope.");
        activeKind=SavedKind(entry);if(working)workingKind=activeKind;ClearComparison();
        siteWeights=ReadSites(entry);if(working)baseSites=(int[][])siteWeights.Clone();
        overrides=SavedAdjustments(entry);if(working)baseOverrides=(decimal?[,])overrides.Clone();
        SavedSchedule(entry);shifts=Schedule(2);
        legacyShift=0;
        scenarioEvidence=entry.Element("evidence")??new XElement("evidence");
        loadedVersion=(string)entry.Attribute("rules");
        scenarioValues=working?null:data;
        if(working){baseEvidence=scenarioEvidence;scenarioEvidence=null;baselineVersion=loadedVersion;}
        if(working){
            if(source==null)source=CopyPlan(data);
            baseline=CopyPlan(data);sample=data;basePriority=prefs;baseGrowth=percent;baseShifts=(int[])shifts.Clone();
            revision=(string)entry.Attribute("id");Txt("Source").Text=(string)entry.Attribute("source");
            demandName=(string)entry.Attribute("demand")??"Saved demand";book=(string)entry.Attribute("capacity")??"Saved capacity";
        }
        scenarioDemand=working?null:(string)entry.Attribute("demand");scenarioCapacity=working?null:(string)entry.Attribute("capacity");
        Txt("Source").Text=(string)entry.Attribute("source");
        Txt("InputNote").Text="Saved inputs from local history. Reset all returns to the working plan.";
        for(int m=0;m<12;m++)edits[m]=data[m].Select(n=>n<0?"":n.ToString()).ToArray();
        SetPriorities(prefs);SetGrowth(percent);
        period.SelectedIndex=(int)entry.Attribute("month");resourceBox.SelectedIndex=(int)entry.Attribute("line");
        dirty=false;trialTitle=working?"Working plan":"Scenario · "+(string)entry.Attribute("title");
        ShowMonth();
        if(!working&&(bool?)entry.Attribute("h2")==true){ChooseGroup(3);Navigate(2);}
        else Navigate(0);
    }
    bool Dialog(string title,FrameworkElement body,string action){
        var window=new Window{Title=title,Width=Math.Min(620,ActualWidth>0?ActualWidth:620),SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=this,FontFamily=FontFamily,FontSize=16};
        var panel=new StackPanel{Margin=new Thickness(20)};
        window.MaxHeight=SystemParameters.WorkArea.Height;
        window.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        foreach(Type type in new[]{typeof(Button),typeof(ComboBox)})panel.Resources.Add(type,root.Resources[type]);
        panel.Children.Add(body);
        var buttons=new WrapPanel{Margin=new Thickness(0,16,0,0)};
        var yes=new Button{Content=action,Padding=new Thickness(16,8,16,8),MinHeight=44,IsDefault=true,Foreground=Ink("White"),Background=Ink(Ocean)};
        yes.Click+=delegate{window.DialogResult=true;};
        buttons.Children.Add(yes);buttons.Children.Add(new Button{Content="Cancel",IsCancel=true,Padding=yes.Padding,Margin=new Thickness(8,0,0,0),MinHeight=44});
        panel.Children.Add(buttons);return window.ShowDialog()==true;
    }
    void SaveScenario(){
        if(invalid>=0)return;
        var stack=new StackPanel();stack.Children.Add(Label("Scenario name",15,Dark,true));
        var name=new TextBox{Text=months[period.SelectedIndex]+" · "+ScenarioTitle,MaxLength=80,Padding=new Thickness(8),Margin=new Thickness(0,6,0,8)};
        stack.Children.Add(name);stack.Children.Add(Label("Save a local copy. Your working plan stays unchanged.",14,Muted));
        name.Loaded+=delegate{name.Focus();name.SelectAll();};
        if(!Dialog("Save scenario",stack,"Save scenario"))return;
        var title=name.Text.Trim();
        if(title==""){Notice("Enter a scenario name to save a copy.");return;}
        int selected=Ui<ComboBox>("ImpactLine").SelectedIndex;
        resourceBox.SelectedIndex=selected==14?11:selected;
        if(!Record("Scenario",title,true))return;
        scenarioValues=edits.Select(ParseRow).ToArray();dirty=false;trialTitle="Saved · "+title;scenarioHistory=true;Navigate(4);
    }
    void ReviewRevision(XElement entry){
        var rows=Rows(entry);
        var priority=Numbers((string)entry.Attribute("priority"));
        int shift=(int)entry.Attribute("shift");decimal percent=(decimal)entry.Attribute("growth");
        string changes=Difference(rows,SavedSchedule(entry),percent,priority,ReadSites(entry),SavedAdjustments(entry));
        var body=new StackPanel();
        decimal before=Enumerable.Range(0,12).Select(Working).Sum(r=>(decimal)Lcv(r)+AutoTotal(r)+Psb(r));
        decimal after=rows.Select((r,m)=>WithEdits(r,percent,m,SavedAdjustments(entry),SavedKind(entry))).Sum(r=>(decimal)Lcv(r)+AutoTotal(r)+Psb(r));
        body.Children.Add(Label("Changes from the current working plan",18,Dark,true));
        body.Children.Add(Label("Saved inputs   /   "+(string)entry.Attribute("demand")+"   /   "+(string)entry.Attribute("capacity"),14,Muted));
        if((string)entry.Attribute("base")!=revision)body.Children.Add(Tile(Label("The working plan changed since this scenario was saved. Promotion replaces all months and limits.",14,"#804008",true),"#FFF0CF",9));
        body.Children.Add(Label((string)entry.Attribute("scope")+TransferNote(entry),15,Ocean));
        body.Children.Add(Label("Annual adjusted engines   "+Num(before)+" → "+Num(after),15,Dark,true));
        body.Children.Add(EnableScrolling(new ScrollViewer{Content=Label(changes,15,Dark),MaxHeight=Math.Min(340,ActualHeight*.42),Margin=new Thickness(0,12,0,12)}));
        body.Children.Add(Label("Opening resets shifts to 2 where available. Promotion replaces the full working plan and creates a new revision. Source files remain unchanged.",14,Muted));
        if(!Dialog("Compare revision",body,"Promote to working plan")||!DiscardTrial())return;
        PromoteConfirmed(entry,rows);
    }
    void PromoteConfirmed(XElement entry,int[][] rows){
        LoadRevision(entry,false);
        var old=Txt("Source").Text;Txt("Source").Text=(string)entry.Attribute("source");
        string oldDemand=demandName,oldBook=book;demandName=(string)entry.Attribute("demand")??"Saved demand";book=(string)entry.Attribute("capacity")??"Saved capacity";
        if(!Record("Working plan","Promoted · "+(string)entry.Attribute("title"),true)){Txt("Source").Text=old;demandName=oldDemand;book=oldBook;return;}
        SaveCapacity(rows,book,ActiveEvidence);baselineVersion=RuleVersion;
        workingKind=activeKind;inputNote="Working plan promoted from a saved scenario.";RestoreSource();
        baseSites=(int[][])siteWeights.Clone();baseOverrides=(decimal?[,])overrides.Clone();baseline=CopyPlan(rows);sample=rows;CaptureSettings();baseGrowth=growth;baseShifts=(int[])shifts.Clone();trialTitle="Working plan";ShowMonth();Navigate(0);
    }
    static string TransferNote(XElement entry){
        int line=(int)entry.Attribute("line");
        return (line>=3&&line<=6)&&(int)entry.Attribute("transfer")>0?"   ·   FY IUT  "+entry.Attribute("transfer").Value:"";
    }
    bool scenarioHistory;
    readonly System.Collections.Generic.HashSet<string> openHistory=new System.Collections.Generic.HashSet<string>();
    void ShowHistory(){
        var list=Ui<StackPanel>("Entries");list.Children.Clear();
        try{
            var entries=HistoryRows().Where(x=>x.Attribute("stream")!=null).ToArray();
            var tabs=new WrapPanel{Margin=new Thickness(0,0,0,14)};list.Children.Add(tabs);
            foreach(bool scenario in new[]{false,true}){
                string key=scenario?"scenario":"import";
                bool selected=scenarioHistory==scenario;
                var button=new Button{Content=(scenario?"What-if Analysis":"Imports")+"    "+entries.Count(x=>(string)x.Attribute("stream")==key),
                    Foreground=Ink(selected?"White":Ocean),Background=Ink(selected?Ocean:"#E6F0FF"),Margin=new Thickness(0,0,6,4)};
                button.Click+=delegate{scenarioHistory=scenario;ShowHistory();};tabs.Children.Add(button);
            }
            var shown=entries.Where(x=>(string)x.Attribute("stream")== (scenarioHistory?"scenario":"import")).ToArray();
            list.Children.Add(Label(scenarioHistory?"Saved scenarios":"Accepted imports",21,Navy,true));
            var caption=Label(shown.Length==0?(scenarioHistory?"Save a scenario in What-if Analysis to review it here.":"Accepted capacity and demand files will appear here."):
                scenarioHistory&&source==null?"Import demand in Overview to open or promote a saved scenario.":"Newest first   /   Expand a row to review its details.",14,Muted);
            caption.Margin=new Thickness(0,4,0,16);list.Children.Add(caption);
            foreach(var item in shown){
                string kind=(string)item.Attribute("kind");
                bool scenario=kind=="Scenario",capacity=kind.StartsWith("Capacity");
                string name=(string)item.Attribute("title");
                string tag=scenario?"What-if":capacity?"Capacity":item.Attribute("plan")==null?"Unclassified":PlanTitle(SavedKind(item));
                var row=new DockPanel{LastChildFill=true,Margin=new Thickness(4,4,0,4)};
                var badge=Tile(Label(tag,13,capacity?Forest:Ocean,true),capacity?"#DBF3E7":"#E4F0FF",7);
                badge.Width=90;badge.Margin=new Thickness(0,0,14,0);row.Children.Add(badge);
                if(Ui<StackPanel>("Page").ActualWidth>740){
                    string summary=capacity?"Saved limits":scenario?(string)item.Attribute("scope"):((string)item.Attribute("total")??"12 months");
                    var meta=Label(summary,14,capacity?Forest:Ocean,true);
                    meta.Width=260;meta.TextAlignment=TextAlignment.Right;DockPanel.SetDock(meta,Dock.Right);row.Children.Add(meta);
                    row.Width=Math.Max(500,Ui<StackPanel>("Page").ActualWidth-114);
                }
                var info=new StackPanel();
                var title=Label(scenario?name:name.Split(new[]{" · "},StringSplitOptions.None)[0],15,Navy,true);
                title.TextTrimming=TextTrimming.CharacterEllipsis;title.TextWrapping=TextWrapping.NoWrap;
                title.MaxWidth=Math.Max(120,Ui<StackPanel>("Page").ActualWidth-(row.Width>0?490:225));title.ToolTip=name;
                info.Children.Add(title);
                info.Children.Add(Label((string)item.Attribute("when")+"    /    "+(string)item.Attribute("user"),13,Muted));
                row.Children.Add(info);
                var body=new StackPanel{Margin=new Thickness(30,12,6,10)};
                var expander=new Expander{Header=row,Content=body,HorizontalContentAlignment=HorizontalAlignment.Stretch};
                list.Children.Add(new Border{Child=expander,BorderBrush=Ink(Divider),BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(0,9,0,9)});
                string id=(string)item.Attribute("id");
                expander.Collapsed+=delegate(object sender,RoutedEventArgs args){if(args.OriginalSource==expander)openHistory.Remove(id);};
                expander.Expanded+=delegate{
                    openHistory.Add(id);
                    if(body.Children.Count>0)return;
                    try{
                        if(capacity){body.Children.Add(Label(name+"   /   Saved locally",14,Navy,true));return;}
                        var data=Rows(item);
                        body.Children.Add(Label(Totals(scenario?data.Select((x,m)=>WithEdits(x,(decimal)item.Attribute("growth"),m,SavedAdjustments(item),SavedKind(item))).ToArray():data),15,Navy,true));
                        body.Children.Add(Label("Capacity   "+(string)item.Attribute("capacity")+(scenario?"    /    "+(string)item.Attribute("scope"):""),14,Muted));
                        if(scenario)body.Children.Add(new Expander{Header="Input changes",Content=Label(item.Element("changes").Value,14,Muted)});
                        else{
                            if(item.Attribute("plan")==null)
                                body.Children.Add(Label("This older import has no plan category. Import the file again and choose a category to compare it.",14,Muted));
                            body.Children.Add(DemandChart(data));
                            var audit=item.Element("review");
                            if(audit!=null)body.Children.Add(Label(audit.HasElements?"Edited before import\n"+String.Join("\n",audit.Elements("edit").Select(x=>x.Value)):"Applied as parsed",14,audit.HasElements?Ocean:Forest,true));
                        }
                        if(source==null&&(scenario||savedCapacity==null))return;
                        var bar=new WrapPanel{Margin=new Thickness(0,10,0,0)};
                        var open=new Button{Content="Open as scenario",Background=Ink("#DCEBFD"),Foreground=Ink(Ocean)};
                        open.Click+=delegate{try{if(DiscardTrial())LoadRevision(item,false);}catch(Exception ex){Notice(ex.Message);}};
                        if(source!=null)bar.Children.Add(open);
                        if(!scenario){
                            var use=new Button{Content="Use as baseline",Margin=new Thickness(6,0,0,0)};
                            use.Click+=delegate{if(DiscardTrial())OpenSavedDemand(item);};bar.Children.Add(use);
                        }
                        if(scenario){
                            var review=new Button{Content="Review & promote",Foreground=Ink("White"),Background=Ink(Ocean),Margin=new Thickness(6,0,0,0)};
                            review.Click+=delegate{try{ReviewRevision(item);}catch(Exception ex){Notice(ex.Message);}};
                            bar.Children.Add(review);
                        }
                        body.Children.Add(bar);
                    }catch(Exception ex){Notice(ex.Message);}
                };
                expander.IsExpanded=openHistory.Contains(id);
            }
        }catch(Exception e){Notice("Cannot read local history. "+e.Message);}
    }
}
