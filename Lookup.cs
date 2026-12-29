using System.Text.Json;
using EFT.Trading;
using EFT.UI;
using SPTushonka.Common.Http;
using SupplyTask=Il2CppSystem.Threading.Tasks.Task<Comfort.Common.Result<EFT.SupplyData>>;
namespace Suantou.PricePeek;

internal sealed class Lookup{
    static readonly Cache<Quote?> market=new();
    static readonly Cache<ILookup<string,Listing>> catalog=new();
    static readonly SemaphoreSlim gate=new(2);
    static async Task<ILookup<string,Listing>> Inventory(string id){
        await gate.WaitAsync().ConfigureAwait(false);
        try{
            var raw=await RequestHandler.GetJsonAsync("/client/trading/api/getTraderAssort/"+id).WaitAsync(TimeSpan.FromSeconds(8)).ConfigureAwait(false);
            return await Task.Run(()=>Quote.Shop(raw)).ConfigureAwait(false);
        }finally{gate.Release();}
    }
    static async Task<Quote?> Search(string tpl){
        const int limit=200;
        int page=0;
        var values=new List<decimal>();
        do{
            var body=JsonSerializer.Serialize(new{page,limit,sortType=5,sortDirection=0,currency=0,priceFrom=0,priceTo=0,quantityFrom=0,quantityTo=0,
                conditionFrom=0,conditionTo=100,oneHourExpiration=false,removeBartering=false,offerOwnerType=0,onlyFunctional=false,
                updateOfferCount=false,handbookId=tpl,buildItems=new{},buildCount=0,tm=0,reload=0});
            var raw=await RequestHandler.PostJsonAsync("/client/ragfair/find",body).WaitAsync(TimeSpan.FromSeconds(8)).ConfigureAwait(false);
            page=await Task.Run(()=>Quote.Page(raw,tpl,values,page,limit)).ConfigureAwait(false);
            if(page>=50)throw new InvalidDataException("Too many pages");
        }while(page>0);
        return Quote.From(values);
    }
    readonly List<(Trader trader,Task<ILookup<string,Listing>> stock)> shops=new();
    readonly Task<Quote?>? flea;
    readonly long start;
    readonly ITradingSession session;
    readonly bool allowed;
    readonly string tpl;
    static (string key,long until,SupplyTask task)? supply;
    readonly SupplyTask? request;
    bool incomplete;
    internal Lookup(ItemSpecificationPanel p,long now){
        start=now;
        var item=p._item;
        tpl=item.StringTemplateId;
        allowed=item.CanSellOnRagfair && item.CanSellOnRagfairRaidRelated;
        session=p._itemUiContext.Session.Cast<ITradingSession>();
        string key=session.Pointer+"-"+p._profile?.Id+"-";
        if(allowed)flea=market.Get(key+tpl,now,()=>Search(tpl));
        var iter=session.DisplayableTraders.GetEnumerator();
        while(iter.MoveNext()){
            try{
                var t=iter.Current;
                if(t==null||t.Info==null||!t.Info.Available||t.Info.Disabled||!t.Info.Unlocked)continue;
                var id=t.Id;
                shops.Add((t,catalog.Get(key+id+"-"+t.LoyaltyLevel,now,()=>Inventory(id))));
                // SPT's GetItemPrices returns the same static price table and FX rates for each trader.
                if(!t.PricesLoaded && request==null && t.Info.CanBuyItem(item)){
                    if(supply is not {} s||s.key!=key||s.until<=now)supply=(key,now+60000,session.GetSupplyData(id));
                    request=supply.Value.task;
                }
            }catch(Exception e){incomplete=true;Plugin.Warn(e);}
        }
        if(shops.Count==0)incomplete=true;
    }
    internal bool Ready(long now)=>now-start>12000||((flea==null||flea.IsCompleted)&&(request==null||request.IsCompleted)&&shops.All(s=>s.stock.IsCompleted));
    internal string Render(ItemSpecificationPanel p,bool zh){
        var item=p._item;
        var bids=new List<Bid>();
        var buys=new List<Row>();
        bool badSale=incomplete,badShop=incomplete;
        foreach(var (t,stock) in shops){
            string name;
            try{name=t.LocalizedName;}
            catch{ name=t.Id; }
            if(stock.IsCompletedSuccessfully){
                foreach(var listing in stock.Result[tpl])if(listing.Level<=t.LoyaltyLevel)buys.Add(new(name,listing.Cost));
            }else badShop=true;

            try{
                if(!t.Info.CanBuyItem(item))continue;
                EFT.SupplyData? fallback=null;
                if(!t.PricesLoaded){
                    if(request==null||!request.IsCompleted||request.IsFaulted||request.IsCanceled||!request.Result.Succeed){badSale=true;continue;}
                    fallback=request.Result.Value;
                    if(fallback==null||t._supplyData!=null){badSale=true;continue;}
                }
                // A Trader created with shared settings can invalidate the session's avatar loader.
                // Quote synchronously on the UI thread, without constructing or disposing a trader.
                PriceScope.Read(()=>t._supplyData,v=>t._supplyData=v!,fallback,v=>v.Pointer,()=>{
                    var price=t.GetUserItemPrice(item);
                    if(!price.HasValue||price.Value.Amount<=0)return;
                    var currency=price.Value.CurrencyId;
                    string id=currency.HasValue?currency.Value.ToString():Quote.Rub;
                    if(Quote.Symbol(id)==""){badSale=true;return;}
                    decimal rate=id==Quote.Rub?1:(decimal)t.CurrencyCourses[id];
                    if(rate<=0){badSale=true;return;}
                    bids.Add(new(name,price.Value.Amount,id,price.Value.Amount*rate));
                });
            }catch(Exception e){badSale=true;Plugin.Warn(e);}
        }
        var cells=item.CalculateCellSize();
        var book=p._handbookNode?.Data?.Price??0;
        double Fee(int count,double unit,bool pack){
            try{return PriceCalculator.CalculateTaxPrice(item,count,unit,pack);}
            catch(Exception e){Plugin.Warn(e);return double.NaN;}
        }
        return Quote.Format(zh,allowed,flea?.IsCompletedSuccessfully==true?flea.Result:null,item.StackObjectsCount,
          cells.X*cells.Y,float.IsFinite(book)&&book>0&&book<1e15f?(decimal)book:0,bids,buys,Local,badSale,badShop,allowed&&flea?.IsCompletedSuccessfully!=true,Fee);
    }
    static string Local(string id){
        string key=id+" Name";
        string label;
        try{label=EFT.LocalizationManager.Instance.LocalizedValue(key);}catch{return id;}
        return string.IsNullOrWhiteSpace(label)||label==key?id:label;
    }
}
