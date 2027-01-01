using System;
using System.Linq;
using System.IO;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;

public partial class Planner {
    // One immutable snapshot per edited month. Three columns per model, ordered PNR / H1 / Ennore.
    int[][] siteWeights=new int[12][],baseSites=new int[12][];
    static readonly string[] plantNames={"PNR","H1","Ennore"};
    static readonly string[] poolNames={"H4","H6 2V","H6 4V","A4","A6","PSB H2","PSB H4","PSB H6 2V","P15","ZD30"};
    static readonly int[][] pools={new[]{0},new[]{1},new[]{2},new[]{3},new[]{4,24},new[]{5},new[]{6},new[]{7},new[]{16,25},new[]{17,26,44}};
    static readonly int[][] families={new[]{0,1,2},new[]{3,4},new[]{5,6,7},new[]{8,9}};
    static readonly int[][] eligiblePlants={new[]{0,1,2},new[]{0,2},new[]{1},new[]{1}};
    static int[] Apportion(int total,int[] weights){
        long sum=weights.Sum(v=>(long)v),prior=0;
        var result=new int[weights.Length];
        if(sum==0)return result;
        for(int i=0;i<weights.Length;i++){
            long next=prior+weights[i];
            result[i]=(int)((total*next+sum/2)/sum-(total*prior+sum/2)/sum);
            prior=next;
        }
        return result;
    }
    static bool HasWeights(int[] weights,int i){
        return weights!=null&&weights[3*i]+weights[3*i+1]+weights[3*i+2]>0;
    }
    static int[] Distribution(int[] x,int[] weights){
        var sites=new int[30];
        var north=Split(x);
        int prior=0;
        for(int i=0;i<pools.Length;i++){
            int count=pools[i].Sum(j=>x[j]),offset=i*3;
            if(i<3){
                int south=count-north[i],h1=AShare(prior+south,true)-AShare(prior,true);
                sites[offset]=north[i];sites[offset+1]=h1;sites[offset+2]=south-h1;
                prior+=south;
            }else if(i<5){
                sites[offset]=AShare(count,true);sites[offset+2]=count-sites[offset];
            }else sites[offset+1]=count;
            if(i<5&&weights!=null){
                var row=new[]{weights[offset],weights[offset+1],weights[offset+2]};
                if(row.Sum()>0)Apportion(count,row).CopyTo(sites,offset);
            }
        }
        return sites;
    }
    static int[][] ReadSites(XElement entry){
        var result=new int[12][];
        foreach(var node in entry.Elements("allocation")){
            int m=(int)node.Attribute("month");
            var row=Numbers(node.Value);
            if(m<0||m>=12||result[m]!=null||row.Length!=15||row.Any(v=>v<0||v>39999996)||row[10]!=0||row[13]!=0)
                throw new InvalidDataException("Invalid plant allocation.");
            result[m]=row;
        }
        return result;
    }
    void SetDemand(int m,int i,int units){
        if(IsActual(m))throw new InvalidOperationException("Actual demand is locked.");
        decimal exact=growth== -100?-units:units/(1+growth/100);
        overrides[m,i]=growth==0?(decimal?)null:exact;
        edits[m][i]=Math.Min(9999999,decimal.Round(Math.Abs(exact),0,MidpointRounding.AwayFromZero)).ToString();
    }
    sealed class DemandChange {
        public int Month;
        public int[] Before,After,Values;
    }
    enum Adjustment { Total, Percent, Units }
    Adjustment adjustmentMode;
    static string ChangeLabel(decimal prior,decimal value){
        decimal delta=value-prior;
        return Signed(delta)+"  ·  "+(prior==0?(value==0?"—":"New"):(100*delta/prior).ToString("+0.##;-0.##;0")+"%");
    }
    DemandChange PreviewDemand(int m,int family,int model,int site,decimal amount,Adjustment mode){
        var x=Adjusted(ParseRow(edits[m]),m);
        var before=Distribution(x,siteWeights[m]);
        var original=Distribution(Working(m),baseSites[m]);
        var after=(int[])before.Clone();
        var models=model<0?families[family]:new[]{model};
        var mix=models.Select(i=>original[i*3+site]).ToArray();
        int start=mix.Sum();
        if(mode==Adjustment.Percent&&start==0&&amount!=0)
            throw new ArgumentException("The working plan has zero demand. Use Change units or New total.");
        decimal quantity=mode==Adjustment.Percent?decimal.Round(start*(1+amount/100),0,MidpointRounding.AwayFromZero):
            mode==Adjustment.Units?start+amount:amount;
        if(quantity<0||quantity>99999999||quantity!=decimal.Truncate(quantity))
            throw new ArgumentException("The resulting demand must be a whole number from 0 to 99,999,999.");
        int units=(int)quantity;
        if(model>=0)after[model*3+site]=units;
        else{
            if(start==0){
                var basis=Working(m);
                mix=models.Select(i=>pools[i].Sum(j=>basis[j])).ToArray();
                if(mix.Sum()==0)mix=models.Select(i=>pools[i].Sum(j=>x[j])).ToArray();
            }
            if(units>0&&mix.Sum()==0)throw new ArgumentException("Choose a model to start demand at this plant.");
            var split=Apportion(units,mix);
            for(int j=0;j<models.Length;j++)after[models[j]*3+site]=split[j];
        }
        var values=(int[])x.Clone();
        foreach(int i in families[family]){
            int sum=after[i*3]+after[i*3+1]+after[i*3+2];
            int[] sources=pools[i],parts=sources.Select(j=>x[j]).ToArray();
            if(sum==parts.Sum())continue;
            if(parts.Sum()==0)parts[0]=1;
            var adjusted=Apportion(sum,parts);
            for(int j=0;j<sources.Length;j++){
                if(adjusted[j]>9999999)throw new ArgumentException("A source exceeds 9,999,999 units. Reduce the quantity.");
                values[sources[j]]=adjusted[j];
            }
        }
        return new DemandChange{Month=m,Before=before,After=after,Values=values};
    }
    void CommitDemand(DemandChange change,int family){
        int m=change.Month;
        if(IsActual(m))throw new InvalidOperationException("Actual demand is locked.");
        var old=Adjusted(ParseRow(edits[m]),m);
        foreach(int i in families[family].SelectMany(j=>pools[j]))
            if(old[i]!=change.Values[i])SetDemand(m,i,change.Values[i]);
        if(family<2){
            var weights=siteWeights[m]==null?new int[15]:(int[])siteWeights[m].Clone();
            foreach(int i in families[family])Array.Copy(change.After,i*3,weights,i*3,3);
            siteWeights[m]=weights;
        }
        dirty=true;
    }
    int demandFamily,demandPlant,demandModel=-1;
    string demandStamp;
    string DemandStamp(){
        int m=period.SelectedIndex;
        if(source==null||m<0||invalid>=0)return "invalid";
        return m+"|"+revision+"|"+growth+"|"+String.Join(",",Adjusted(ParseRow(edits[m]),m))+"|"+String.Join(",",siteWeights[m]??new int[0]);
    }
    void EnsureDemandTools(){
        if(editTab!=0&&DemandStamp()!=demandStamp)BuildDemandTools();
    }
    int ImpactKey(){
        int site=demandPlant;
        return demandFamily==0?(site==0?3:4):demandFamily==1?(site==0?5:6):demandFamily==2?13:demandModel==9?10:8;
    }
    void PickDemand(){
        BuildDemandTools();
        Ui<ComboBox>("ImpactLine").SelectedIndex=ImpactKey();
    }
    void BuildDemandTools(){
        var host=Ui<StackPanel>("DemandTools");host.Children.Clear();
        if(editTab==0)return;
        demandStamp=DemandStamp();
        if(demandStamp=="invalid"){host.Children.Add(Label("Correct the highlighted quantity in Demand first.",14,Scarlet));return;}
        int m=period.SelectedIndex,f=demandFamily;
        var models=families[f];var sites=eligiblePlants[f];
        if(!sites.Contains(demandPlant))demandPlant=sites[0];
        if(!models.Contains(demandModel))demandModel=-1;
        int site=demandPlant,model=demandModel;
        var current=Distribution(Adjusted(ParseRow(edits[m]),m),siteWeights[m]);
        var original=Distribution(Working(m),baseSites[m]);
        var filters=new WrapPanel();host.Children.Add(filters);
        var family=Choice(filters,"Engine",108,new[]{"H Auto","A Auto","PSB","LCV"},f);
        family.SelectionChanged+=delegate{if(family.SelectedIndex<0)return;demandFamily=family.SelectedIndex;demandModel=-1;PickDemand();};
        var sourceSite=Choice(filters,"Plant",106,sites.Select(j=>plantNames[j]).ToArray(),Array.IndexOf(sites,site));
        sourceSite.SelectionChanged+=delegate{if(sourceSite.SelectedIndex<0)return;demandPlant=sites[sourceSite.SelectedIndex];PickDemand();};
        var options=new[]{-1}.Concat(models).ToArray();
        var sourceModel=Choice(filters,"Model",125,options.Select(i=>i<0?"All models":poolNames[i]).ToArray(),Array.IndexOf(options,model));
        sourceModel.SelectionChanged+=delegate{if(sourceModel.SelectedIndex<0)return;demandModel=options[sourceModel.SelectedIndex];PickDemand();};
        var matrix=new UniformGrid{Columns=sites.Length+1,Margin=new Thickness(0,5,0,8)};
        host.Children.Add(matrix);
        foreach(string caption in new[]{"Model"}.Concat(sites.Select(s=>plantNames[s]))){
            var heading=Label(caption,14,Navy,true);heading.HorizontalAlignment=HorizontalAlignment.Center;
            var header=Tile(heading,"#E8F1FC",6);header.Padding=new Thickness(4,6,4,6);matrix.Children.Add(header);
        }
        foreach(int row in models.Concat(new[]{-1})){
            int i=row;
            var title=Label(i<0?"Total":poolNames[i],14,Navy,true);title.VerticalAlignment=VerticalAlignment.Center;
            matrix.Children.Add(title);
            foreach(int col in sites){
                int j=col;
                int value=i<0?models.Sum(k=>current[k*3+j]):current[i*3+j];
                int prior=i<0?models.Sum(k=>original[k*3+j]):original[i*3+j];
                bool active=i==model&&j==site;
                var content=new StackPanel();
                var number=Label(Num(value),16,active?"White":Navy,true);
                number.TextAlignment=TextAlignment.Center;content.Children.Add(number);
                string delta=ChangeLabel(prior,value);
                if(value!=prior){
                    var change=Label(delta,13,active?"#E4F3FF":Ocean,true);
                    change.TextAlignment=TextAlignment.Center;content.Children.Add(change);
                }
                var cell=new Button{Content=content,Padding=new Thickness(2,5,2,5),
                    MinHeight=44,Margin=new Thickness(2),Background=Ink(active?Ocean:i<0?"#E2EDFF":"#F1F6FA"),
                    ToolTip="Working plan   "+Num(prior)+"   ·   Change   "+delta};
                AutomationProperties.SetName(cell,plantNames[j]+" "+title.Text+" "+Num(value)+" "+delta);
                cell.Click+=delegate{demandPlant=j;demandModel=i;PickDemand();};
                matrix.Children.Add(cell);
            }
        }
        host.Children.Add(Label("Each change shows units and percentage against the working plan.",13,Muted));
        var bar=new WrapPanel{Margin=new Thickness(0,2,0,0)};host.Children.Insert(1,bar);
        int available=model<0?models.Sum(i=>current[i*3+site]):current[model*3+site];
        int start=model<0?models.Sum(i=>original[i*3+site]):original[model*3+site];
        var mode=adjustmentMode;
        bool percent=mode==Adjustment.Percent;
        var unit=Choice(bar,"Adjust by",145,new[]{"New total","Change %","Change units"},(int)mode);
        unit.SelectionChanged+=delegate{if(unit.SelectedIndex<0)return;adjustmentMode=(Adjustment)unit.SelectedIndex;BuildDemandTools();};
        var amount=new TextBox{Text=mode==Adjustment.Total?available.ToString():mode==Adjustment.Units?(available-start).ToString():"",
            Height=42,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(9,0,9,0)};
        amount.GotKeyboardFocus+=delegate{amount.SelectAll();};
        Field(bar,percent?"Change (%)":mode==Adjustment.Units?"Units (+ / −)":"New units",amount,115);
        var all=new CheckBox{Content="All 12 months",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,12,4,0)};
        bar.Children.Add(all);
        var info=Label("",14,Navy,true);
        var preview=Tile(info,"#E8F5F3",10);host.Children.Insert(2,preview);
        var action=new Button{Content="Apply demand",HorizontalAlignment=HorizontalAlignment.Left,
            Padding=new Thickness(18,8,18,8),Margin=new Thickness(8,15,0,0),MinHeight=42,Foreground=Ink("White"),Background=Ink(Ocean)};
        bar.Children.Add(action);
        string note=f==0?"H1 and Ennore share South capacity. Quantities here are before IUT.":f==1?"A6 includes PSB A6. Assembly impact is measured in A6 slots.":f==2?"PSB assembly is at H1.":"P15 and ZD30 include their pooled sources at H1.";
        host.Children.Add(Label(note,13,Muted));
        Func<DemandChange[]> refresh=delegate{
            action.IsEnabled=false;info.Foreground=Ink(Navy);
            decimal number;
            if(String.IsNullOrWhiteSpace(amount.Text)){info.Text="Working plan   "+Num(start)+"     ·     Current   "+Num(available)+"     ·     "+ChangeLabel(start,available)+"\n"+(percent?"Enter a signed percentage, for example 5 or −10.":"Enter a whole number of units.");return null;}
            if(!decimal.TryParse(amount.Text,System.Globalization.NumberStyles.AllowLeadingSign|System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.CurrentCulture,out number)
                ||number>99999999||number<(percent?-100:mode==Adjustment.Units?-99999999:0)||(!percent&&decimal.Truncate(number)!=number)){
                info.Text=percent?"Enter a percentage of −100 or more.":mode==Adjustment.Units?"Enter whole units, for example 50 or −25.":"Enter a whole number from 0 to 99,999,999.";info.Foreground=Ink(Scarlet);return null;
            }
            int month=m;
            try{
                var changes=(all.IsChecked==true?Enumerable.Range(0,12):new[]{m}).Select(t=>{
                    month=t;return PreviewDemand(t,f,model,site,number,mode);
                }).ToArray();
                var change=changes.First(c=>c.Month==m);
                int after=model<0?models.Sum(i=>change.After[i*3+site]):change.After[model*3+site];
                string text=plantNames[site]+"   ·   Working plan  "+Num(start)+"   →   Preview  "+Num(after)+"     "+ChangeLabel(start,after);
                text+="\n"+months[m]+"   ·   "+Num(change.After.Sum())+" engines across all plants";
                if(changes.Length>1)text+="\nAll 12 months   ·   "+(percent?"Same percentage":"Same quantity")+" each month   ·   FY "+Signed(changes.Sum(c=>(decimal)c.After.Sum()-c.Before.Sum()));
                info.Text=text;action.IsEnabled=changes.Any(c=>!c.Before.SequenceEqual(c.After));return changes;
            }catch(ArgumentException e){info.Text=months[month]+"   ·   "+e.Message;info.Foreground=Ink(Scarlet);return null;}
        };
        amount.TextChanged+=delegate{refresh();};all.Checked+=delegate{refresh();};all.Unchecked+=delegate{refresh();};
        action.Click+=delegate{
            var changes=refresh();if(changes==null||!action.IsEnabled)return;
            foreach(var change in changes)if(!change.Before.SequenceEqual(change.After))CommitDemand(change,f);
            demandStamp=null;ShowMonth();Ui<ComboBox>("ImpactLine").SelectedIndex=ImpactKey();
        };
        refresh();
    }
}
