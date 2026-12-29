using System.Text.Json;
using System.Globalization;
namespace Suantou.PricePeek;
internal record Bid(string Name,decimal Amount,string Currency,decimal Rub);
internal record Requirement(string Id,decimal Count,int Level,string Side,bool Functional);
internal record Listing(string Template,int Level,Requirement[] Cost);
internal record Row(string Name,Requirement[] Cost);
internal record Quote(decimal Min,decimal Avg,decimal Median,decimal Max)
{
    internal const string Rub="5449016a4bdc2d6f028b456f",Usd="5696686a4bdc2da3298b456a",Eur="569668774bdc2da2298b4568";
    internal static string Symbol(string id)=>id switch{Rub=>"₽",Usd=>"$",Eur=>"€",_=>""};
    internal static string N(decimal n)=>n.ToString("#,##0.##",CultureInfo.InvariantCulture);
    static JsonElement Data(JsonElement d){
        if(d.TryGetProperty("err",out var err)&&err.GetInt32()!=0)throw new InvalidDataException();
        return d.TryGetProperty("data",out var data)?data:d;
    }
    static decimal Num(JsonElement d,string k,decimal fallback=0)=>d.ValueKind==JsonValueKind.Object&&d.TryGetProperty(k,out var x)&&x.ValueKind==JsonValueKind.Number&&x.TryGetDecimal(out var v)?v:fallback;
    static bool Yes(JsonElement d,string k)=>d.ValueKind==JsonValueKind.Object&&d.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.True;
    static string Str(JsonElement d,string k)=>d.TryGetProperty(k,out var v)?v.ToString():"";
    internal static int Page(string raw,string tpl,List<decimal> values,int page,int limit){
        using var doc=JsonDocument.Parse(raw);
        var data=Data(doc.RootElement);
        var offers=data.GetProperty("offers");
        foreach(var o in offers.EnumerateArray()){
            if(((int)Num(o.GetProperty("user"),"memberType")&4)!=0||Yes(o,"locked"))continue;
            var items=o.GetProperty("items");
            if(items.GetArrayLength()==0||Str(items[0],"_tpl")!=tpl)continue;
            var req=o.GetProperty("requirements");
            if(req.GetArrayLength()!=1||Symbol(Str(req[0],"_tpl"))=="")continue;
            decimal rub=Str(req[0],"_tpl")==Rub?Num(req[0],"count"):Num(o,"requirementsCost");
            items[0].TryGetProperty("upd",out var upd);
            var n=Num(upd,"StackObjectsCount",1);
            if(rub<=0||n<=0)continue;
            values.Add(Yes(o,"sellInOnePiece")?rub/n:rub);
        }
        return offers.GetArrayLength()==limit&&Num(data,"offersCount")>(page+1)*limit?page+1:0;
    }
    internal static Quote? From(List<decimal> values){
        if(values.Count==0)return null;
        values.Sort();
        int i=values.Count/2;
        return new(values[0],values.Average(),(values[i]+values[(values.Count-1)/2])/2,values[^1]);
    }
    internal static ILookup<string,Listing> Shop(string raw){
        using var doc=JsonDocument.Parse(raw);
        var d=Data(doc.RootElement);
        var costs=d.GetProperty("barter_scheme");
        var levels=d.GetProperty("loyal_level_items");
        var list=new List<Listing>();
        foreach(var item in d.GetProperty("items").EnumerateArray()){
            var id=Str(item,"_id");
            if(Str(item,"parentId")!="hideout"||!costs.TryGetProperty(id,out var schemes))continue;
            item.TryGetProperty("upd",out var u);
            if(!Yes(u,"UnlimitedCount")&&Num(u,"StackObjectsCount",1)<=0)continue;
            if(Num(u,"BuyRestrictionMax")>0&&Num(u,"BuyRestrictionCurrent")>=Num(u,"BuyRestrictionMax"))continue;
            foreach(var group in schemes.EnumerateArray()){
                var needs=group.EnumerateArray().Select(r=>new Requirement(Str(r,"_tpl"),Num(r,"count"),(int)Num(r,"level"),Str(r,"side"),Yes(r,"onlyFunctional"))).ToArray();
                if(needs.Length>0&&needs.All(x=>x.Id.Length>0&&x.Count>0))list.Add(new(Str(item,"_tpl"),(int)Num(levels,id,1),needs));
            }
        }
        return list.ToLookup(x=>x.Template);
    }
    internal const string divider="<color=#666B6D><size=72%><voffset=0.22em>____________________________________</voffset></size></color>";
    internal static string Format(bool zh,bool allowed,Quote? q,int count,int slots,decimal book,IEnumerable<Bid> bids,
        IEnumerable<Row> shops,Func<string,string> local,bool badSale=false,bool badShop=false,bool badFlea=false,Func<int,double,bool,double>? calculateFee=null){
        string T(string cn,string en)=>zh?cn:en;
        static string Green(string s,bool yes)=>yes?"<color=#87DB60>"+s+"</color>":s;
        static string Money(decimal v)=>N(v)+" ₽";
        string Cost(Requirement r){
            var symbol=Symbol(r.Id);
            if(symbol!="")return N(r.Count)+" "+symbol;
            var side=r.Side is "" or "Any" or "0"?"":r.Side+" ";
            var label=local(r.Id);
            if(side.Length>0&&label.Contains(r.Side,StringComparison.OrdinalIgnoreCase))side="";
            return side+label+(r.Level>0?" ≥"+r.Level:"")+(r.Functional?T("（可用）"," (functional)"):"")+" ×"+N(r.Count);
        }
        var b=bids.Where(x=>x.Rub>0).MaxBy(x=>x.Rub);
        // The listing screen accepts whole rubles. Pass a unit price, never the stack total.
        decimal unit=Math.Max(1,decimal.Round(q?.Median??0,0,MidpointRounding.AwayFromZero));
        decimal gross=unit*Math.Max(1,count);
        decimal? fee=null;
        if(allowed&&q?.Median>0&&!badFlea&&calculateFee!=null&&count>0){
            double raw=calculateFee(count,(double)unit,false);
            if(double.IsFinite(raw)&&raw>=0&&raw<=long.MaxValue)fee=(decimal)Math.Round(raw);
        }
        decimal? net=gross-fee;
        bool compare=net.HasValue&&b!=null&&!badSale;
        var lines=new List<string>();
        var sell=T("商人回收","Sell to trader");
        lines.Add(sell+"   "+(b==null?(badSale?T("报价未就绪","Price unavailable"):T("无法出售","Cannot sell")):
          b.Name+"   "+Green(N(b.Amount)+" "+Symbol(b.Currency)+(b.Currency!=Rub?" (≈"+Money(b.Rub)+")":""),compare&&b.Rub>net)));
        if(b!=null&&badSale)lines.Add(T("部分商人报价未就绪","Some quotes unavailable"));

        lines.Add(divider);
        var flea=T("跳蚤市场","Flea market");
        if(!allowed)lines.Add(flea+"   "+T("无法出售","Cannot sell"));
        else if(q==null)lines.Add(flea+"   "+(badFlea?T("查询失败","Request failed"):T("暂无报价","No listings")));
        else{
            lines.Add(flea+T(" · 中位单价"," · Median / unit")+"   "+Money(q.Median));
            if(count>1||unit!=q.Median)lines.Add(T("预计挂单","Listing")+"   "+Money(unit)+(count>1?" ×"+count+" = "+Money(gross):""));
            if(fee.HasValue){
                lines.Add(T("上架手续费","Listing fee")+"   "+Money(fee.Value));
                lines.Add(T("跳蚤预计到手","Flea net")+"   "+Green(Money(net!.Value),compare&&net>b!.Rub));
            }else lines.Add(T("手续费暂不可用","Fee unavailable"));
            var stats=T("低 / 均 / 高","Low / avg / high")+"   "+N(q.Min)+" / "+N(q.Avg)+" / "+Money(q.Max);
            if(stats.Length>46)stats=T("低 / 均 / 高","Low / avg / high")+"\n"+N(q.Min)+" / "+N(q.Avg)+" / "+Money(q.Max);
            lines.Add("<size=80%><color=#ADB3B6>"+stats+"</color></size>");
            if(slots>1&&net.HasValue)lines.Add(T("每格到手","Net / slot")+"   "+Money(net.Value/slots));
        }
        if(book>0)lines.Add("<size=85%><color=#ADB3B6>"+T("手册参考价","Handbook reference")+"   "+Money(book)+"</color></size>");
        lines.Add(divider);
        string Option(Row x){
            var parts=x.Cost.Select(Cost).ToArray();
            var line=x.Name+"   "+string.Join(" + ",parts);
            if(parts.Length<=1||line.Length<=30)return line;
            return x.Name+"   "+string.Join("\n    + ",parts);
        }
        var options=shops.Select(Option).Distinct().ToArray();
        lines.Add(T("商人购买","Buy from traders")+(options.Length==0&&!badShop?T("   无法购买","   Cannot buy"):""));
        lines.AddRange(options);
        if(badShop)lines.Add(T("部分库存未就绪","Some stock unavailable"));
        return string.Join("\n",lines);
    }
}

internal sealed class Cache<T>{
    readonly Dictionary<string,(Task<T> task,long until)> entries=new();
    internal Task<T> Get(string key,long now,Func<Task<T>> fetch){
        if(entries.TryGetValue(key,out var old)&&(!old.task.IsCompleted||now<old.until))return old.task;
        if(entries.Count>=256)entries.Remove(entries.Keys.First());
        var task=fetch();
        entries[key]=(task,now+60000);
        return task;
    }
}

