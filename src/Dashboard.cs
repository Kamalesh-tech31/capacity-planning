using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Markup;

public partial class Planner {
    const string Dark="#132F3C",Muted="#4D6570",Green="#006D64",Warn="#A33411",Pale="#E1F3EF";
    readonly Grid root;
    ScrollViewer Viewport {get{return Ui<ScrollViewer>("Viewport");}}
    T Ui<T>(string name) where T:FrameworkElement {return (T)root.FindName(name);}
    Button Btn(string name){return Ui<Button>(name);}
    TextBlock Txt(string name){return Ui<TextBlock>(name);}
    static readonly string DefaultBook=Path.Combine(Path.GetDirectoryName(typeof(Planner).Assembly.Location),"Volume inputs.xlsx");
    string book=DefaultBook;
    bool busy,dirty,compact;
#if DEMO
    readonly bool startedInDemo=true;
#else
    readonly bool startedInDemo=false;
#endif
    int tab;
    public Planner(){
        Title="Engine planner"; Width=Math.Min(1360,SystemParameters.WorkArea.Width);Height=Math.Min(920,SystemParameters.WorkArea.Height);
        MinWidth=320;MinHeight=340;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        FontFamily=new FontFamily("Segoe UI");FontSize=16;UseLayoutRounding=true;
        using(var stream=typeof(Planner).Assembly.GetManifestResourceStream("Dashboard.xaml"))
            root=(Grid)XamlReader.Load(stream);
        Content=root;
        period=Ui<ComboBox>("Period");third=Ui<CheckBox>("Shift");
        period.ItemsSource=months;period.SelectedIndex=11;
        Ui<Border>("Report").Child=results;
        BuildInputs();InitOrders();
        var line=Ui<ComboBox>("Line");line.ItemsSource=resources;line.SelectedIndex=3;
        line.SelectionChanged+=delegate{Draw();};
        Ui<CheckBox>("Filter").Click+=delegate{Draw();};
        period.SelectionChanged+=delegate{if(source!=null)ShowMonth();};
        third.Click+=delegate{RefreshView();};
        Btn("Import").Click+=delegate{Pick();};
        Btn("Sample").Click+=delegate{ImportFile(SamplePath);};
        Btn("Restore").Click+=delegate{
            if(startedInDemo){
                if(!dirty||MessageBox.Show(this,"Discard temporary edits?","Reset demo",MessageBoxButton.OKCancel)==MessageBoxResult.OK){book="Demo capacities";demandName="Demo demand";Activate(null,book);}
            }else ImportFile(DefaultBook,false,true);
        };
        Btn("Reset").Click+=delegate{Reset(period.SelectedIndex);ShowMonth();};
        BuildNavigation();


        PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.Key==Key.O && Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;Pick();}
        };
        AllowDrop=true;
        PreviewDragOver+=delegate(object sender,DragEventArgs e){
            e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
        };
        PreviewDrop+=delegate(object sender,DragEventArgs e){
            e.Handled=true;var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(paths!=null && paths.Length==1)ImportFile(paths[0]);else Notice("Drop one file at a time.");
        };
        try{
#if DEMO
            book="Demo capacities";
            source=Enumerable.Range(0,12).Select(i=>new[]{1800+i*160,2100+i*260,850+i*170,300+i*60,650+i*110,90+i*3,240+i*25,440+i*32,3200,2300,1800,1200,900,1500,5500,3000,4200+i*240,350+i*60,6500,7200,800,950,3000,1100,0,0,0,0,0,-1,2100,2800,4480,3220,2520,1680,1260,10080,1330,-1,-1,-1,-1,-1,0}).ToArray();
#else
            source=ReadBook(book);
#endif
            Activate(null,Path.GetFileName(book));
        }
        catch(Exception e){Navigate(0);Notice("Import a capacity worksheet or a full FY 2026–27 workbook to begin. "+e.Message);}
    }
    void BuildInputs(){
        var panel=Ui<UniformGrid>("Fields");
        string[] sections={"Auto demand","PSB source demand","LCV and MHCV demand","H assembly","A assembly","PSB assembly","Machining · 3 shifts","Machining · 2 shifts","LCV assembly","BOF supply","Reference only"};
        int[][] groups={new[]{0,1,2,3,4},new[]{5,6,7,24,25,44},new[]{16,17,26},new[]{8,32,9,33,10,34},new[]{11,35,12,36},new[]{30,31},new[]{13,14,15,18,20},new[]{39,40,41,42,43},new[]{19,37,21,38},new[]{22,23,29},new[]{27,28}};
        for(int k=0;k<groups.Length;k++){
            var box=new StackPanel{Margin=new Thickness(6,0,14,10)};panel.Children.Add(box);Section(box,sections[k]);
            foreach(int index in groups[k]){
                int i=index;
                var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
                var input=inputs[i]=new TextBox{Width=98,Height=44,Padding=new Thickness(8,0,8,0),VerticalContentAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Right};
                AutomationProperties.SetName(input,sections[k]+" "+FieldTitle(i));
                input.TextChanged+=delegate{if(!loading){dirty=true;edits[period.SelectedIndex][i]=input.Text;RefreshView();}};
                DockPanel.SetDock(input,Dock.Right);row.Children.Add(input);row.Children.Add(Label(FieldTitle(i),15,Dark));box.Children.Add(row);
            }
        }
    }
    void Navigate(int n){
        tab=n;SwitchPage();
        period.IsEnabled=third.IsEnabled=Btn("Sample").IsEnabled=source!=null;
        Btn("Restore").Visibility=sample==null?Visibility.Collapsed:Visibility.Visible;
        Viewport.ScrollToTop();
        Draw();
    }
    void Notice(string message){
        var t=Txt("Notice");t.Text=message;t.Visibility=String.IsNullOrEmpty(message)?Visibility.Collapsed:Visibility.Visible;
    }
    void Pick(){
        if(busy)return;
        var dialog=new Microsoft.Win32.OpenFileDialog{Title="Choose demand or capacity",Filter="Demand or capacity|*.pptx;*.xls;*.xlsx|Demand (PowerPoint or Excel)|*.pptx;*.xls|Capacity sheet (Excel)|*.xls;*.xlsx|Full legacy workbook|*.xlsx"};
        if(dialog.ShowDialog(this)==true)ImportFile(dialog.FileName,dialog.FilterIndex==3,dialog.FilterIndex==4);
    }
    void Activate(int[][] demand,string file){
        sample=demand;dirty=false;third.IsChecked=true;
        if(file=="Demo capacities")inputNote="Fictional demand and capacity.";
        Ui<CheckBox>("Filter").IsChecked=false;
        for(int m=0;m<12;m++)Reset(m);
        Txt("Source").Text=(sample==null?file:(file=="Sample-Demand.xls"?"TEST DATA   ":"Demand   ")+file+"     /     Capacity   "+Path.GetFileName(book));
        if(file=="Demo capacities")Txt("Source").Text="DEMO   Fictional demand and capacity";
        Txt("InputNote").Text=inputNote;
        ShowMonth();Navigate(0);
    }
    string demandName="Startup demand";
    string inputNote="Combined A6, P15 and ZD30 in base fields. Import the PPTX to see source splits and SPD.";
    async void ImportFile(string path,bool capacity=false,bool full=false){
        if(busy)return;
        if(new Uri(path).IsUnc){Notice("Choose a file on this computer.");return;}
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(ext!=".xls"&&ext!=".xlsx"&&ext!=".pptx"){Notice("Choose PPTX, XLS or XLSX.");return;}
        if(ext==".xlsx"&&!full)capacity=true;
        if(ext==".xls"&&!capacity&&path!=SamplePath){
            var choice=MessageBox.Show(this,"Use this XLS for capacity? Choose No for demand.","Excel input",MessageBoxButton.YesNoCancel);
            if(choice==MessageBoxResult.Cancel)return;
            capacity=choice==MessageBoxResult.Yes;
        }
        if(!capacity&&!full&&source==null){Notice("First import a Capacity worksheet or a full workbook.");return;}
        if(dirty&&MessageBox.Show(this,"Replace temporary edits on the imported side?","Review import",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
        busy=true;root.IsEnabled=false;Notice("Reading "+Path.GetFileName(path)+"…");
        try{
            if(invalid>=0&&!full)throw new InvalidDataException("Correct temporary edits in "+months[invalid]+" first.");
            var current=source==null?null:edits.Select(ParseRow).ToArray();
            var rows=await Task.Run(()=>{
                if(full)return ReadBook(path);
                if(capacity){
                    var copy=CopyPlan(current);
                    ReadCapacity(path,copy);return copy;
                }
                return ext==".pptx"?ReadSlides(path,current):ReadDemand(path,current);
            });
            string note=full?"Legacy workbook. A6, P15 and ZD30 already contain combined volumes. Leave additional source fields at zero.":
                capacity?(current==null?"Capacity only. Import demand next.":"Capacity sheet only. Current demand retained."):
                ext==".pptx"?"All source totals reconciled. PSB P15 and all ZD30 sources route to LCV. PSB A6 routes to Auto.":
                "Demand sheet. Missing optional source columns start at zero. Check combined quantities before applying.";
            if(!Review(rows,Path.GetFileName(path),note)){Notice("Import cancelled. Current plan unchanged.");return;}
            if(!capacity||current==null)inputNote=note;
            if(capacity||full)book=path;
            if(full||source==null)source=rows;
            demandName=capacity?(current==null?"No demand loaded":demandName):Path.GetFileName(path);
            Activate(full?null:rows,demandName);
        }catch(Exception e){
            Notice("Import failed. "+e.Message);
            Viewport.ScrollToTop();
        }finally{busy=false;root.IsEnabled=true;}
    }
    static bool Valid(string text){
        int v;return int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out v)&&v<=9999999;
    }
    int invalid=-1;
    void RefreshView(){
        if(source==null)return;
        invalid=-1;
        for(int i=0;i<inputs.Length;i++){
            bool ok=Valid(inputs[i].Text)||(!demandFields.Contains(i)&&String.IsNullOrWhiteSpace(inputs[i].Text));
            inputs[i].Background=Ink(ok?"White":"#FFE3D9");
            inputs[i].ToolTip=ok?null:"Use whole units from 0 to 9,999,999.";
        }
        Notice("");
        for(int m=0;m<12;m++)try{ParseRow(edits[m]);}catch(InvalidDataException ex){
            invalid=m;Notice("Check "+months[m]+" in Edit inputs. "+ex.Message);break;
        }
        Calculate();
        Ui<StackPanel>("Summary").Visibility=tab==0&&invalid<0?Visibility.Visible:Visibility.Collapsed;
        SwitchPage();Draw();
    }
}

