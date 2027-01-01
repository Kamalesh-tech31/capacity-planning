using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Xml.Linq;

// Capacity-only module adapted from AL005-Capacity-Only / Developer/src/Workspace.cs.
// Use the planner's limit registry, working revision and monthly editor.
public partial class Planner {
    bool Practice {get{return String.Equals(Path.GetFileName(scenarioCapacity??book),"Practice-Capacity.xlsx",StringComparison.OrdinalIgnoreCase)
        ||ActiveEvidence.Elements("input").Any(e=>String.Equals((string)e.Attribute("file"),"Practice-Capacity.xlsx",StringComparison.OrdinalIgnoreCase)&&!demandFields.Contains((int)e.Attribute("field")));}}
    int[][] savedCapacity;
    string CapacityPath {get{return Path.Combine(ArchiveFolder,"Settings","Capacity.xml");}}
    static int[] capacityFields {get{return Enumerable.Range(0,fields.Length).Except(demandFields).ToArray();}}
    void SaveCapacity(int[][] rows,string file,XElement evidence){
        var path=CapacityPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var data=CopyPlan(rows,true);
        var doc=new XElement("capacity",new XAttribute("name",Path.GetFileName(file)));
        foreach(var row in data){
            ValidateLimits(row);
            doc.Add(new XElement("month",String.Join(",",capacityFields.Select(i=>row[i]))));
        }
        doc.Add(new XElement("evidence",evidence.Elements("input").Where(e=>!demandFields.Contains((int)e.Attribute("field")))));
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        doc.Save(temp);
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        baseEvidence=evidence;savedCapacity=data;book=Path.GetFileName(file);
    }
    void ReadSavedCapacity(){
        if(!File.Exists(CapacityPath))return;
        var doc=XElement.Load(CapacityPath);
        var values=doc.Elements("month").Select(m=>Numbers(m.Value)).ToArray();
        if(values.Length!=12||values.Any(r=>r.Length!=capacityFields.Length||r.Any(x=>x< -1||x>9999999)))
            throw new InvalidDataException("Invalid monthly limits.");
        var data=CopyPlan(null);
        var indices=capacityFields;
        for(int m=0;m<12;m++){
            for(int i=0;i<indices.Length;i++)data[m][indices[i]]=values[m][i];
            ValidateLimits(data[m]);
        }
        baseEvidence=doc.Element("evidence")??new XElement("evidence");
        book=(string)doc.Attribute("name")??"Local capacity";
        savedCapacity=data;
    }
    void ShowStart(){
        bool start=source==null,ready=savedCapacity!=null;
        Ui<StackPanel>("Start").Visibility=start&&tab==0?Visibility.Visible:Visibility.Collapsed;
        Ui<WrapPanel>("Actions").Visibility=start?Visibility.Collapsed:Visibility.Visible;
        Ui<WrapPanel>("Foot").Visibility=start?Visibility.Collapsed:Visibility.Visible;
        Btn("Import").IsEnabled=Btn("StartDemand").IsEnabled=ready;
        if(!start)return;
        Txt("StartHint").Text=ready&&Practice?"Practice capacity is fictional. Replace it to plan production, or import demand to test.":ready?"Your capacity is ready. Import demand to open Overview.":"Import capacity first, then demand to open Overview.";
        Txt("CapacityTitle").Text=ready?"Capacity saved":"Production capacity";
        Txt("CapacityHint").Text=ready?book+"   ·   Saved on this PC":"Choose an Excel workbook or editable PowerPoint table. Review the limits and save them on this PC.";
        Btn("StartCapacity").Content=ready?"Replace capacity":"Import capacity";
        Btn("StartCapacity").Foreground=Ink(ready?Ocean:"White");
        Btn("StartCapacity").Background=Ink(ready?"#DFEDFC":Ocean);
        Ui<Border>("StartCapacityCard").BorderBrush=Ink(ready?Divider:"#8ABAE9");
        Ui<Border>("StartDemandCard").BorderBrush=Ink(ready?"#8ABAE9":Divider);
        Ui<Border>("StartDemandCard").Background=Ink(ready?"White":"#F0F4F9");
        Ui<Viewbox>("CapacityIcon").Child=ReportIcon(ready?8:3,ready?Forest:Ocean,32);
        Ui<Viewbox>("DemandIcon").Child=ReportIcon(5,ready?Ocean:Muted,32);
    }
    static decimal AnnualizedLimit(int limit){return limit*12m;}
    sealed class DraftItem {
        public string Name,Plant,Shift,Two,Three,OriginalTwo,OriginalThree;
        public bool Removed,Linked;
        public string RefTwo,RefThree,RawThree;
        public Limit Spec;
        public string ThreeValue {
            get {
                if(!Linked)return Three;
                if(!Valid(Two))return "";
                return decimal.Floor(decimal.Parse(Two,CultureInfo.InvariantCulture)*1.4m).ToString(CultureInfo.InvariantCulture);
            }
        }
        public string Problem(List<DraftItem> rows){
            if(Removed)return null;
            if(Spec==null)return "Unknown resource";
            if(rows.Count(r=>!r.Removed&&r.Spec==Spec)>1)return "Duplicate resource";
            string expected=Spec.Name.Contains("assembly")?"2S":"3S";
            if(Shift!=expected)return "Expected "+expected;
            if((Shift=="2S"||Two!="")&&!Valid(Two))return "Check 2S units";
            string b=ThreeValue;
            if((Shift=="3S"||Linked||b!="")&&!Valid(b))return "Check 3S units";
            if(Two!=""&&b!=""){
                int a=int.Parse(Two),limit=int.Parse(b);
                if(Spec.Two<0&&a!=limit)return "One BOF limit only";
                if(a>limit)return "3S below 2S";
            }
            return null;
        }
        public string Note(){
            if(Two=="0"||ThreeValue=="0")return "Zero capacity";
            if(Two!=OriginalTwo||Three!=OriginalThree)return "Edited";
            return Linked?"2S × 1.4":"Ready";
        }
        public void Apply(int[] month){
            if(Spec.Two>=0)month[Spec.Two]=Two==""?-1:int.Parse(Two);
            month[Spec.Three]=ThreeValue==""?-1:int.Parse(ThreeValue);
        }
    }
    sealed class CapacityDraft {
        public readonly List<DraftItem> Rows=new List<DraftItem>();
        public string FileName;
        public void Add(string name,string plant,string shift,string two,string three,bool linked){
            var spec=limits.SingleOrDefault(l=>ImportKey(l.Name)==ImportKey(name+" "+plant));
            string a=NormalizeUnits(two),b=NormalizeUnits(three);
            // Existing FY27 sheets contain fractional secondary 3S values, e.g. 2028.6.
            // Keep the established whole-unit limit instead of rounding up available capacity.
            decimal n;
            if(shift=="2S"&&!linked&&decimal.TryParse(b,NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&n>=0&&n<=9999999)
                b=decimal.Floor(n).ToString(CultureInfo.InvariantCulture);
            Rows.Add(new DraftItem{RawThree=three,Spec=spec,Name=name,Plant=plant,Shift=shift,Two=a,OriginalTwo=a,Three=b,OriginalThree=b,Linked=linked});
        }
        public string Error(bool first){
            var bad=Rows.FirstOrDefault(r=>r.Problem(Rows)!=null);
            if(bad!=null)return bad.Name+" / "+bad.Plant+"   ·   "+bad.Problem(Rows);
            if(!Rows.Any(r=>!r.Removed))return "Include at least one capacity row.";
            if(first){
                var missing=limits.FirstOrDefault(l=>l.Three!=29&&!Rows.Any(r=>!r.Removed&&r.Spec==l));
                if(missing!=null)return "First plan requires a limit for "+missing.Name+".";
            }
            return null;
        }
        public int[][] Merge(int[][] current){
            string problem=Error(current==null);
            if(problem!=null)throw new InvalidDataException(problem);
            var copy=CopyPlan(current);
            foreach(var month in copy){
                foreach(var item in Rows.Where(r=>!r.Removed))item.Apply(month);
                ValidateLimits(month);
            }
            return copy;
        }
    }
    static string NormalizeUnits(string raw){
        decimal v;
        if(decimal.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&v>=0&&v<=9999999&&Math.Abs(v-Math.Round(v))<0.000001m)
            return Math.Round(v).ToString("0",CultureInfo.InvariantCulture);
        return raw;
    }
    static readonly XNamespace sheetNs="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    static string GetCell(XElement cell,string[] strings){
        if(cell==null)return "";
        string kind=(string)cell.Attribute("t");
        if(kind=="inlineStr")return String.Concat(cell.Descendants(sheetNs+"t").Select(v=>v.Value)).Trim();
        string value=((string)cell.Element(sheetNs+"v")??"").Trim();
        if(kind=="s")return strings[int.Parse(value,CultureInfo.InvariantCulture)].Trim();
        if(kind!=null&&kind!="n"&&kind!="str")return "Invalid cell";
        return value;
    }
    // Reuse the editable capacity review and its resource/shift validation for slides.
    static CapacityDraft ReadCapacitySlides(string path,CapacityDraft draft){
        XNamespace a="http://schemas.openxmlformats.org/drawingml/2006/main";
        string[] required={"ENGINEAGGREGATE","PLANT","WORKINGSHIFTS","CAPACITYMONTH2S","CAPACITYMONTH3S"};
        using(var stream=File.OpenRead(path))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
            int slide=0;
            foreach(string part in OrderedParts(zip,"ppt","presentation","sldId")){
                slide++;
                int tableId=0;
                foreach(var table in XmlPart(zip,part).Descendants(a+"tbl")){
                    tableId++;
                    var rows=table.Elements(a+"tr").Select(tr=>tr.Elements(a+"tc").Select(cell=>
                        String.Concat(cell.Descendants(a+"t").Select(t=>t.Value)).Trim()).ToArray()).ToArray();
                    if(rows.Length==0)continue;
                    var header=rows[0].Select(v=>ImportKey(v).Replace("CAPCITY","CAPACITY")).ToArray();
                    if(required.Any(k=>header.Count(h=>h==k)!=1))
                        throw new InvalidDataException("Check the capacity table on slide "+slide+". Use each of the five practice headers once.");
                    var cols=required.Select(k=>Array.IndexOf(header,k)).ToArray();
                    for(int r=1;r<rows.Length;r++){
                        string loc="Slide "+slide+" · table "+tableId+" · row "+(r+1);
                        if(rows[r].Length!=header.Length)throw new InvalidDataException("Check merged cells at "+loc+".");
                        var v=cols.Select(i=>rows[r][i]).ToArray();
                        if(v.All(String.IsNullOrWhiteSpace))continue;
                        draft.Add(v[0],v[1],ImportKey(v[2]),v[3],v[4],false);
                        draft.Rows.Last().RefTwo=loc+" · column "+(cols[3]+1);
                        draft.Rows.Last().RefThree=loc+" · column "+(cols[4]+1);
                    }
                }
            }
        }
        if(draft.Rows.Count==0)throw new InvalidDataException("Use an editable PowerPoint capacity table with the five practice headers.");
        return draft;
    }
    static CapacityDraft ReadCapacityFile(string file){
        var draft=new CapacityDraft{FileName=Path.GetFileName(file)};
        if(new FileInfo(file).Length>25*1024*1024)throw new InvalidDataException("Choose a file under 25 MB.");
        string ext=Path.GetExtension(file).ToLowerInvariant();
        if(ext==".pptx"||ext==".ppt"){
            ValidatePlanFile(file);
            return WithSlides(file,path=>ReadCapacitySlides(path,draft));
        }
        if(Path.GetExtension(file).Equals(".xls",StringComparison.OrdinalIgnoreCase)){
            var locations=new Dictionary<string[],string>();
            var rows=LegacyRows(file,"CAPACITY",locations).ToArray();
            var header=rows[0].Select(h=>ImportKey(h).Replace("CAPCITY","CAPACITY")).ToArray();
            string[] keys={"ENGINEAGGREGATE","PLANT","WORKINGSHIFTS","CAPACITYMONTH2S","CAPACITYMONTH3S"};
            var indices=keys.Select(k=>Array.IndexOf(header,k)).ToArray();
            if(indices[2]<0)return null;
            if(indices.Any(i=>i<0))throw new InvalidDataException("Check the 2S and 3S capacity headers.");
            foreach(var row in rows.Skip(1)){
                var v=indices.Select(i=>row[i]).ToArray();
                if(v.All(String.IsNullOrWhiteSpace))continue;
                draft.Add(v[0],v[1],ImportKey(v[2]),v[3],v[4],false);
                draft.Rows.Last().RefTwo=locations[row]+" · column "+(indices[3]+1);
                draft.Rows.Last().RefThree=locations[row]+" · column "+(indices[4]+1);
            }
            if(draft.Rows.Count==0)throw new InvalidDataException("No capacity records found.");
            return draft;
        }
        using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
            if(zip.Entries.Count>2000||zip.Entries.Sum(x=>x.Length)>80000000)throw new InvalidDataException("Workbook too large.");
            string[] strings=zip.GetEntry("xl/sharedStrings.xml")==null?new string[0]:
                Part(zip,"sharedStrings").Elements(sheetNs+"si").Select(s=>s.Value).ToArray();
            string part=InputSheet(zip,"CAPACITY",strings);
            string worksheet=SheetName(zip,part);
            var cols=new Dictionary<string,string>();
            string[] required={"ENGINEAGGREGATE","PLANT","WORKINGSHIFTS","CAPACITYMONTH2S","CAPACITYMONTH3S"};
            foreach(var row in XmlPart(zip,part).Descendants(sheetNs+"row")){
                var cells=row.Elements(sheetNs+"c").ToDictionary(c=>new string(((string)c.Attribute("r")??"").TakeWhile(Char.IsLetter).ToArray()));
                if(cols.Count==0){
                    foreach(var kv in cells){
                        string name=ImportKey(GetCell(kv.Value,strings)).Replace("CAPCITY","CAPACITY");
                        if(required.Contains(name))cols.Add(name,kv.Key);
                    }
                    if(!cols.ContainsKey(required[0])){cols.Clear();continue;}
                    if(!cols.ContainsKey(required[2]))return null; // Earlier template without Working Shifts.
                    if(cols.Count!=required.Length)throw new InvalidDataException("Check the plant and monthly 2S / 3S headers.");
                    continue;
                }
                bool linked=false;
                Func<int,string> read=i=>{
                    XElement cell;
                    if(!cells.TryGetValue(cols[required[i]],out cell))return "";
                    var formula=cell.Element(sheetNs+"f");
                    if(formula!=null){
                        string expr=formula.Value.Replace("$","").Replace(" ","").ToUpperInvariant();
                        if(i==4&&expr==cols[required[3]]+(string)row.Attribute("r")+"*1.4"){
                            linked=true;return "";
                        }
                        if(cell.Element(sheetNs+"v")==null)return "Uncached formula";
                    }
                    return GetCell(cell,strings);
                };
                string nameValue=read(0),plant=read(1),shift=ImportKey(read(2)),two=read(3),three=read(4);
                if(String.IsNullOrEmpty(nameValue+plant+shift+two+three)&&!linked)continue;
                if(draft.Rows.Count>=200)throw new InvalidDataException("The engine template supports up to 200 draft rows.");
                draft.Add(nameValue,plant,shift,two,three,linked);
                var item=draft.Rows.Last();
                item.RefTwo=worksheet+"!"+cols[required[3]]+(string)row.Attribute("r");
                item.RefThree=worksheet+"!"+cols[required[4]]+(string)row.Attribute("r");
            }
            if(draft.Rows.Count==0)throw new InvalidDataException("No capacity records found. Check the header row.");
        }
        return draft;
    }
    static void CapacityCell(Grid grid,UIElement child,int col,int row){
        Grid.SetColumn(child,col);Grid.SetRow(child,row);grid.Children.Add(child);
    }
    Window BuildCapacityReview(CapacityDraft draft,bool first){
        var dialog=new Window{Title="Review capacity updates",FontFamily=FontFamily,FontSize=15,
            Width=Math.Min(1240,SystemParameters.WorkArea.Width),Height=Math.Min(958,SystemParameters.WorkArea.Height),
            MinWidth=320,MinHeight=440,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#F4F7FA")};
        dialog.Resources.MergedDictionaries.Add(root.Resources);
        var body=new DockPanel{Background=dialog.Background};dialog.Content=body;
        var header=new DockPanel();
        header.Children.Add(Mark(ReportIcon(3,"#A9D6FF",26),"Review capacity",23,"White"));
        var file=Label(draft.FileName,14,"#D4E6F9",true);
        file.TextAlignment=TextAlignment.Right;file.TextTrimming=TextTrimming.CharacterEllipsis;file.TextWrapping=TextWrapping.NoWrap;
        header.Children.Add(file);
        var banner=new Border{Child=header,Background=Ink("#08284B"),Padding=new Thickness(20,14,20,14)};
        DockPanel.SetDock(banner,Dock.Top);body.Children.Add(banner);
        var footer=new StackPanel{Margin=new Thickness(18,10,18,12)};
        DockPanel.SetDock(footer,Dock.Bottom);body.Children.Add(footer);
        var message=Label("",14,Dark,true);footer.Children.Add(message);
        var actions=new WrapPanel{Margin=new Thickness(0,8,0,0)};footer.Children.Add(actions);
        var apply=new Button{Name="ApplyCapacity",Content="Apply capacity",Foreground=Ink("White"),Background=Ink(Ocean)};
        actions.Children.Add(apply);
        actions.Children.Add(new Button{Content="Cancel",IsCancel=true,Background=Ink("#DEEBFA"),Margin=new Thickness(8,0,0,0)});
        var main=new StackPanel{Margin=new Thickness(18,14,18,0)};
        var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=main};
        body.Children.Add(scroll);
        main.Children.Add(Label("Edit monthly limits before applying them to all 12 months. Skipped rows keep their current values.",15,Navy,true));
        var filters=new WrapPanel{Margin=new Thickness(0,12,0,4)};
        main.Children.Add(filters);
        var search=new TextBox{Name="FindResource",Height=44,Padding=new Thickness(10,0,10,0),VerticalContentAlignment=VerticalAlignment.Center};
        Field(filters,"Search resources",search,235);
        var plant=Choice(filters,"Plant",170,new[]{"All plants"}.Concat(draft.Rows.Select(r=>r.Plant).Distinct()).ToArray(),0);
        var counts=Label("",14,Ocean,true);counts.Margin=new Thickness(10,16,0,0);filters.Children.Add(counts);
        var grid=new Grid{MinWidth=990};
        int[] widths={205,98,58,102,102,93,93,146,90};
        for(int i=0;i<widths.Length;i++)grid.ColumnDefinitions.Add(new ColumnDefinition{Width=i==0?new GridLength(1,GridUnitType.Star):new GridLength(widths[i])});
        var frame=new Border{Child=grid,Background=Ink("White"),BorderBrush=Ink(Divider),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8)};
        var table=new ScrollViewer{Content=frame,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        main.Children.Add(table);
        EnableScrolling(scroll,table);
        var help=Label("A dash means no limit was supplied. Linked 3S cells use the workbook’s 2S × 1.4 formula. Annual totals use the 12 whole monthly limits.",13,Muted);
        help.Margin=new Thickness(0,8,0,8);main.Children.Add(help);
        grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(38)});
        var stripe=new Border{Background=Ink("#E2EFFF")};Grid.SetColumnSpan(stripe,9);CapacityCell(grid,stripe,0,0);
        string[] headers={"Resource","Plant","Shift","2S / month","3S / month","2S / year","3S / year","Status","Update"};
        for(int c=0;c<headers.Length;c++){
            var title=Label(headers[c],13,Navy,true);title.Margin=new Thickness(9,0,4,0);
            CapacityCell(grid,title,c,0);
        }
        var refreshers=new List<Action>();
        Action refresh=delegate{
            foreach(var draw in refreshers)draw();
            string error=draft.Error(first);
            int count=draft.Rows.Count(r=>!r.Removed);
            apply.IsEnabled=error==null;
            counts.Text=count+" of "+draft.Rows.Count+" rows selected";
            message.Foreground=Ink(error==null?Ocean:Warn);
            message.Text=error??(source==null?"Save limits on this PC, then import demand.":"Demand stays unchanged. Apply creates a working revision, then opens What-if Analysis.");
        };
        foreach(var row in draft.Rows){
            int n=grid.RowDefinitions.Count;
            var definition=new RowDefinition();grid.RowDefinitions.Add(definition);
            int firstCell=grid.Children.Count;
            var bg=new Border();Grid.SetColumnSpan(bg,9);CapacityCell(grid,bg,0,n);
            Func<string,int,TextBlock> cell=(value,col)=>{
                var label=Label(value,13,col==2?Muted:Navy,col==0);
                label.Margin=new Thickness(9,4,4,4);CapacityCell(grid,label,col,n);return label;
            };
            cell(row.Name,0);cell(row.Plant,1);cell(row.Shift,2);
            Func<int,string,TextBox> input=(col,value)=>{
                var edit=new TextBox{Text=value,MinHeight=30,Padding=new Thickness(6,0,6,0),FontSize=14,Name="Units"+n+"Col"+col,
                    Margin=new Thickness(4),TextAlignment=TextAlignment.Right,VerticalContentAlignment=VerticalAlignment.Center};
                AutomationProperties.SetName(edit,row.Name+" "+row.Plant+(col==3?" 2S":" 3S")+" monthly units");
                edit.GotKeyboardFocus+=delegate{edit.SelectAll();};
                edit.TextChanged+=delegate{if(col==3)row.Two=edit.Text.Trim();else row.Three=edit.Text.Trim();refresh();};
                CapacityCell(grid,edit,col,n);return edit;
            };
            TextBox a=null,b=null;TextBlock third=null;
            if(row.Two!=""||row.Shift=="2S"||row.Linked)a=input(3,row.Two);else cell("—",3);
            if(row.Linked)third=cell("",4);
            else if(row.Three!=""||row.Shift=="3S")b=input(4,row.Three);else cell("—",4);
            var year2=cell("",5);var year3=cell("",6);var status=cell("",7);
            var remove=new Button{Name="Skip"+n,Padding=new Thickness(4),Margin=new Thickness(4),MinHeight=30,FontSize=13,Foreground=Ink(Ocean),Background=Ink("#E2EFFF")};
            remove.Click+=delegate{row.Removed=!row.Removed;refresh();};
            AutomationProperties.SetName(remove,"Skip or restore "+row.Name+" "+row.Plant);
            CapacityCell(grid,remove,8,n);
            int lastCell=grid.Children.Count;
            refreshers.Add(delegate{
                bool show=(plant.SelectedIndex==0||row.Plant==(string)plant.SelectedItem)&&
                    (row.Name+" "+row.Plant).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0;
                definition.Height=show?GridLength.Auto:new GridLength(0);
                for(int i=firstCell;i<lastCell;i++)grid.Children[i].Visibility=show?Visibility.Visible:Visibility.Collapsed;
                string problem=row.Problem(draft.Rows);
                bool ok=!row.Removed&&problem==null;
                if(a!=null)a.IsEnabled=show&&!row.Removed;
                if(b!=null)b.IsEnabled=show&&!row.Removed;
                remove.IsEnabled=show;remove.Content=row.Removed?"Undo":"Skip";
                if(third!=null)third.Text=ok?Num(int.Parse(row.ThreeValue)):"—";
                year2.Text=ok&&row.Two!=""?Num(AnnualizedLimit(int.Parse(row.Two))):"—";
                year3.Text=ok&&row.ThreeValue!=""?Num(AnnualizedLimit(int.Parse(row.ThreeValue))):"—";
                status.Text=row.Removed?"Skipped":problem??row.Note();
                status.Foreground=Ink(row.Removed?Muted:problem!=null?Scarlet:row.Note()=="Edited"?Ocean:Forest);
                bg.Background=Ink(row.Removed?"#E9EFF5":problem!=null?"#FFF0F2":n%2==1?"#F5F9FF":"White");
            });
        }
        search.TextChanged+=delegate{refresh();};plant.SelectionChanged+=delegate{refresh();};
        apply.Click+=delegate{if(draft.Error(first)==null)dialog.DialogResult=true;};
        refresh();return dialog;
    }
    void ApplyCapacityDraft(CapacityDraft draft,int[][] current,string path){
        var rows=draft.Merge(current);
        SaveCapacity(rows,path,DraftEvidence(draft,rows));scenarioHistory=false;
        if(source==null){Notice("");Record("Capacity import",draft.FileName,false);Navigate(0);Btn("StartDemand").Focus();return;}
        var prefs=basePriority;
        var schedule=baseShifts;
        decimal percent=baseGrowth;
        string changes=Difference(rows,schedule,percent,prefs,baseSites,baseOverrides);
        SetPriorities(prefs);
        var retained=baseSites;var amounts=baseOverrides;
        Activate(rows,demandName);
        baseSites=retained;siteWeights=(int[][])retained.Clone();baseOverrides=amounts;overrides=(decimal?[,])amounts.Clone();
        baseShifts=schedule;shifts=(int[])schedule.Clone();baseGrowth=percent;SetGrowth(percent);
        var included=draft.Rows.Where(r=>!r.Removed).ToArray();
        var focus=included.FirstOrDefault(r=>r.OriginalTwo!=r.Two||r.OriginalThree!=r.Three)??included[0];
        int key=inputLines[focus.Spec.Three];
        resourceBox.SelectedIndex=key==14?11:key;
        ShowMonth();
        bool saved=Record("Capacity update",draft.FileName+" · Capacity · "+included.Length+" applied, "+(draft.Rows.Count-included.Length)+" skipped",true,changes);
        SelectEditor(0);
        Navigate(1);Ui<ComboBox>("ImpactLine").SelectedIndex=key;
        if(saved)Notice("");else Notice("Capacity was saved. The revision log could not be updated.");
    }
}
