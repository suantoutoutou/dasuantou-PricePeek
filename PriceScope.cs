namespace Suantou.PricePeek;
internal static class PriceScope
{
    // Must stay synchronous. Never overwrite data loaded by the game during the callback.
    internal static void Read<T>(Func<T?> get,Action<T?> set,T? fallback,Func<T,nint> identity,Action read) where T:class
    {
        if(fallback is null || get() is not null){read();return;}
        var pointer=identity(fallback);
        try {set(fallback);read();}
        finally {if(get() is {} current && identity(current)==pointer)set(null);}
    }
}
