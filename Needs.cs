using System.Text.Json;
namespace Suantou.PricePeek;

internal sealed class NeedCount
{
    internal long Required,Alternative,Fir;
    internal bool Partial;
    readonly HashSet<(string,string)> seen=new();
    internal void Add(string source,string id,int total,int progress,bool complete,bool alternate,bool fir){
        if(complete||total<=0||!seen.Add((source,id)))return;
        int left=Math.Max(0,total-Math.Max(0,progress));
        if(alternate)Alternative+=left;
        else Required+=left;
        if(fir)Fir+=left;
    }
    internal string Text(bool zh){
        string N(long n)=>Quote.N(n);
        string text=Required>0?N(Required):"";
        if(Alternative>0)text+=(text.Length>0?" + ":"")+(zh?"可选 ":"Alt. ")+N(Alternative);
        if(Fir>0)text+=zh?$"（限战局 {N(Fir)}）":$" (FiR {N(Fir)})";
        if(Partial)return text.Length==0?(zh?"暂不可用":"Unavailable"):text+(zh?"（部分）":" (partial)");
        return text.Length==0?"0":text;
    }
    internal static string Section(bool zh,NeedCount quests,NeedCount hideout)=>
        "\n"+Quote.divider+"\n"+(zh?"当前任务还需   ":"Active tasks left   ")+quests.Text(zh)+
        "\n"+(zh?"藏身处升级需   ":"Hideout upgrades   ")+hideout.Text(zh);
}

internal sealed class Upgrades
{
    readonly Dictionary<(int,int,string),List<(int count,bool fir)>> index=new();
    internal static Upgrades Parse(string json){
        using var doc=JsonDocument.Parse(json);
        var areas=doc.RootElement;
        if(areas.ValueKind==JsonValueKind.Object)areas=areas.GetProperty("data");
        if(areas.GetArrayLength()==0)throw new InvalidDataException();
        var result=new Upgrades();
        foreach(var a in areas.EnumerateArray()){
            if(a.TryGetProperty("enabled",out var on)&&on.ValueKind==JsonValueKind.False)continue;
            int type=a.GetProperty("type").GetInt32();
            foreach(var stage in a.GetProperty("stages").EnumerateObject()){
                if(!int.TryParse(stage.Name,out int level)||!stage.Value.TryGetProperty("requirements",out var reqs)||reqs.ValueKind!=JsonValueKind.Array)continue;
                foreach(var r in reqs.EnumerateArray()){
                    if(!r.TryGetProperty("type",out var kind)||kind.ToString()!="Item")continue;
                    string? id=r.GetProperty("templateId").GetString();
                    var n=r.GetProperty("count").GetDouble();
                    if(string.IsNullOrEmpty(id)||n<=0)continue;
                    var key=(type,level,id);
                    if(!result.index.TryGetValue(key,out var list))result.index[key]=list=new();
                    list.Add((checked((int)Math.Ceiling(n)),r.TryGetProperty("isSpawnedInSession",out var fir)&&fir.ValueKind==JsonValueKind.True));
                }
            }
        }
        return result;
    }
    internal NeedCount Sum(string tpl,IEnumerable<(int type,int level,bool building)> levels){
        var answer=new NeedCount();
        var seen=new HashSet<int>();
        foreach(var a in levels){
            if(!seen.Add(a.type)||a.building||!index.TryGetValue((a.type,a.level+1,tpl),out var rows))continue;
            foreach(var r in rows){answer.Required+=r.count;if(r.fir)answer.Fir+=r.count;}
        }
        answer.Partial=seen.Count==0;
        return answer;
    }
}
