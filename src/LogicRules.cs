using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Xml.Linq;

public partial class Planner {
    // The first six entries follow the Overview card order.
    sealed class Rule {
        public readonly string Id,Title,Text;
        public Rule(string id,string title,string text){Id=id;Title=title;Text=text;}
        public override string ToString(){return Title;}
    }
    static readonly Rule[] library={
        new Rule("ORIGINAL","Original demand","Current inputs before growth, including any edits. Assembly uses the regional share."),
        new Rule("CAPACITY","Capacity and shifts","Use the selected monthly limit. A single available limit stays fixed. H1 and Ennore share a schedule but resolve limits independently."),
        new Rule("SERVICED","Serviced demand","Local demand met within the effective limit. Exports are excluded from local service."),
        new Rule("UTILIZATION","Utilization","Local demand divided by installed capacity can exceed 100%. A zero limit gives no ratio."),
        new Rule("SURPLUS","Surplus","Unused capacity after dispatch. Overview nets the selection. Breakdown sums each line’s surplus separately."),
        new Rule("SHORTAGE","Shortfall","Local demand left unmet after dispatch. Overview shows the net gap. Heatmap tests each displayed line separately."),
        new Rule("MAPPING","Demand mapping","Check April to March and whole units. FY27 presentations reconcile monthly summaries and annual totals. SPD engines and blocks are references only."),
        new Rule("ROUTING","Engine routing","PSB A6 joins Auto. PSB P15 and all ZD30 join LCV. Only H2, H4 and H6 use shared PSB assembly. Count each source once."),
        new Rule("REGIONS","Regional allocation","Plant-wise changes override these defaults for the selected family and month. H North takes half rounded up cumulatively in H4, H6 2V, H6 4V order. H1 takes 60% of the South remainder and Ennore takes the rest, giving 50% PNR, 30% H1 and 20% Ennore. A4 and pooled A6 each use floor((3 × quantity + 2) / 5) for North. South takes each remainder."),
        new Rule("H_TRANSFER","IUTs","H-Series and A-Series serve local demand first. Either region can supply the other. A4 uses the supplying plant’s factor. Annual IUT sums monthly shipments."),
        new Rule("A_SLOTS","Assembly conversion","Each A6 requires one slot. Round A4 × 100 / 124 up in North and A4 × 100 / 142 up in South."),
        new Rule("SUPPLY","Machining and BOF","Machining and outside supply are separate checks. Their shortfalls do not reduce assembly automatically. Blank H2 limits match monthly demand. An explicit zero remains zero."),
        new Rule("COVERAGE","Demand coverage","Serviced demand divided by local demand. Zero demand gives no ratio."),
        new Rule("ASSIGNED","Assigned load","Work sent out reduces the local assignment. Incoming work increases the producing site’s load.")
    };
    static int RuleFor(int k){return k==3||k==4?9:k==5||k==6?10:k==13||k==8||k==10?7:11;}
    static string LineTitle(int k){return k==14?"H2 / BOF":resources[k];}
    readonly Button[] metricButtons=new Button[6],rowButtons=new Button[15];
    Button ruleCell;
    int ruleLine,ruleMonth,selectedRule,returnPage,returnKey,returnMetric;
    double returnScroll,returnHorizontal;
    bool fromAction,requestedAction;
    FrameworkElement returnFocus;
    StackPanel ruleBody,ruleList;
    Grid ruleLayout;
    ComboBox rulePicker,ruleResource;
    TextBox ruleSearch;
    bool compactRules;
    Button CalculationButton(int key,int id,string name,bool inference=false){
        var b=new Button{Content=Label("View calculation",12,Ocean,true),MinHeight=30,Padding=new Thickness(3),Background=Ink("White"),Margin=new Thickness(0,5,0,2)};
        AutomationProperties.SetName(b,"View calculation for "+name);
        b.Click+=delegate{inferenceEntry=inference;requestedAction=true;ruleLine=key;selectedRule=id;Navigate(5);};
        return b;
    }
    void CaptureReturn(){
        returnPage=tab;returnScroll=Viewport.VerticalOffset;returnFocus=Keyboard.FocusedElement as FrameworkElement;
        fromAction=requestedAction;requestedAction=false;
        returnToInference=inferenceEntry;inferenceEntry=false;
        var scroll=Ui<Expander>("ReportRaw").Content as ScrollViewer;
        returnHorizontal=scroll==null?0:scroll.HorizontalOffset;
        ruleMonth=Math.Max(0,period.SelectedIndex);
        if(!fromAction){
            ruleLine=tab==1?Ui<ComboBox>("ImpactLine").SelectedIndex:tab==2?(focusKey>=0?focusKey:EngineKeys().First()):resourceBox.SelectedIndex;
            ruleLine=Math.Max(0,ruleLine);
            selectedRule=source==null?6:RuleFor(ruleLine);
        }
        returnKey=ruleLine;returnMetric=selectedRule;
    }
    void BackFromRules(){
        Navigate(returnPage);
        var target=returnToInference?inferenceActions[returnKey]:fromAction?(returnPage==0?metricButtons[returnMetric]:rowButtons[returnKey]):returnFocus;
        Viewport.UpdateLayout();
        if(target==null||!target.Focus())Viewport.Focus();
        var scroll=Ui<Expander>("ReportRaw").Content as ScrollViewer;
        if(returnPage==2&&scroll!=null)scroll.ScrollToHorizontalOffset(returnHorizontal);
        Viewport.ScrollToVerticalOffset(returnScroll);
    }
    static Button RuleLink(Panel parent,string text,Action click){
        var b=new Button{Content=Label(text,14,Ocean,true),Padding=new Thickness(10,4,10,4),Margin=new Thickness(0,0,6,6),Background=Ink("#E3EEFC")};
        AutomationProperties.SetName(b,text);b.Click+=delegate{click();};parent.Children.Add(b);return b;
    }
    void BuildRules(){
        var page=Ui<StackPanel>("Rules");page.Children.Clear();
        var top=new WrapPanel();page.Children.Add(top);
        AuditHeader(page,top);
        var back=RuleLink(top,"← Back",BackFromRules);back.VerticalAlignment=VerticalAlignment.Bottom;
        if(source!=null&&invalid<0){
            var month=traceMonth=Choice(top,"Month",126,months,ruleMonth);
            ruleResource=Choice(top,"Production line",225,Enumerable.Range(0,15).Select(LineTitle).ToArray(),ruleLine);
            month.SelectionChanged+=delegate{ruleMonth=month.SelectedIndex;if(!auditing)inspected=null;DrawRule();};
            ruleResource.SelectionChanged+=delegate{
                ruleLine=ruleResource.SelectedIndex;
                if(!Applies(selectedRule,ruleLine))selectedRule=RuleFor(ruleLine);
                if(!auditing){picked=byId[FormulaFor(selectedRule,ruleLine)];inspected=null;}
                FilterRules();DrawRule();
            };
        }
        ruleLayout=new Grid();page.Children.Add(ruleLayout);
        ruleLayout.ColumnDefinitions.Add(new ColumnDefinition());
        ruleLayout.ColumnDefinitions.Add(new ColumnDefinition());
        ruleLayout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        ruleLayout.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        ruleList=new StackPanel{Margin=new Thickness(0,0,10,10)};
        ruleLayout.Children.Add(ruleList);
        ruleSearch=new TextBox{Height=40,Padding=new Thickness(8),VerticalContentAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(ruleSearch,"Search by rule, engine or metric");
        ruleList.Children.Add(Label("Search rules and lines",14,Navy,true));ruleList.Children.Add(ruleSearch);
        rulePicker=new ComboBox{Margin=new Thickness(0,6,0,6)};
        AutomationProperties.SetName(rulePicker,"Rule library");
        ruleList.Children.Add(rulePicker);
        ruleBody=new StackPanel();
        ruleLayout.Children.Add(ruleBody);
        ruleSearch.TextChanged+=delegate{FilterRules();};
        rulePicker.SelectionChanged+=delegate{if(rulePicker.SelectedItem!=null&&rulePicker.SelectedItem!=library[selectedRule])ChooseRule(Array.IndexOf(library,rulePicker.SelectedItem));};
        LayoutRules(Ui<StackPanel>("Page").ActualWidth);
        AuditTab(fromAction?1:0);
        back.Loaded+=delegate{if(tab==5&&auditMode==1)back.Focus();};
    }
    void LayoutRules(double width){
        compactRules=width<830;DrawRegister();
        ruleLayout.ColumnDefinitions[0].Width=compactRules?new GridLength(1,GridUnitType.Star):new GridLength(238);
        ruleLayout.ColumnDefinitions[1].Width=compactRules?new GridLength(0):new GridLength(1,GridUnitType.Star);
        Grid.SetColumn(ruleBody,compactRules?0:1);Grid.SetRow(ruleBody,compactRules?1:0);
        FilterRules();DrawRule();
    }
    static bool Applies(int id,int k){
        return id==8?k>=3&&k<=6:id>=9&&id<=11?RuleFor(k)==id:true;
    }
    void ChooseRule(int id){
        selectedRule=id;picked=byId[FormulaFor(id,ruleLine)];inspected=null;
        if(source!=null&&invalid<0&&!Applies(id,ruleLine)){
            int match=Enumerable.Range(0,15).First(k=>Applies(id,k));
            ruleResource.SelectedIndex=match;
        }
        else {FilterRules();DrawRule();}
    }
    void FilterRules(){
        while(ruleList.Children.Count>3)ruleList.Children.RemoveAt(3);
        string q=ImportKey(ruleSearch.Text);
        var matches=new List<Rule>();
        foreach(int id in new[]{6,7,1,8,9,10,11,0,2,3,4,5,12,13}){
            var def=library[id];
            if(!ImportKey(def.Title+" "+def.Text+" "+def.Id).Contains(q))continue;
            matches.Add(def);
            if(!compactRules||q!=""){
                var b=RuleLink(ruleList,def.Title,delegate{ChooseRule(id);ruleList.Children.OfType<Button>().First(t=>Equals(t.Tag,id)).Focus();});
                b.Tag=id;b.HorizontalContentAlignment=HorizontalAlignment.Left;b.MinHeight=34;b.Margin=new Thickness(0,3,0,0);
                b.Background=Ink(id==selectedRule?"#C9E3FF":"White");
            }
        }
        rulePicker.Visibility=compactRules&&q==""&&matches.Count>0?Visibility.Visible:Visibility.Collapsed;
        if(!rulePicker.Items.Cast<Rule>().SequenceEqual(matches)||rulePicker.SelectedItem!=library[selectedRule]){
            rulePicker.ItemsSource=matches;
            rulePicker.SelectedItem=matches.Contains(library[selectedRule])?library[selectedRule]:null;
        }
        int found=0;
        if(q!="")foreach(int k in Enumerable.Range(0,15)){
            if(!ImportKey(LineTitle(k)+" "+lineNames[k]).Contains(q))continue;
            found++;
            RuleLink(ruleList,LineTitle(k),delegate{
                ruleSearch.Clear();ruleSearch.Focus();
                if(source!=null&&invalid<0)ruleResource.SelectedIndex=k;
                ChooseRule(RuleFor(k));
            });
        }
        if(found+matches.Count==0)ruleList.Children.Add(Label("No matches",14,Muted));
    }
    static string Quantity(decimal n){return n<0?"Unavailable":Num(n);}
    static string SumText(IEnumerable<int> parts){return String.Join(" + ",parts.Select(n=>Num(n)));}
    void DrawRule(){
        DrawInspection();
        var body=ruleBody;body.Children.Clear();
        int k=ruleLine,m=ruleMonth,id=selectedRule;
        var def=library[id];
        var header=new StackPanel();
        body.Children.Add(Tile(header,Navy,14));
        header.Children.Add(Label(def.Title,19,"White",true));
        if(source==null||invalid>=0){
            header.Children.Add(Label(def.Text,15,"White"));
            if(source==null)body.Children.Add(Label(savedCapacity==null?"Import capacity first, then demand to see calculations.":"Import demand to see calculations.",16,Ocean,true));
            else RuleLink(body,"Correct inputs for "+months[invalid],CorrectInput);
            body.Children.Add(Label("Used in",17,Navy,true));
            body.Children.Add(Label(id==6?"Import review and What-if demand totals":"Overview, Breakdown, What-if Analysis and Heatmap",14,Muted));
            body.Children.Add(Label(String.Join("   ·   ",Enumerable.Range(0,15).Where(line=>Applies(id,line)).Select(LineTitle)),14,Navy));
            return;
        }
        var raw=ParseRow(edits[m]);var x=Adjusted(raw,m);var p=Plan(raw,m);
        var v=At(raw,p,k);
        bool h=k==3||k==4,a=k==5||k==6,unknown=v.Cap<0;
        string unit=a?"A6-equivalent slots":"engines";
        string shift=k==14?(unknown?"Unknown limit":""):ShiftLabel(k,m);
        string coverage=unknown?"—":CoverageText(v);
        string assigned=Num(k==14?v.Need:p.Lines[k].demand);
        string total=Num(AutoTotal(x)+Lcv(x)+Psb(x));
        string[] answers={Num(v.Original),Quantity(v.Cap),Num(v.Cover),v.Util,Num(v.Surplus),Num(v.Short),total,total,Num(v.Need),Num(Math.Abs(p.Flow(k))),Num(v.Need),Num(v.Need),coverage,assigned};
        string answer=unknown&&(id>=1&&id<=5||id==12)?"Unknown":answers[id];
        string resultUnit=id==3||id==12||answer=="Unknown"?"":id==6||id==7?" planned engines":id==9?" engines sent":id==8||id==10||id==11?" "+unit+" required":" "+unit;
        header.Children.Add(Label(answer+resultUnit,25,"White",true));
        header.Children.Add(Label(months[m]+"   /   "+LineTitle(k)+"   /   "+shift+"   /   "+ScenarioTitle,14,"#C6E1FF"));
        header.Children.Add(Label(def.Text,14,"White"));
        if(picked!=null&&picked.Id!=FormulaFor(selectedRule,k)){
            header.Children.Clear();
            header.Children.Add(Strong("Line context   /   "+LineTitle(k),18,"White"));
            header.Children.Add(Label(months[m]+"   /   "+shift+"   /   "+unit,14,"White"));
        }
        if(loadedVersion!=RuleVersion)body.Children.Add(Label("Recalculated with "+RuleVersion+". Saved rule version "+(loadedVersion??"unavailable")+".",14,Warn,true));
        var flow=new WrapPanel{Margin=new Thickness(4,7,0,7)};
        body.Children.Add(flow);
        foreach(string item in new[]{"Demand  "+Num(v.Need),"Installed  "+(unknown?"Unknown":Num(v.Cap)),h||a?p.Direction(k):null,unknown?"Shortfall unknown":"Serviced  "+Num(v.Cover)})
            if(item!=null)flow.Children.Add(Tile(Label(item,13,Navy,true),"#E2EEFC",8));
        if(unknown)body.Children.Add(Label("H2 supply is unknown. No shortfall or service level can be inferred.",14,Warn,true));
        else if(v.Cap==0)body.Children.Add(Label("Zero installed capacity. Utilization is undefined.",14,Warn,true));
        if(v.Need==0)body.Children.Add(Label("Zero demand. Coverage is undefined.",14,Muted));
        var table=new StackPanel();body.Children.Add(table);
        int[] widths={22,43,15,20};
        bool narrow=Ui<StackPanel>("Page").ActualWidth<610;
        if(!narrow)table.Children.Add(DetailLine(new[]{"Step","Input or formula","Result","Source"},widths,true));
        Action<string,string,string,string> step=(title,formula,value,origin)=>{
            bool alt=table.Children.Count%2==0;
            if(!narrow)table.Children.Add(DetailLine(new[]{title,formula,value,origin},widths,false,alt));
            else {
                var block=new StackPanel();
                block.Children.Add(Label(title+"   ·   "+value,14,Navy,true));
                block.Children.Add(Label(formula,14,Navy));block.Children.Add(Label(origin,12,Muted));
                table.Children.Add(Tile(block,alt?"#EFF5FB":"White",9));
            }
        };
        if(id==6||id==7){
            step("Auto",SumText(x.Take(5))+" + PSB A6 "+Num(x[24]),Num(AutoTotal(x)),"H4, H6 2V, H6 4V, A4, A6");
            step("LCV",RouteText(8,x,p)+" + "+RouteText(10,x,p),Num(Lcv(x)),"P15 + ZD30");
            step("PSB",RouteText(13,x,p),Num(Psb(x)),"H assembly");
            step("Planned engines",SumText(new[]{AutoTotal(x),Lcv(x),Psb(x)}),total,"Excludes SPD");
            step("With SPD engines",total+" + "+Num(x[27]),Num(AutoTotal(x)+Lcv(x)+Psb(x)+x[27]),"Reference only");
            var fy=edits.Select(ParseRow).Select(Adjusted).ToArray();
            decimal auto=fy.Sum(r=>(decimal)AutoTotal(r)),lcv=fy.Sum(r=>(decimal)Lcv(r)),psb=fy.Sum(r=>(decimal)Psb(r));
            decimal spd=fy.Sum(r=>(decimal)r[27]);
            step("FY planned engines",Num(auto)+" + "+Num(lcv)+" + "+Num(psb),Num(auto+lcv+psb),"Auto + LCV + PSB");
            step("FY with SPD",Num(auto+lcv+psb)+" + "+Num(spd),Num(auto+lcv+psb+spd),"Excludes blocks");
        }
        if(id==0||growth!=0)step("Original demand",RouteText(k,raw,growth==0?p:new MonthPlan(raw,true,orders,shifts,m,siteWeights[m])),Num(v.Original),"Before growth");
        if(IsActual(m))step("Actual","Locked at source","0%","Actual");
        else if(growth!=0)step("Growth","Round each eligible field to whole engines, ties away from zero. Exclude SPD.", Signed(growth)+"%","What-if");
        if(h){
            int cumulative=0;
            for(int j=0;j<3;j++){
                int last=cumulative;cumulative+=x[j];
                if(HasWeights(siteWeights[m],j))step(FieldTitle(j),"PNR "+Num(p.North[j])+"  ·  H1 "+Num(p.Sites[j*3+1])+"  ·  Ennore "+Num(p.Sites[j*3+2]),Num(p.North[j]),"Plant allocation · North");
                else step(FieldTitle(j),"ceil("+Num(cumulative)+" / 2) − ceil("+Num(last)+" / 2)",Num(p.North[j]),"North share");
            }
            step("North demand",RouteText(3,x,p),Num(p.North.Sum()),"Regional split");
            step("South demand",RouteText(4,x,p),Num(p.South.Sum()),"Remainders");
        }else{
            if(a){
                var alloc=k==5?p.ANorth:p.ASouth;
                foreach(int field in new[]{3,4}){
                    int count=field==3?x[3]:x[4]+x[24];
                    string expr="floor((3 × "+Num(count)+" + 2) / 5)";
                    if(HasWeights(siteWeights[m],field))expr="PNR allocation "+Num(p.Sites[field*3]);
                    step(field==3?"A4":"Pooled A6",k==5?expr:Num(count)+" − "+expr,Num(field==3?alloc.A4:alloc.A6),field==3?"Auto":"Base + PSB");
                }
                int factor=k==5?124:142;
                step("A4 slots","ceil("+Num(alloc.A4)+" × 100 / "+factor+")",Num(Slots(alloc.A4,factor)),"Conversion");
            }
            step(a?"Slot demand":"Line demand",RouteText(k,x,p),Num(v.Need),"Engine routing");
        }
        var relevant=limits.Where(l=>inputLines[l.Three]==k||h&&(l.Three==32||l.Three==33||l.Three==34)).ToArray();
        foreach(var l in relevant){
            int line=inputLines[l.Three];
            decimal limit=l.Three==33?p.H1:l.Three==34?p.Ennore:line==14?v.Cap:p.Lines[line].capacity;
            step(l.Name,line==14&&raw[29]<0?"Assumed equal to monthly demand":l.Two<0?"Supplier limit":"2S  "+Quantity(raw[l.Two])+"    /    3S  "+Quantity(raw[l.Three]),Quantity(limit),
                l.Two<0||raw[l.Two]<0||raw[l.Three]<0?limit<0?"Unknown":ShiftLabel(line,m):ShiftLabel(line,m));
        }
        string need=Num(v.Need),cap=Quantity(v.Cap),effective=cap;
        if(h||a){
            string signed=Signed(v.Support);
            step("Regional balance",cap+" − "+need,Balance(v.Cap-v.Need),"Before IUT");
            step(p.Direction(k),"Local demand first · supplier surplus limited by unmet demand",signed,unit);
            if(a)step("Transferred engines","A4 × "+Num(Math.Abs(p.A4Flow))+" + A6 × "+Num(Math.Abs(p.A6Flow)),Num(v.Sent),p.Flow(k)>0?"Ennore · 1.42":"PNR · 1.24");
            step("Assigned load",need+" − ("+signed+")",assigned,"Production");
            effective+=" + ("+signed+")";
        }
        if(!h&&!a&&id==13)step("Assigned load",need,assigned,"Line demand");
        if(!unknown){
            step("Serviced demand","min("+need+", "+effective+")",Num(v.Cover),"Local service");
            step("Shortfall","max(0, "+need+" − ("+effective+"))",Num(v.Short),"Unmet demand");
            step("Surplus","max(0, "+effective+" − "+need+")",Num(v.Surplus),"Unused limit");
            step("Utilization",need+" / "+cap+" × 100",v.Util,"Installed limit");
            step("Coverage",Num(v.Cover)+" / "+need+" × 100",coverage,"Local demand");
            var advice=AssessLine(raw,p,k);
            if(v.Short>0)step("Capacity target",cap+" + "+Num(v.Short),Num(advice.Target),advice.Unit);
            if(advice.Other!=null){
                var other=advice.Other;
                string support=other.Support==0?"":(other.Support>0?" + ":" − ")+Num(Math.Abs(other.Support));
                step(advice.OtherShift+"S shortfall","max(0, "+need+" − ("+Num(other.Cap)+support+"))",Num(other.Short),"Alternative shift");
                if(k==4)step("North shortfall at South "+advice.OtherShift+"S","max(0, "+Num(p.North.Sum())+" − "+Num(p.Pnr)+" − "+Num(advice.OtherTransfer)+")",Num(p.NorthShort+advice.NorthImpact),"After transfer");
            }
        }
        body.Children.Add(Label("Related line views",17,Navy,true));
        var links=new WrapPanel();body.Children.Add(links);
        if(k!=14)RuleLink(links,"Overview · "+(id<6?def.Title:"line"),delegate{OpenLine(k,m);metricButtons[id<6?id:0].Focus();});
        RuleLink(links,"Breakdown",delegate{
            period.SelectedIndex=m;ChooseGroup(Array.FindIndex(groupKeys,set=>set.Contains(k)));
            breakPlant.SelectedIndex=0;focusKey=k;Navigate(2);
            Ui<Expander>("ReportRaw").IsExpanded=true;
            Viewport.UpdateLayout();if(rowButtons[k]!=null)rowButtons[k].Focus();
        });
        RuleLink(links,"What-if comparison",delegate{period.SelectedIndex=m;Navigate(1);Ui<ComboBox>("ImpactLine").SelectedIndex=k;Ui<ComboBox>("ImpactLine").Focus();});
        if(k!=14)RuleLink(links,"Heatmap",delegate{period.SelectedIndex=m;resourceBox.SelectedIndex=k;Navigate(3);if(ruleCell!=null)ruleCell.Focus();});
        ShowEvidence(raw,x,relevant);
    }
    void CorrectInput(){
        period.SelectedIndex=invalid;Navigate(1);
        int i=Array.FindIndex(inputs,b=>b.ToolTip!=null);
        if(i<0){
            var pair=limits.FirstOrDefault(l=>Txt("Notice").Text.Contains(l.Name));
            if(pair==null)return;
            i=pair.Three;
        }
        int line=inputLines[i];
        SelectEditor(0);
        inputs[i].Focus();
    }
    const string RuleVersion="FY27.5",NoReference="Source reference unavailable for this revision.";
    string loadedVersion=RuleVersion,baselineVersion=RuleVersion;
    XElement baseEvidence=new XElement("evidence"),scenarioEvidence;
    XElement ActiveEvidence {get{return scenarioEvidence??baseEvidence;}}
    int[][] scenarioValues;
    bool mappedImport;
    void ResetMonthEvidence(int month){
        if(scenarioValues==null)return;
        if(scenarioEvidence==null)scenarioEvidence=baseEvidence;
        scenarioEvidence=new XElement("evidence",
            scenarioEvidence.Elements("input").Where(e=>(int)e.Attribute("month")!=month),
            baseEvidence.Elements("input").Where(e=>(int)e.Attribute("month")==month));
        scenarioValues[month]=(int[])baseline[month].Clone();
    }
    static XElement EvidenceItem(int m,int i,string file,string reference,string parsed,int accepted){
        return new XElement("input",new XAttribute("month",m),new XAttribute("field",i),
            new XAttribute("file",Path.GetFileName(file)),new XAttribute("parsed",parsed),
            new XAttribute("accepted",accepted),reference);
    }
    XElement MergeEvidence(Func<int,int,XElement> create,Func<int,bool> updating){
        var result=new XElement("evidence");
        var prior=baseEvidence.Elements("input").ToDictionary(e=>(int)e.Attribute("month")*fields.Length+(int)e.Attribute("field"));
        for(int m=0;m<12;m++)for(int i=0;i<fields.Length;i++){
            var item=create(m,i);
            if(item==null&&prior.TryGetValue(m*fields.Length+i,out item)){
                item=new XElement(item);
                if(updating(i))item.SetAttributeValue("retained",true);
            }
            if(item!=null)result.Add(item);
        }
        if(!updating(0))result.Add(baseEvidence.Elements("ppt"));
        return result;
    }
    XElement DraftEvidence(CapacityDraft draft,int[][] rows){
        return MergeEvidence((m,i)=>{
            if(demandFields.Contains(i))return null;
            var row=draft.Rows.FirstOrDefault(r=>!r.Removed&&(r.Spec.Two==i||r.Spec.Three==i));
            if(row==null)return null;
            bool two=i==row.Spec.Two,linked=!two&&row.Linked;
            string at=(two?row.RefTwo:row.RefThree)??row.Spec.Name;
            string original=two?row.OriginalTwo:row.RawThree;
            if(linked){
                at+=" · floor(2S × 1.4) from "+row.RefTwo+" · original 2S "+row.OriginalTwo;
                original=new DraftItem{Linked=true,Two=row.OriginalTwo}.ThreeValue;
            }else at+=String.IsNullOrEmpty(original)?" · omitted":" · explicit limit";
            var item=EvidenceItem(m,i,draft.FileName,at,String.IsNullOrEmpty(original)?"blank":linked?original:two?row.OriginalTwo:row.OriginalThree,rows[m][i]);
            if(!linked&&!String.IsNullOrEmpty(original))item.SetAttributeValue("raw",original);
            return item;
        },i=>!demandFields.Contains(i));
    }
    XElement ImportEvidence(int[][] rows,string file,bool capacity,bool full){
        Func<int,bool> updating=i=>full||capacity!=demandFields.Contains(i);
        bool deck=importTrace.ContainsKey("Summary/GRANDTOTAL");
        var evidence=MergeEvidence((m,i)=>{
            if(!updating(i))return null;
            string key=deck&&demandFields.Contains(i)?deckIds[Array.IndexOf(demandFields,i)]:i.ToString();
            string at;
            if(!importTrace.TryGetValue(key+"@"+m,out at)&&!importTrace.TryGetValue(key,out at)){
                if(mappedImport||capacity&&i==29)return null;
                at=deck?"Optional row absent · zero":NoReference;
            }
            if(deck&&i==1)at+=" less H6 4V ("+importTrace["Variant/H64@"+m]+")";
            int parsed=(parsedInputs??rows)[m][i];
            var item=EvidenceItem(m,i,file,at,parsed<0?"blank":parsed.ToString(),rows[m][i]);
            string operands;
            if(!capacity&&importTrace.TryGetValue("reconcile"+i+"@"+m,out operands))
                item.SetAttributeValue("reconcile",operands);
            return item;
        },updating);
        if(deck&&!capacity)evidence.Add(importTrace.Where(t=>t.Key.StartsWith("#")).Select(t=>XElement.Parse(t.Value)));
        return evidence;
    }
    void ShowEvidence(int[] raw,int[] x,Limit[] relevant){
        var details=new StackPanel();
        ruleBody.Children.Add(new Expander{Header="Source details",Content=details,Padding=new Thickness(8),Background=Ink("White")});
        details.Children.Add(Label("Calculated with "+RuleVersion+(loadedVersion==RuleVersion?"":" · saved rule version "+(loadedVersion??"unavailable")),14,Muted));
        var entries=ActiveEvidence.Elements("input").Where(e=>(int)e.Attribute("month")==ruleMonth).ToDictionary(e=>(int)e.Attribute("field"));
        if(entries.Count==0)details.Children.Add(Label(NoReference,14,Warn));
        var contributions=routes[ruleLine];
        foreach(int i in relevant.SelectMany(l=>new[]{l.Two,l.Three}).Where(i=>i>=0).Concat(contributions).Concat(demandFields.Except(contributions))){
            bool demand=demandFields.Contains(i);
            string group=demand?DemandGroup(i):"Limit";
            if(contributions.Contains(i))group+=" → "+LineTitle(ruleLine);
            var panel=new StackPanel();
            XElement item;
            if(entries.TryGetValue(i,out item)){
                panel.Children.Add(Label((string)item.Attribute("file")+"   ·   "+item.Value,14,Navy));
                int accepted=(int)item.Attribute("accepted");
                string path="Parsed "+(string)item.Attribute("parsed")+" → accepted "+Quantity(accepted);
                if(item.Attribute("retained")!=null)path+=" · skipped or unmapped, retained from earlier import";
                int saved=scenarioValues==null?baseline[ruleMonth][i]:scenarioValues[ruleMonth][i];
                if(accepted!=saved)path+=" → saved override "+Quantity(saved);
                if(saved!=raw[i])path+=" → temporary override "+Quantity(raw[i]);
                panel.Children.Add(Label(path,14,Muted));
            }else panel.Children.Add(Label(NoReference,14,Muted));
            if(demand&&!IsActual(ruleMonth)&&growth!=0&&i!=27&&i!=28)
                panel.Children.Add(Label(Num(Math.Abs(overrides[ruleMonth,i]??raw[i]))+" × "+(growth== -100&&overrides[ruleMonth,i]<0?1:1+growth/100)+" → "+Num(x[i])+" after rounding",14,Ocean));
            details.Children.Add(new Expander{Header=Label(FieldTitle(i)+"   ·   "+Quantity(x[i])+"   /   "+group,14,Navy,true),Content=panel,Padding=new Thickness(5)});
        }
    }
}
