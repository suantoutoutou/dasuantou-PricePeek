using EFT;
using EFT.UI;
using EFT.Quests;
using SPTushonka.Common.Http;
namespace Suantou.PricePeek;

internal sealed class NeedReader
{
    static readonly Cache<Upgrades> plans=new();
    readonly Task<Upgrades>? plan;
    readonly Profile? profile;
    readonly ItemSpecificationPanel panel;
    readonly string tpl="";
    readonly long started;
    static async Task<Upgrades> Fetch(){
        var raw=await RequestHandler.GetJsonAsync("/client/hideout/areas").WaitAsync(TimeSpan.FromSeconds(8)).ConfigureAwait(false);
        return await Task.Run(()=>Upgrades.Parse(raw)).ConfigureAwait(false);
    }
    internal NeedReader(ItemSpecificationPanel p,long now){
        started=now;
        panel=p;
        try{
            tpl=p._item.StringTemplateId;
            var session=p._itemUiContext.Session;
            profile=p._profile;
            try{
                var owner=session.Cast<IProfileSession>().Profile;
                if(owner!=null&&(profile==null||owner.Id!=profile.Id))profile=owner;
            }catch(Exception e){Plugin.Warn(e);}
            plan=plans.Get(session.Pointer.ToString(),now,Fetch);
        }catch(Exception e){Plugin.Warn(e);}
    }
    internal bool Ready(long now)=>plan==null||plan.IsCompleted||now-started>=1800;
    internal string Render(bool zh){
        var tasks=new NeedCount();
        var areas=new NeedCount{Partial=true};
        try{
            if(profile==null||profile.QuestsData==null)tasks.Partial=true;
            else{
                var states=profile.QuestsData;
                var counters=profile.TaskConditionCounters;
                for(int i=0;i<states.Count;i++){
                    var state=states[i];
                    if(state==null||state.Status!=EQuestStatus.Started)continue;
                    try{
                        var dict=state.Template?.Conditions??state.Quest?.Conditions;
                        if(dict==null)dict=panel._itemUiContext.QuestController?.Quests?.GetConditional(state.Id)?.Conditions;
                        if(dict==null){tasks.Partial=true;continue;}
                        if(!dict.TryGetValue(EQuestStatus.AvailableForFinish,out var list)||list==null)continue;
                        for(int j=0;j<list.Count;j++){
                            var c=list[j];
                            if(c==null)continue;
                            // Only goals that consume this item. FindItem often mirrors HandoverItem.
                            var hand=c.TryCast<ConditionHandoverItem>();
                            var weapon=c.TryCast<ConditionWeaponAssembly>();
                            ConditionMultipleTargets? row=hand;
                            row??=weapon;
                            row??=c.TryCast<ConditionLeaveItemAtLocation>();
                            row??=c.TryCast<ConditionPlaceBeacon>();
                            var targets=row?.target;
                            if(targets==null)continue;
                            bool match=false,alt=false;
                            for(int k=0;k<targets.Length;k++){
                                if(targets[k]==tpl)match=true;
                                else if(!string.IsNullOrEmpty(targets[k]))alt=true;
                            }
                            if(!match)continue;
                            int progress=0;
                            if(counters!=null&&counters.TryGetValue(c.id,out var counter)&&counter!=null)progress=counter.Value;
                            bool complete=state.CompletedConditions?.Contains(c.id)==true;
                            tasks.Add(state.Id,c.id.ToString(),(int)Math.Ceiling(c.value),progress,complete,alt,
                                hand?.onlyFoundInRaid==true||weapon?.onlyFoundInRaid==true);
                        }
                    }catch(Exception ex){tasks.Partial=true;Plugin.Warn(ex);}
                }
            }
        }catch(Exception ex){tasks.Partial=true;Plugin.Warn(ex);}
        try{
            if(plan?.IsCompletedSuccessfully==true&&profile?.Hideout?.Areas is {} levels){
                var data=new List<(int,int,bool)>();
                for(int i=0;i<levels.Length;i++){
                    var a=levels[i];
                    if(a!=null)data.Add((a.Type,a.Level,a.Constructing));
                }
                areas=plan.Result.Sum(tpl,data);
            }
        }catch(Exception ex){Plugin.Warn(ex);}
        return NeedCount.Section(zh,tasks,areas);
    }
}
