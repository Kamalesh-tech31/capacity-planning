using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;

// Optional monthly XLSX mapping. The standard demand and capacity readers remain separate.
public partial class Planner {
    sealed class MappedSheet {
        public string Name;
        public Dictionary<string,string> Cells=new Dictionary<string,string>();
        public string Get(string address){
            string value;
            if(!Cells.TryGetValue(address,out value)||String.IsNullOrWhiteSpace(value))
                throw new InvalidDataException(Name+" · missing value or uncached formula at "+address);
            return value.Trim();
        }
    }
    static MappedSheet[] ReadMappingSheets(string file){
        using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
            XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var strings=zip.GetEntry("xl/sharedStrings.xml")==null?new string[0]:Part(zip,"sharedStrings").Elements(ns+"si").Select(e=>e.Value).ToArray();
            var names=Part(zip,"workbook").Descendants(ns+"sheet").Select(e=>(string)e.Attribute("name")).ToArray();
            var parts=OrderedParts(zip,"xl","workbook","sheet");
            var sheets=new List<MappedSheet>();
            for(int i=0;i<parts.Length;i++){
                var sheet=new MappedSheet{Name=names[i]};
                foreach(var c in XmlPart(zip,parts[i]).Descendants(ns+"c")){
                    string key=(string)c.Attribute("r"),v=(string)c.Element(ns+"v"),t=(string)c.Attribute("t");
                    if(t=="inlineStr")v=(string)c.Element(ns+"is");
                    if(t=="e"||t=="b"||String.IsNullOrWhiteSpace(v))continue;
                    if(t=="s")v=strings[int.Parse(v)];
                    if(sheet.Cells.ContainsKey(key))throw new InvalidDataException("Duplicate Excel cell "+key);
                    sheet.Cells.Add(key,v);
                }
                if(sheet.Cells.Count>0)sheets.Add(sheet);
            }
            if(sheets.Count==0)throw new InvalidDataException("No worksheets with usable values.");
            return sheets.ToArray();
        }
    }
    static string OffsetCell(string address,bool across,int offset){
        var cell=address.Trim().ToUpperInvariant();
        string letters=new string(cell.TakeWhile(c=>c>='A'&&c<='Z').ToArray());
        int row;
        if(letters.Length<1||letters.Length>3||!int.TryParse(cell.Substring(letters.Length),NumberStyles.None,CultureInfo.InvariantCulture,out row)||row<1||row>1048576)
            throw new InvalidDataException("Enter an Excel cell address such as D2.");
        int col=letters.Aggregate(0,(n,c)=>26*n+c-'A'+1);
        if(across)col+=offset;else row+=offset;
        if(col>16384||row>1048576)throw new InvalidDataException("Range outside worksheet.");
        string result="";
        while(col>0){col--;result=(char)('A'+col%26)+result;col/=26;}
        return result+row;
    }
    static int[][] MapMonthly(MappedSheet sheet,int[][] original,bool across,string header,Dictionary<int,string> map){
        if(map.Count==0)throw new InvalidDataException("Add at least one field.");
        var used=new HashSet<string>();
        var result=CopyPlan(original);
        for(int m=0;m<12;m++){
            string key=OffsetCell(header,across,m),text=sheet.Get(key);
            var expected=new DateTime(2026,4,1).AddMonths(m);
            double serial;
            bool date=double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out serial)&&serial>=expected.ToOADate()&&serial<expected.AddMonths(1).ToOADate();
            if(!date&&MonthIndex(text)!=m&&text!=MonthKey(m)&&text!=months[m]&&text!=expected.ToString("MMMyy",CultureInfo.InvariantCulture).Insert(3,"'"))
                throw new InvalidDataException("Expected "+months[m]+" at "+key+". Check worksheet, direction and period range.");
            used.Add(key);
        }
        foreach(var pair in map)for(int m=0;m<12;m++){
            var address=OffsetCell(pair.Value,across,m);
            if(!used.Add(address))throw new InvalidDataException("Overlapping mapped cells at "+address);
            int i=pair.Key;
            result[m][i]=Units(sheet.Get(address),address+" · "+FieldTitle(i),!demandFields.Contains(i));
        }
        foreach(var row in result)ValidateLimits(row);
        return result;
    }
    void CaptureMapping(MappedSheet sheet,bool across,Dictionary<int,string> map){
        foreach(var pair in map)for(int m=0;m<12;m++){
            string address=OffsetCell(pair.Value,across,m);
            importTrace[pair.Key+"@"+m]="Mapped · "+sheet.Name+"!"+address+" · raw "+sheet.Get(address);
        }
    }
    int[][] MapFields(MappedSheet[] sheets,int[][] current,bool capacity,out string note){
        var win=new Window{Title="Map monthly fields",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=Math.Min(920,SystemParameters.WorkArea.Width),Height=Math.Min(720,SystemParameters.WorkArea.Height),FontFamily=FontFamily,FontSize=16};
        var rootPanel=new DockPanel{Margin=new Thickness(20)};win.Content=rootPanel;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);rootPanel.Children.Add(top);
        top.Children.Add(Label(capacity?"Map line and machining limits":"Map engine demand",22,Dark,true));
        top.Children.Add(Label("Choose the first month header and the first quantity for each field. For MPB, map all core fields. Missing optional splits start at zero. Each range spans April 2026 to March 2027.",15,Muted));
        var options=new WrapPanel{Margin=new Thickness(0,16,0,8)};top.Children.Add(options);
        var sheet=Choice(options,"Worksheet",210,sheets.Select(s=>s.Name).ToArray(),0);
        var way=Choice(options,"Months run",160,new[]{"Across columns","Down rows"},0);
        var header=new TextBox{Height=44,Padding=new Thickness(8),Text="D2"};Field(options,"April header cell",header,136);
        var sourceInfo=Label("",14,Ocean,true);top.Children.Add(sourceInfo);
        var end=new StackPanel();DockPanel.SetDock(end,Dock.Bottom);rootPanel.Children.Add(end);
        var error=Label("",14,Warn);end.Children.Add(error);
        var actions=new WrapPanel{Margin=new Thickness(0,12,0,0)};end.Children.Add(actions);
        var rows=new StackPanel();var scroll=EnableScrolling(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        rootPanel.Children.Add(scroll);
        int[] keys=Enumerable.Range(0,fields.Length).Where(i=>capacity!=demandFields.Contains(i)).ToArray();
        var entries=new List<Tuple<ComboBox,TextBox>>();
        Action add=()=>{
            var line=new WrapPanel{Margin=new Thickness(0,8,0,0)};
            var field=Choice(line,"Destination field",260,keys.Select(FieldTitle).ToArray(),-1);
            var address=new TextBox{Height=44,Padding=new Thickness(8)};Field(line,"April value cell",address,130);
            var preview=Label("",14,Muted);preview.Width=185;
            address.TextChanged+=delegate{
                try{
                    var first=OffsetCell(address.Text,way.SelectedIndex==0,0);var last=OffsetCell(address.Text,way.SelectedIndex==0,11);
                    var page=sheets[sheet.SelectedIndex];preview.Text=first+" … "+last+"   /   "+page.Get(first)+" → "+page.Get(last);
                }catch(Exception){preview.Text="Check the range";}
            };
            line.Children.Add(preview);
            var item=Tuple.Create(field,address);entries.Add(item);
            var remove=new Button{Content="Remove",Padding=new Thickness(10,5,10,5),MinHeight=44};
            remove.Click+=delegate{entries.Remove(item);rows.Children.Remove(line);};
            line.Children.Add(remove);rows.Children.Add(line);
        };
        Action clear=()=>{
            entries.Clear();rows.Children.Clear();error.Text="";
            var cells=sheets[sheet.SelectedIndex].Cells;
            sourceInfo.Text=cells.Keys.Select(k=>new string(k.TakeWhile(Char.IsLetter).ToArray())).Distinct().Count()+" columns   ·   "+
                cells.Keys.Select(k=>new string(k.SkipWhile(Char.IsLetter).ToArray())).Distinct().Count()+" rows with data   ·   "+cells.Count+" populated cells";
            add();
        };
        sheet.SelectionChanged+=delegate{clear();};way.SelectionChanged+=delegate{clear();};clear();
        var next=new Button{Content="Validate & preview",Background=Ink(Ocean),Foreground=Ink("White")};
        var plus=new Button{Content="Add field"};plus.Click+=delegate{add();scroll.ScrollToEnd();};
        var reset=new Button{Content="Reset mapping"};reset.Click+=delegate{header.Text="D2";sheet.SelectedIndex=way.SelectedIndex=0;clear();};
        foreach(var b in new[]{next,plus,reset,new Button{Content="Cancel",IsCancel=true}}){
            b.Padding=new Thickness(12,6,12,6);b.MinHeight=44;b.Margin=new Thickness(0,0,8,0);actions.Children.Add(b);
        }
        string resultNote="";int[][] data=null;
        next.Click+=delegate{
            try{
                var map=new Dictionary<int,string>();
                foreach(var pair in entries){
                    int index=pair.Item1.SelectedIndex;
                    if(index<0)throw new InvalidDataException("Select a destination for each added field.");
                    int target=keys[index];
                    if(map.ContainsKey(target))throw new InvalidDataException("Duplicate field "+FieldTitle(target));
                    map[target]=pair.Item2.Text;
                }
                data=MapMonthly(sheets[sheet.SelectedIndex],current,way.SelectedIndex==0,header.Text,map);
                CaptureMapping(sheets[sheet.SelectedIndex],way.SelectedIndex==0,map);
                resultNote=sheet.SelectedItem+" · "+String.Join(", ",map.Select(p=>FieldTitle(p.Key)+" from "+p.Value))+(pendingKind!=null&&!capacity&&ActualMonths(pendingKind)>0?". Unmapped optional splits start at zero.":". All other fields retained.");
                win.DialogResult=true;
            }catch(Exception e){error.Text=e.Message;}
        };
        bool ok=win.ShowDialog()==true;note=resultNote;return ok?data:null;
    }
}
