using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;

public partial class Planner {
    static readonly Dictionary<string,string> locations=new Dictionary<string,string>{
        {"original","Overview / Original demand"},{"capacity","Overview / Capacity"},{"service","Overview / Serviced demand"},
        {"util","Overview / Utilization"},{"surplus","Overview / Surplus"},{"short","Overview / Shortage"},
        {"plot","Overview / Monthly chart and tooltip"},{"shift","Overview / Month shift control"},
        {"strip","Overview / North monthly shortage strip"},{"ring","Overview / Demand coverage ring"},
        {"lines","Overview / All lines · assigned load"},{"balance","Overview / H assembly balance"},
        {"transfer","Overview / IUT"},{"insight","Overview / Months with shortages"},
        {"demand","Overview / Monthly demand bar"},{"growth","Overview / Demand increase"},
        {"field","What-if / Monthly inputs"},{"total","What-if / All engines"},{"trialDemand","What-if / Line demand"},
        {"trialCap","What-if / Line capacity"},{"trialGap","What-if / Net gap"},{"trialTransfer","What-if / Automatic transfer"},
        {"table","Breakdown / Line table"},{"bars","Breakdown / Load by line"},{"details","Breakdown / Monthly calculation details"},
        {"group","Breakdown / Group metrics"},{"focus","Breakdown / Focus cards"},{"insights","Breakdown / Key insights"},
        {"heat","Annual Heatmap / Resource × month"},{"heatSummary","Annual Heatmap / Summary"},
        {"annualView","Overview / Annual view"},{"advice","Overview / Capacity analysis outcome"},{"trialAdvice","What-if / Capacity analysis outcome"},{"reportAdvice","Breakdown / Capacity analysis outcome"},
        {"history","Revision History / Import totals"},{"revisions","Revision History / Saved scenario details"},
        {"import","Import review / Source check"},{"preview","Import review / Monthly totals"},
        {"mix","Import review / Demand overview"},{"capreview","Import review / Capacity limits"},
        {"trace","Logic & Rules / Calculation trace"}
    };
    static readonly string[] categories={"IMP · Imports","DEM · Demand","GRW · Growth","RTE · Routing","REG · Allocation","CAP · Limits and shifts","HAS · H assembly","TRF · Transfers","AAS · A assembly","LCV · LCV assembly","PSB · PSB assembly","MCH · Machining","BOF · Outside supply","KPI · Overview metrics","COV · Coverage","ASN · Assigned work","BRK · Breakdown","ANN · Annual totals","HTM · Heatmap","WIF · What-if","REV · Revisions","VAL · Reconciliation","INF · Capacity advice"};
    static readonly string[] metricTargets={"original","capacity","service","util","surplus","short"};
    static string Usage(Formula f){return String.Join("   •   ",f.Uses.Select(u=>locations[u]));}
    static string FormulaFor(int i,int k){
        return new[]{"KPI01","KPI02","KPI03","KPI04","KPI05","KPI06","DEM04",lineIds[k],lineIds[k],"TRF01","AAS03",lineIds[k],"COV01","ASN01"}[i];
    }
    AuditRun audit;
    int auditMode,auditOffset;
    bool auditing;
    StackPanel auditPanel,auditTable,formulaDetail;
    WrapPanel auditNav,traceFilters;
    TextBox auditSearch;
    ComboBox categoryFilter,usageFilter,statusFilter,traceMonth;
    Formula picked;
    AuditResult inspected;
    string auditError;
    int listedMode=-1;
    static TextBlock Strong(string text,int size,string color){
        var t=Label(text,size,color,true);t.FontWeight=FontWeights.Bold;return t;
    }
    static string Tone(string status){return status=="Passed"?Forest:status=="Failed"?Scarlet:status=="Unverifiable"?"#914900":Muted;}
    static string GroupStatus(IEnumerable<AuditResult> rows){
        if(rows==null)return "Not run";
        var statuses=rows.Select(v=>v.Status).Distinct().ToArray();
        return new[]{"Failed","Unverifiable","Passed","Not applicable"}.FirstOrDefault(statuses.Contains)??"Not run";
    }
    void StartAudit(){
        audit=null;auditError=null;
        try{audit=VerifyPlan();}
        catch(Exception ex){auditError="Verification stopped. "+ex.Message;}
    }
    void AuditHeader(StackPanel page,WrapPanel filters){
        traceFilters=filters;listedMode=-1;auditOffset=0;auditTable=null;auditNav=new WrapPanel();
        auditPanel=new StackPanel();formulaDetail=new StackPanel();
        page.Children.Insert(0,auditNav);page.Children.Add(formulaDetail);page.Children.Add(auditPanel);
        auditing=true;inspected=null;picked=byId[FormulaFor(selectedRule,ruleLine)];
        StartAudit();
        if(returnToInference&&audit!=null&&selectedRule==5){
            inspected=audit.Rows.FirstOrDefault(c=>c.Month==ruleMonth&&c.Line==ruleLine&&c.Rule.Id=="INF01"&&c.Delta.HasValue);
            if(inspected!=null)picked=inspected.Rule;
        }
        auditing=false;
    }
    void AuditTab(int mode){
        auditMode=mode;
        var bar=auditNav;bar.Children.Clear();
        string[] tabs={"Formula register","Calculation trace","Verification report"};
        for(int i=0;i<3;i++){
            int target=i;
            var b=RuleLink(bar,tabs[i],delegate{AuditTab(target);});
            b.Background=Ink(i==mode?Navy:"White");
            ((TextBlock)b.Content).Foreground=Ink(i==mode?"White":Ocean);
            AutomationProperties.SetItemStatus(b,i==mode?"Selected":"");
        }
        traceFilters.Visibility=ruleLayout.Visibility=formulaDetail.Visibility=mode==1?Visibility.Visible:Visibility.Collapsed;
        auditPanel.Visibility=mode==1?Visibility.Collapsed:Visibility.Visible;
        if(mode!=1)RuleLink(bar,"← Back",BackFromRules);
        if(mode==1){DrawInspection();Viewport.ScrollToTop();return;}
        if(listedMode==mode){DrawRegister();Viewport.ScrollToTop();return;}
        listedMode=mode;auditTable=null;auditOffset=0;
        auditPanel.Children.Clear();
        var head=new WrapPanel{Margin=new Thickness(0,8,0,6)};
        auditPanel.Children.Add(head);
        if(audit!=null){
            RuleLink(head,"Run verification",delegate{StartAudit();inspected=null;listedMode=-1;AuditTab(2);});
            RuleLink(head,"Export Excel",delegate{ChooseExport(false);});
            RuleLink(head,"Export PDF",delegate{ChooseExport(true);});
        }
        head.Children.Add(Label("   "+formulas.Length+" definitions   /   "+categories.Length+" categories   /   "+RuleVersion,14,Muted,true));
        if(audit==null){
            auditPanel.Children.Add(Tile(Label(auditError??(source==null?(savedCapacity==null?"Import capacity, then demand to run checks.":"Import demand to run checks."):"Correct invalid What-if inputs before verifying."),14,Warn,true),"#FFF1DE"));
            if(invalid>=0)RuleLink(auditPanel,"Correct inputs",CorrectInput);
            if(mode==2)return;
        }else if(mode==2){
            var stats=new WrapPanel();
            auditPanel.Children.Add(stats);
            foreach(var status in new[]{"Failed","Unverifiable","Passed","Not applicable"}){
                var b=RuleLink(stats,status+"   "+Num(audit.Rows.Count(t=>t.Status==status)),delegate{statusFilter.SelectedItem=status;});
                b.Background=Ink("White");b.Content=Strong((string)AutomationProperties.GetName(b),16,Tone(status));
            }
            auditPanel.Children.Add(Label(audit.When.ToString("dd MMM yyyy HH:mm:ss")+"   /   12 months   /   "+ScenarioTitle+"   /   "+Num(audit.Rows.Count)+" checks",14,Navy,true));
            auditPanel.Children.Add(Label("Business approval pending. Review exceptions and assumptions, then sign the exported report.",14,Muted));
        }else{
            auditPanel.Children.Add(Label("Select a formula to inspect its inputs, Excel calculation, C# implementation and exact screen locations.",14,Muted));
        }
        var filters=new WrapPanel{Margin=new Thickness(0,10,0,4)};auditPanel.Children.Add(filters);
        auditSearch=new TextBox{Height=44,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8)};
        Field(filters,"Find a formula, ID or engine",auditSearch,226);
        categoryFilter=Choice(filters,"Category",192,new[]{"All categories"}.Concat(categories).ToArray(),0);
        usageFilter=Choice(filters,"Used in",185,new[]{"All screens"}.Concat(locations.Values.Select(v=>v.Split('/')[0].Trim()).Distinct()).ToArray(),0);
        statusFilter=Choice(filters,"Verification",148,new[]{"All statuses","Failed","Unverifiable","Passed","Not applicable","Not run"},0);
        auditTable=new StackPanel();auditPanel.Children.Add(auditTable);
        auditSearch.TextChanged+=delegate{auditOffset=0;DrawRegister();};
        foreach(var box in new[]{categoryFilter,usageFilter,statusFilter})box.SelectionChanged+=delegate{auditOffset=0;DrawRegister();};
        DrawRegister();Viewport.ScrollToTop();
    }
    void DrawRegister(){
        if(auditTable==null||auditMode==1)return;
        var panel=auditTable;panel.Children.Clear();
        bool report=auditMode==2;
        var groups=audit==null?null:audit.Rows.ToLookup(row=>row.Rule);
        string q=ImportKey(auditSearch.Text);
        var results=new List<AuditResult>();
        Func<AuditResult,int> rank=t=>t.Status=="Failed"?0:t.Status=="Unverifiable"?1:t.Status=="Passed"?2:3;
        foreach(var f in formulas){
            if(categoryFilter.SelectedIndex>0&&!((string)categoryFilter.SelectedItem).StartsWith(f.Category+" "))continue;
            if(usageFilter.SelectedIndex>0&&!f.Uses.Any(u=>locations[u].StartsWith(usageFilter.SelectedItem+" /")))continue;
            var set=groups==null?null:groups[f];
            bool found=ImportKey(f.Id+" "+f.Name+" "+f.Expression+" "+f.Explanation+" "+Usage(f)).Contains(q);
            if(report){
                results.AddRange(set.Where(t=>(found||ImportKey(t.Scope+" "+t.Period).Contains(q))&&(statusFilter.SelectedIndex<=0||t.Status==(string)statusFilter.SelectedItem)));
            }else if((found||set!=null&&set.Any(t=>ImportKey(t.Scope).Contains(q)))&&(statusFilter.SelectedIndex<=0||GroupStatus(set)==(string)statusFilter.SelectedItem))
                results.Add(new AuditResult{Rule=f});
        }
        if(report)results=results.OrderBy(rank).ToList();
        var pager=new WrapPanel();panel.Children.Add(pager);
        const int size=10;
        var prev=RuleLink(pager,"‹ Previous",delegate{auditOffset-=size;DrawRegister();});
        var next=RuleLink(pager,"Next ›",delegate{auditOffset+=size;DrawRegister();});
        prev.IsEnabled=auditOffset>0;next.IsEnabled=auditOffset+size<results.Count;
        pager.Children.Add(Label(results.Count==0?"No matching results":(auditOffset+1)+"–"+Math.Min(auditOffset+size,results.Count)+" of "+Num(results.Count),14,Navy,true));
        bool narrow=Ui<StackPanel>("Page").ActualWidth<760;
        if(!narrow)panel.Children.Add(AuditColumns(new[]{"Formula",report?"Scope and period":"Equation",report?"Expected / app / Δ":"Used in","Verification"},true,"",false));
        foreach(var item in results.Skip(auditOffset).Take(size)){
            var f=item.Rule;
            string state=report?item.Status:GroupStatus(groups==null?null:groups[f]);
            string[] cells={f.Id+"   "+f.Name,report?item.Scope+" · "+item.Period:f.Display,
                report?item.Delta.HasValue?Show(item.Expected)+" / "+Show(item.Actual)+" / "+Show(item.Delta):item.Note:
                locations[f.Uses[0]]+(f.Uses.Length>1?"   +"+(f.Uses.Length-1):""),state};
            var button=new Button{Content=AuditColumns(cells,false,state,narrow),Background=Ink(panel.Children.Count%2==0?"White":"#EFF5FC"),HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(0)};
            AutomationProperties.SetName(button,String.Join(", ",cells));
            button.Click+=delegate{Inspect(f,report?item:null);};panel.Children.Add(button);
        }
    }
    static FrameworkElement AuditColumns(string[] cells,bool header,string state,bool narrow){
        var g=new Grid{Background=header?Ink(Navy):null};
        if(!narrow)foreach(int w in new[]{26,36,23,15})g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)});
        for(int i=0;i<cells.Length;i++){
            if(narrow)g.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var label=Label(cells[i],header?13:i==1?15:13,header?"White":i==3?Tone(state):i==0?Ocean:Navy,i!=2);
            if(!header&&i==1)label.FontWeight=FontWeights.Bold;
            label.Margin=narrow?new Thickness(9,3,8,2):new Thickness(10,9,5,9);
            if(narrow)Grid.SetRow(label,i);else Grid.SetColumn(label,i);
            g.Children.Add(label);
        }
        return g;
    }
    void Inspect(Formula f,AuditResult row){
        if(row==null&&audit!=null)row=audit.Rows.Where(v=>v.Rule==f).OrderByDescending(v=>v.Month==ruleMonth).ThenByDescending(v=>v.Line==ruleLine).FirstOrDefault();
        picked=f;inspected=row;auditing=true;
        if(row!=null&&audit!=null){
            if(row.Month>=0)traceMonth.SelectedIndex=ruleMonth=row.Month;
            if(row.Line>=0)ruleResource.SelectedIndex=ruleLine=row.Line;
            int id=Array.IndexOf(new[]{"KPI01","KPI02","KPI03","KPI04","KPI05","KPI06","DEM04","DEM01","REG01","TRF01","AAS03","MCH01","COV01","ASN01"},f.Id);
            selectedRule=id>=0&&Applies(id,ruleLine)?id:RuleFor(ruleLine);
        }
        auditing=false;FilterRules();DrawRule();AuditTab(1);
    }
    void DrawInspection(){
        if(formulaDetail==null||auditMode!=1||auditing)return;
        var body=formulaDetail;body.Children.Clear();
        var f=picked;var t=inspected;
        if(audit!=null&&t==null)t=audit.Rows.FirstOrDefault(c=>c.Rule==f&&(c.Month<0||c.Month==ruleMonth)&&c.Line==ruleLine)
            ??audit.Rows.FirstOrDefault(c=>c.Rule==f&&(c.Month<0||c.Month==ruleMonth));
        var title=new StackPanel();
        title.Children.Add(Label(f.Id+"    /    "+f.Name,16,"#CAE1FF",true));
        title.Children.Add(Strong(f.Display,21,"White"));
        if(t!=null&&t.Delta.HasValue)title.Children.Add(Strong("= "+t.Excel.Replace("*"," × ").Replace("/"," ÷ ").Replace("-"," − ").Replace("+"," + ").Replace(",",", ")+"  =  "+Show(t.Expected),18,"#FFDD99"));
        body.Children.Add(Tile(title,Navy,16));
        var description=Label(f.Explanation,15,Navy);
        description.Margin=new Thickness(5,6,5,6);body.Children.Add(description);
        if(audit!=null){
            var choices=audit.Rows.Where(c=>c.Rule==f&&(c.Month==ruleMonth||c.Month<0)).ToArray();
            var options=new WrapPanel();body.Children.Add(options);
            if(choices.Length>1){
                var picker=Choice(options,"Calculation scope",225,choices.Select(c=>c.Scope).ToArray(),Array.IndexOf(choices,t));
                picker.SelectionChanged+=delegate{if(picker.SelectedIndex>=0)Inspect(f,choices[picker.SelectedIndex]);};
            }
            if(t!=null){
                var text=new StackPanel{Margin=new Thickness(6)};
                text.Children.Add(Label(t.Period+"    /    "+t.Scope,15,Navy,true));
                text.Children.Add(Strong(t.Status+(t.Delta.HasValue?"    ·    Expected "+Show(t.Expected)+"    /    App "+Show(t.Actual)+"    /    Difference "+Show(t.Delta):"    "+t.Note),15,Tone(t.Status)));
                options.Children.Add(text);
                if(t.Inputs!=null)body.Children.Add(Label(t.Inputs,14,Muted));
            }else body.Children.Add(Label("No applicable check for this month.",14,Muted));
        }
        var technical=new StackPanel();
        technical.Children.Add(Strong("Excel    ="+(t==null||t.Excel==null?f.Expression:t.Excel),15,Navy));
        technical.Children.Add(Label("C#    "+f.Method+"    /    "+RuleVersion,14,Ocean,true));
        var code=Label(f.Code,14,Navy);code.FontFamily=new FontFamily("Consolas");technical.Children.Add(code);
        body.Children.Add(new Expander{Header="Technical implementation   ·   Excel and C#",Content=technical,Background=Ink("White"),Padding=new Thickness(9),Margin=new Thickness(0,8,0,8)});
        body.Children.Add(Strong("Used in",16,Navy));
        var uses=new WrapPanel();body.Children.Add(uses);
        foreach(string key in f.Uses){
            int line=t!=null&&t.Line>=0?t.Line:ruleLine;
            if(!AppliesAt(key,line))continue;
            if(audit==null||key=="trace"||locations[key].StartsWith("Import review")){
                uses.Children.Add(Tile(Label(locations[key]+(locations[key].StartsWith("Import")?" · during import":""),13,Muted,true),"White",7));
            }else RuleLink(uses,locations[key]+" ↗",delegate{JumpTo(key,t);});
        }
        if(audit!=null&&source!=null&&invalid<0){
            RuleLink(uses,"Source details ↘",delegate{
                var evidence=ruleBody.Children.OfType<Expander>().LastOrDefault();
                if(evidence==null)return;
                evidence.IsExpanded=true;
                var panel=(StackPanel)evidence.Content;
                var input=panel.Children.OfType<Expander>().FirstOrDefault(e=>t!=null&&((TextBlock)e.Header).Text.StartsWith(t.Scope+"   ·"));
                if(input!=null)input.IsExpanded=true;
                Viewport.UpdateLayout();(input??evidence).BringIntoView();
            });
        }
        var deps=new WrapPanel();body.Children.Add(deps);
        foreach(var id in f.Parents.Where(id=>DependencyApplies(id,t)))RuleLink(deps,"← "+id+"  "+byId[id].Name,delegate{Inspect(byId[id],null);});
        foreach(var child in formulas.Where(c=>c.Parents.Contains(f.Id)))RuleLink(deps,child.Id+"  "+child.Name+" →",delegate{Inspect(child,null);});
        body.Children.Add(Label("← Inputs     /     Downstream calculations →     ·     The walkthrough below follows the selected production line.",13,Muted));
    }
    static bool DependencyApplies(string id,AuditResult t){
        if(t==null||t.Line<0)return true;
        if(id=="TRF01"||id=="CAP05")return t.Line==3||t.Line==4;
        if(id=="AAS01")return t.Line==5;
        if(id=="AAS02")return t.Line==6;
        return t.Rule.Id!="KPI07"||id=="GRW01"||lineIds[t.Line]==id;
    }
    static bool AppliesAt(string key,int line){
        if(key=="strip")return line==3;
        if(new[]{"transfer","balance","trialTransfer"}.Contains(key))return line==3||line==4;
        if(line==14&&(key=="annualView"||key=="advice"||key=="heat"||key=="shift"||key=="plot"||key=="ring"||key=="insight"||metricTargets.Contains(key)))return false;
        return true;
    }
    void JumpTo(string key,AuditResult result){
        int k=result!=null&&result.Line>=0?result.Line:ruleLine;
        int m=result!=null&&result.Month>=0?result.Month:ruleMonth;
        int group=result!=null?result.Group:-1;
        period.SelectedIndex=m;
        FrameworkElement target;
        if(key=="history"||key=="revisions"){
            scenarioHistory=key=="revisions";Navigate(4);target=Ui<StackPanel>("Entries").Children[0] as FrameworkElement;
        }else if(key=="heat"||key=="heatSummary"){
            ruleLine=k;ruleMonth=m;resourceBox.SelectedIndex=k;Navigate(3);
            target=key=="heat"?(FrameworkElement)ruleCell:Ui<StackPanel>("Heat");
        }else if(locations[key].StartsWith("Breakdown")){
            ChooseGroup(group>=0?group:Array.FindIndex(groupKeys,set=>set.Contains(k)));
            breakPlant.SelectedIndex=0;focusKey=group>=0?-1:k;Navigate(2);
            if(key=="reportAdvice")target=Ui<Border>("ReportAdvice");
            else if(key=="details"){
                Ui<Expander>("ReportRaw").IsExpanded=true;
                target=rowButtons[k];
            }else {
                string name=key=="focus"?"ReportFocus":key=="group"?"ReportMetrics":key=="insights"?"ReportInsights":key=="bars"?"ReportGraph":"ReportTable";
                var area=Ui<Panel>(name);
                target=area;
                if(result!=null&&key=="group"){
                    int col=Array.IndexOf(new[]{"BRK01","BRK02","BRK06"},result.Rule.Id);
                    target=(FrameworkElement)area.Children[col<0?3:col];
                }
                if(result!=null&&key=="focus")target=(FrameworkElement)area.Children[result.Rule.Id=="BRK08"?1:result.Rule.Id.StartsWith("ANN")?2:0];
                if(key=="table"||key=="bars"){
                    var row=area.Children.OfType<Button>().FirstOrDefault(b=>Equals(b.Tag,focusKey));
                    if(row!=null)target=row;
                }
            }
        }else if(locations[key].StartsWith("What-if")){
            Navigate(1);Ui<ComboBox>("ImpactLine").SelectedIndex=k;
            if(key=="field"){
                int index=-1;
                if(result!=null)index=Array.FindIndex(Enumerable.Range(0,fields.Length).ToArray(),i=>FieldTitle(i)==result.Scope);
                if(index<0&&result!=null){
                    var site=limits.FirstOrDefault(l=>l.Name==result.Scope);
                    if(site!=null)index=site.Three;
                }
                if(index<0)index=routes[k][0];
                SelectEditor(index==27||index==28?3:demandFields.Contains(index)?0:k>=11&&k!=13?3:groupKeys[4].Contains(k)?2:1);
                target=inputs[index];
            }else if(key=="trialAdvice")target=Ui<Border>("TrialAdvice");
            else if(key=="trialTransfer")target=Ui<StackPanel>("ImpactChart");
            else target=(FrameworkElement)Ui<UniformGrid>("TrialMetrics").Children[key=="total"?0:key=="trialDemand"?1:key=="trialCap"?2:3];
        }else{
            if(key=="lines")Ui<CheckBox>("Filter").IsChecked=false;
            OpenLine(k==14?11:k,m);
            int metric=Array.IndexOf(metricTargets,key);
            if(key=="annualView"){viewBox.SelectedIndex=1;target=Ui<UniformGrid>("Metrics");}
            else if(key=="advice")target=Ui<StackPanel>("OverviewAdvice");
            else if(metric>=0)target=metricButtons[metric];
            else if(key=="lines")target=Ui<StackPanel>("Lines").Children.OfType<FrameworkElement>().FirstOrDefault(t=>Equals(t.Tag,k))??Ui<StackPanel>("Lines");
            else if(key=="plot"||key=="demand"||key=="shift")target=Ui<Grid>("Plot").Children.OfType<FrameworkElement>().FirstOrDefault(t=>Equals(t.Tag,key=="shift"?"shift"+m:"month"+m))??Ui<Grid>("Plot");
            else if(key=="strip")target=(FrameworkElement)Ui<UniformGrid>("Coverage").Children[m];
            else if(key=="transfer"||key=="balance"){
                string id=result==null?"":result.Rule.Id;
                int pos=key=="transfer"?2:id=="HAS02"?0:id=="HAS03"?1:id=="TRF03"?3:-1;
                target=pos<0?Ui<FrameworkElement>("TransferCard"):(FrameworkElement)overviewBalance.Children[pos];
            }
            else if(key=="growth")target=growthBox;
            else target=Ui<FrameworkElement>(key=="ring"?"RingCard":key=="insight"?"Insight":"TransferCard");
        }
        if(target==null)return;
        Viewport.UpdateLayout();
        target.Focus();target.BringIntoView();
        var glow=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=0,BlurRadius=12,Color=Colors.DodgerBlue};
        var prior=target.Effect;
        target.Effect=glow;
        var fade=new System.Windows.Media.Animation.DoubleAnimation(1,0,TimeSpan.FromSeconds(2));
        fade.Completed+=delegate{if(target.Effect==glow)target.Effect=prior;};
        glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty,fade);
    }
}
