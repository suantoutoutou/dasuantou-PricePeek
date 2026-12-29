using Suantou.PricePeek;
using System.Text.Json;
int count=0;
void Check(bool ok){if(!ok)throw new Exception($"Failure #{count+1}");count++;}
// Simulate nine traders, including unloaded, already loaded and interrupted lookups.
for(int trader=0;trader<9;trader++){
    string? data=null;
    int writes=0;
    void Read(Action action)=>PriceScope.Read(()=>data,v=>{data=v;writes++;},"fallback",v=>v=="fallback"?1:2,action);
    for(int pass=0;pass<100;pass++){
        Read(()=>{if(data!="fallback")throw new InvalidOperationException();});
        if(data!=null)throw new InvalidOperationException();
    }
    Check(writes==200);
    try{Read(()=>throw new IOException());}catch(IOException){}
    Check(data==null);
    data="native";
    Read(()=>Check(data=="native"));
    Check(data=="native"&&writes==202);
    data=null;
    Read(()=>data="native");
    Check(data=="native");
}
var q=Quote.From([99,1,6,4]);
Check(q==new Quote(1,27.5m,5,99));
Check(Quote.From([1,9,6])!.Median==6);
Check(Quote.From([])==null);
var options=new Row[]{new("A",[new("tag",2,15,"BEAR",false),new("part",4,0,"",false)]),new("B",[new(Quote.Usd,23,0,"",false)]),new("A",[new(Quote.Rub,111,0,"",false)])};
string F(decimal amount,bool zh=true,bool allowed=true,bool noBuy=false,bool fail=false)=>Quote.Format(zh,allowed,q,10,2,88,[new("Low",11,Quote.Rub,11),new("Best",amount,Quote.Usd,amount*2)],noBuy?[]:options,x=>x=="tag"?"Dogtag":"Part",fail,fail,calculateFee:(_,_,_)=>0);
var cn=F(30);
Check(cn.Contains("Best")&&!cn.Contains("Low")&&cn.Contains("<color=#87DB60>30 $"));
Check(cn.Replace("\n    + "," + ").Contains("Dogtag ≥15 ×2 + Part ×4")&&cn.Contains("23 $")&&cn.Contains("111 ₽"));
Check(F(20,false).Contains("<color=#87DB60>50 ₽"));
Check(!F(25).Contains("<color=#87DB60>"));
Check(!F(20,true,false).Contains("<color=#87DB60>")&&F(20,true,false).Contains("跳蚤市场   无法出售"));
Check(F(20,false,false,true).Contains("Cannot buy"));
Check(F(20,true,false,true).Contains("无法购买"));
Check(!F(30,true,true,true,true).Contains("无法购买")&&!F(30,true,true,true,true).Contains("<color=#87DB60>"));
Check(Quote.Format(true,true,null,1,1,0,[],[],x=>x).Contains("暂无报价"));
string page="""
{"data":{"offers":[
{"user":{"memberType":4},"items":[{"_tpl":"t"}],"requirements":[{"_tpl":"5449016a4bdc2d6f028b456f","count":1}]},
{"user":{"memberType":0},"items":[{"_tpl":"t","upd":{"StackObjectsCount":10}}],"sellInOnePiece":true,"requirements":[{"_tpl":"5449016a4bdc2d6f028b456f","count":100}]},
{"user":{"memberType":0},"items":[{"_tpl":"t"}],"requirements":[{"_tpl":"tag","count":12}]},
{"user":{"memberType":0},"items":[{"_tpl":"t"}],"requirements":[{"_tpl":"5696686a4bdc2da3298b456a","count":2}],"requirementsCost":220}],"offersCount":5}}
""";
var numbers=new List<decimal>();
Check(Quote.Page(page,"t",numbers,0,4)==1&&numbers.SequenceEqual(new decimal[]{10,220}));
var shop=Quote.Shop("""
{"items":[{"_id":"a","_tpl":"ok","parentId":"hideout"},{"_id":"b","_tpl":"sold","parentId":"hideout","upd":{"StackObjectsCount":0}},{"_id":"c","_tpl":"limit","parentId":"hideout","upd":{"BuyRestrictionMax":1,"BuyRestrictionCurrent":1}},{"_id":"d","_tpl":"child","parentId":"a"}],"loyal_level_items":{"a":2},"barter_scheme":{"a":[[{"_tpl":"x","count":2}],[{"_tpl":"y","count":3}]],"b":[[{"_tpl":"y","count":1}]],"c":[[{"_tpl":"y","count":1}]],"d":[[{"_tpl":"y","count":1}]]}}
""");
Check(shop.Count==1&&shop["ok"].Count()==2&&shop["ok"].All(o=>o.Level==2));
Check(GameLanguage.IsChinese("ch")&&GameLanguage.IsChinese("zh-CN")&&!GameLanguage.IsChinese("en"));
int calls=0;
var cache=new Cache<int>();
Task<int> Load()=>Task.FromResult(++calls);
for(int i=0;i<1000;i++)await cache.Get("a",i,Load);
Check(calls==1&&await cache.Get("a",60000,Load)==2&&await cache.Get("b",60000,Load)==3);
string Compare(decimal median,int n,decimal bid,double fee,bool zh=true,bool canSell=true){
    return Quote.Format(zh,canSell,new Quote(median,median,median,median),n,1,0,[new Bid("Trader",bid,Quote.Rub,bid)],[],x=>x,
        calculateFee:(quantity,unit,pack)=>{
            Check(canSell&&quantity==n&&unit==(double)Math.Max(1,Math.Round(median,MidpointRounding.AwayFromZero))&&!pack);
            return fee;
        });
}
Check(Compare(659,50,31000,2893).Contains("<color=#87DB60>31,000 ₽"));
Check(Compare(659,50,31000,2893).Contains("跳蚤预计到手   30,057 ₽"));
Check(Compare(659,50,30500,2025,false).Contains("Flea net   <color=#87DB60>30,925 ₽"));
Check(!Compare(659,50,30057,2893).Contains("<color=#87DB60>"));
Check(!Compare(659,50,31000,double.NaN).Contains("<color=#87DB60>"));
Check(!Compare(659,50,31000,-1).Contains("<color=#87DB60>"));
Check(!Compare(659,50,31000,2893,true,false).Contains("手续费"));
Check(Compare(1,1,1,2).Contains("跳蚤预计到手   -1 ₽"));
Check(Compare(100.5m,10,1000,9).Contains("<color=#87DB60>1,001 ₽"));
Check(!Quote.Format(true,true,q,1,1,0,[new Bid("X",1,Quote.Rub,1)],[],x=>x).Contains("<color=#87DB60>"));
foreach(bool zh in new[]{true,false}){
    var ledx=Quote.Format(zh,true,new Quote(646186,761854,770752,840820),1,1,970000,
        [new Bid("Therapist",494700,Quote.Rub,494700)],
        [new Row("Therapist",[new("tag",20,39,"USEC",false),new("tag",140,10,"Usec",false)])],
        _=>zh?"USEC 狗牌":"USEC Dogtag",calculateFee:(_,_,_)=>60526);
    var sections=ledx.Split("____________________________________");
    Check(sections.Length==3&&sections[0].Contains("494,700")&&sections[1].Contains("970,000")&&sections[2].Contains("Therapist"));
    Check(sections[1].Contains("<color=#87DB60>710,226 ₽</color>"));
    Check(ledx.ToUpperInvariant().Split("USEC").Length==3&&ledx.Contains("\n    + USEC"));
    Check(ledx.Contains(zh?"手册参考价":"Handbook reference"));
    Check(ledx.Contains("646,186 / 761,854 / 840,820 ₽"));
    if(!zh)Console.WriteLine(ledx);
}
var need=new NeedCount();
need.Add("q","1",6,2,false,false,true);
need.Add("q","1",6,2,false,false,true);
need.Add("q","2",3,0,true,false,false);
need.Add("q","3",2,3,false,false,false);
need.Add("q2","1",2,0,false,true,false);
Check(need.Required==4&&need.Fir==4&&need.Alternative==2);
Check(need.Text(false).Contains("Alt. 2")&&need.Text(true).Contains("可选 2"));
var plans=Upgrades.Parse("""
[{"type":1,"stages":{"1":{"requirements":[{"type":"Item","count":3,"templateId":"tool","isSpawnedInSession":true}]},"2":{"requirements":[{"type":"Item","count":9,"templateId":"tool"}]}}},
{"type":2,"stages":{"1":{"requirements":[{"type":"Item","count":2,"templateId":"tool"}]}}},
{"type":3,"enabled":false,"stages":{"1":{"requirements":[{"type":"Item","count":100,"templateId":"tool"}]}}}]
""");
var demand=plans.Sum("tool",[(1,0,false),(1,0,false),(2,0,false),(3,0,false)]);
Check(demand.Required==5&&demand.Fir==3);
Check(plans.Sum("tool",[(1,1,false),(2,0,true)]).Required==9);
Check(plans.Sum("tool",[(1,2,false)]).Text(true)=="0");
Check(plans.Sum("unknown",[(1,0,false)]).Required==0);
Check(plans.Sum("tool",[]).Text(false)=="Unavailable");
Check(NeedCount.Section(true,need,demand).Contains("藏身处升级需   5"));
Check(NeedCount.Section(false,need,demand).Contains("Active tasks left   4"));
if(args.Length>0){
 var root=args[0];
 var planFile=Path.Combine(root,"needtest.json");
 if(File.Exists(planFile)){
    var raw=File.ReadAllText(planFile);
    var live=Upgrades.Parse(raw);
    using var docs=JsonDocument.Parse(raw);
    using var saved=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"user/profiles/690000000000000000000003.json")));
    var levels=saved.RootElement.GetProperty("characters").GetProperty("pmc").GetProperty("Hideout").GetProperty("Areas").EnumerateArray()
        .Select(a=>(a.GetProperty("type").GetInt32(),a.GetProperty("level").GetInt32(),a.GetProperty("constructing").GetBoolean())).ToArray();
    var expected=new Dictionary<string,long>();
    foreach(var a in docs.RootElement.GetProperty("data").EnumerateArray()){
        int type=a.GetProperty("type").GetInt32();
        var info=levels.Single(l=>l.Item1==type);
        if(info.Item3||!a.GetProperty("enabled").GetBoolean()||!a.GetProperty("stages").TryGetProperty((info.Item2+1).ToString(),out var stage))continue;
        foreach(var r in stage.GetProperty("requirements").EnumerateArray()){
            if(r.GetProperty("type").GetString()!="Item")continue;
            string id=r.GetProperty("templateId").GetString()!;
            expected[id]=expected.GetValueOrDefault(id)+r.GetProperty("count").GetInt32();
        }
    }
    foreach(var pair in expected)Check(live.Sum(pair.Key,levels).Required==pair.Value);
    Console.WriteLine($"Areas={levels.Length} materials={expected.Count}");
    Check(expected.Count>0);
 }

 var fileTax=Path.Combine(args[0],"taxtest.json");
 if(File.Exists(fileTax)){
    using var doc=JsonDocument.Parse(File.ReadAllText(fileTax));
    foreach(var t in doc.RootElement.EnumerateArray()){
        var net=t.GetProperty("net").GetDecimal();
        var fee=t.GetProperty("fee").GetDouble();
        Check(fee==t.GetProperty("pack").GetDouble());
        var value=Compare(t.GetProperty("unit").GetDecimal(),t.GetProperty("n").GetInt32(),net-1,fee);
        Check(value.Contains("跳蚤预计到手   <color=#87DB60>"+Quote.N(net)+" ₽"));
    }
 }

 int shops=0,offers=0,recipes=0;
 foreach(var file in Directory.GetFiles(args[0],"probe3*.json")){
    string raw=File.ReadAllText(file);
    if(Path.GetFileName(file).StartsWith("probe3assort")){
        var index=Quote.Shop(raw);
        shops++;recipes+=index.Sum(g=>g.Count());continue;
    }
    var tpl=Path.GetFileNameWithoutExtension(file)[6..];
    var prices=new List<decimal>();
    Quote.Page(raw,tpl,prices,0,200);
    var result=Quote.From(prices);
    Check(result!=null&&result.Median>0);offers++;
    Console.WriteLine($"{tpl} n={prices.Count} median={result!.Median}");
 }
 Console.WriteLine($"catalogs={shops} options={recipes} searches={offers}");
 Check(shops==18&&recipes>100&&offers==4);
}
Console.WriteLine($"{count} checks passed");
namespace EFT{internal class LocalizationManager{}}



