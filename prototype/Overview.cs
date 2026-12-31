using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

public partial class Planner {
    // Synthetic orders only. The selected line's shift changes, all peers stay at 2S.
    static int[] ExampleRow(int m){
        int factor=new[]{78,84,91,97,87,102,107,93,112,116,104,121}[m];
        int[] row={2300,3600,1700,720,860,320,610,930,
            3200,2560,1570,820,530,1550,5400,2150,5300,710,6800,5100,920,690,2700,760,
            190,420,75,0,0,300,1630,2100,4400,3310,2080,1120,740,6900,940,
            1120,4050,1650,4900,650,44};
        return Scaled(row,factor-100);
    }
    static object Series(int key,int shift,int growth){
        var schedule=Schedule(2);
        var year=new PointValue[12];
        for(int m=0;m<12;m++){
            var row=ExampleRow(m);
            if(key<14&&!FixedLimit(row,key))schedule[Slot(key,m)]=shift;
            var x=Scaled(row,growth);
            var plan=new MonthPlan(x,true,new Orders(),schedule,m);
            decimal demand=key==14?x[5]:plan.Lines[key].demand+plan.Support(key);
            decimal cap=key==14?x[29]:plan.Lines[key].capacity;
            year[m]=Service(demand,demand,cap,Math.Abs(plan.Flow(key)),plan.Support(key));
            year[m].Flow=plan.Flow(key);
        }
        return year.Concat(new[]{PointValue.Sum(year)}).Select(v=>new {
            demand=v.Need,capacity=v.Cap,served=v.Cover,shortfall=v.Short,surplus=v.Surplus,
            support=v.Support,flow=v.Flow,transfers=v.Sent,utilization=v.Util,
            coverage=CoverageText(v),target=v.Cap+v.Short
        }).ToArray();
    }
    public static string PreviewJson(){
        var rates=new[]{-10,0,10,20};
        var data=new { months, rates, groups=options, lines=Enumerable.Range(0,15).Select(k=>new {
            title=LineTitle(k),fixedLimit=FixedLimit(ExampleRow(0),k),unit=k==5||k==6?"A6-equivalent slots":"engines",
            scenarios=rates.Select(g=>new[]{Series(k,2,g),Series(k,3,g)}).ToArray()
        }).ToArray()};
        return new JavaScriptSerializer().Serialize(data);
    }
}

class OverviewPreview {
    [STAThread] static int Main(string[] args){
        try{
            var app=new Application();
            var screen=SystemParameters.WorkArea;
            var window=new Window{Title="Engine Planner  /  Overview preview",Width=Math.Min(1340,screen.Width),
                Height=Math.Min(920,screen.Height),MinWidth=380,MinHeight=460,WindowStartupLocation=WindowStartupLocation.CenterScreen};
            var view=new WebView2();
            var profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EnginePlannerOverviewPreview");
            view.CreationProperties=new CoreWebView2CreationProperties{UserDataFolder=profile};
            window.Content=view;
            window.Closed+=delegate{view.Dispose();};
            window.Loaded+=async delegate{
                try{
                    await view.EnsureCoreWebView2Async();
                    var core=view.CoreWebView2;
                    core.Settings.AreDevToolsEnabled=false;
                    core.Settings.AreDefaultContextMenusEnabled=false;
                    core.Settings.IsWebMessageEnabled=false;
                    core.Settings.AreHostObjectsAllowed=false;
                    var errors=new System.Collections.Generic.List<string>();
                    if(args.Contains("--check")){
                        foreach(var name in new[]{"Runtime.exceptionThrown","Log.entryAdded","Network.requestWillBeSent"})
                            core.GetDevToolsProtocolEventReceiver(name).DevToolsProtocolEventReceived+=(sender,ev)=>{
                                var message=ev.ParameterObjectAsJson;
                                if(name=="Runtime.exceptionThrown"||message.Contains("\"level\":\"error\"")||
                                    (name=="Network.requestWillBeSent"&&message.Contains("\"url\":\"http")))
                                    errors.Add(message.Substring(0,Math.Min(message.Length,300)));
                            };
                        foreach(var domain in new[]{"Runtime","Log","Network"})await core.CallDevToolsProtocolMethodAsync(domain+".enable","{}");
                    }
                    core.NewWindowRequested+=(s,e)=>e.Handled=true;
                    // NavigateToString uses a runtime-generated URI. Only allow our first document.
                    bool initial=true;
                    core.NavigationStarting+=(s,e)=>{e.Cancel=!initial;initial=false;};
                    core.NavigationCompleted+=async (s,e)=>{
                        try{
                            if(!e.IsSuccess||await core.ExecuteScriptAsync("document.body.dataset.ready")!="\"yes\"")
                                throw new Exception("The offline overview could not render. "+e.WebErrorStatus);
                            if(args.Contains("--check")){
                                if(await core.ExecuteScriptAsync("checkOverview()")!="true")throw new Exception("Overview check failed.");
                                await System.Threading.Tasks.Task.Delay(500);
                                using(var file=File.Create("overview-preview.png"))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
                                if(args.Contains("--gallery"))await CaptureGallery(core);
                                if(errors.Count>0)throw new Exception(String.Join(Environment.NewLine,errors));
                                app.Shutdown(0);
                            }
                        }catch(Exception ex){Fail(app,args,ex);}
                    };
                    using(var reader=new StreamReader(typeof(OverviewPreview).Assembly.GetManifestResourceStream("Overview.html")))
                    {
                        var html=reader.ReadToEnd().Replace("/*PLAN*/",Planner.PreviewJson());
                        if(args.Contains("--check"))File.WriteAllText("Capacity-Studio.html",html);
                        core.NavigateToString(html);
                    }
                }catch(Exception ex){Fail(app,args,ex);}
            };
            return app.Run(window);
        }catch(Exception ex){Fail(null,args,ex);return 1;}
    }
    static async System.Threading.Tasks.Task CaptureGallery(CoreWebView2 core){
        var json=new JavaScriptSerializer{MaxJsonLength=16000000};
        foreach(int width in new[]{1440,1280,1024,768,390,320}){
            await core.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride",
                json.Serialize(new{width,height=width<800?1400:width==1280?720:930,deviceScaleFactor=1,mobile=false}));
            await System.Threading.Tasks.Task.Delay(160);
            foreach(int chart in width==1440?new[]{0,1,2,3,4,5,6,7,8,9,10,11,-2}:new[]{0}){
                var ok=await core.ExecuteScriptAsync("if(document.documentElement.classList.contains('light')!=="+(chart==4||chart==-2?"false":"true")+")$('theme').click();"+
                    "if(document.body.classList.contains('present')!=="+(chart==-2?"true":"false")+")$('present').click();"+
                    "window.scrollTo(0,0);show("+Math.Max(0,chart)+");"+
                    "document.documentElement.scrollWidth<=innerWidth && !/NaN|undefined|Infinity/.test(document.getElementById('plot').innerHTML)");
                if(ok!="true")throw new Exception("Layout check failed at "+width+" / "+chart);
                await System.Threading.Tasks.Task.Delay(480);
                var shot=await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot","{}");
                File.WriteAllBytes("studio-"+width+"-"+chart+".png",Convert.FromBase64String(json.Deserialize<System.Collections.Generic.Dictionary<string,string>>(shot)["data"]));
            }
        }
    }
    static void Fail(Application app,string[] args,Exception ex){
        if(args.Contains("--check"))File.WriteAllText("overview-error.txt",ex.ToString());
        else MessageBox.Show("Keep the extracted files together and ask IT to verify WebView2 access.\n\n"+ex.GetBaseException().Message,"Overview preview");
        if(app!=null)app.Shutdown(1);
    }
}
