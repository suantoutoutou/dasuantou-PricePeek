using BepInEx;
using BepInEx.Unity.IL2CPP;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using SPTushonka.Common.Http;
using Obj=UnityEngine.Object;
namespace Suantou.PricePeek;

[BepInPlugin("com.suantou.pricepeek","dasuantou Price Peek","1.0.0")]
public sealed class Plugin:BasePlugin
{
    static BepInEx.Logging.ManualLogSource log=null!;
    public override void Load(){
        log=Log;
        AddComponent<HoverPump>();
        var h=new Harmony("com.suantou.pricepeek");
        var t=typeof(ItemSpecificationPanel);
        var draw=new HarmonyMethod(typeof(Plugin),nameof(Draw));
        h.Patch(AccessTools.Method(t,"Show"),postfix:draw);
        h.Patch(AccessTools.Method(t,"RecreateAttributeBars"),postfix:draw);
        h.Patch(AccessTools.Method(t,"Close"),prefix:new HarmonyMethod(typeof(Plugin),nameof(Clear)));
        Log.LogInfo("Price Peek 1.0.0 ready");
    }
    internal static void Warn(Exception e)=>log.LogWarning(e.Message);
    const string Key="Suantou.PricePeek.Row";
    static Hover? active;
    sealed class Hover(ItemSpecificationPanel panel,GameObject row,bool zh){
        public readonly ItemSpecificationPanel Panel=panel;
        public readonly GameObject Row=row;
        readonly long start=Environment.TickCount64;
        Lookup? job;
        NeedReader? needs;
        SimpleTooltip? tip;
        string? shown;
        bool done;
        long nextPoll;
        public void Hide(){
            if(tip && shown!=null && tip!._label.text==shown)tip.Close();
        }
        public void Tick(){
            if(!Row||!Row.activeInHierarchy||!Panel||!Application.isFocused){End();return;}
            var now=Environment.TickCount64;
            if(done||now-start<140||now<nextPoll)return;
            nextPoll=now+60;
            var item=Panel._item;
            if(item==null||!Panel.Examined){End();return;}
            needs??=new NeedReader(Panel,now);
            try{job??=new Lookup(Panel,now);}
            catch(Exception e){Warn(e);ShowError();return;}
            bool pending=!job.Ready(now)||!needs.Ready(now);
            if(pending&&shown!=null)return;
            if(shown!=null && (!tip || tip!._label.text!=shown)){End();return;}
            try{shown=pending?(zh?"正在查询价格…":"Checking prices…"):job.Render(Panel,zh)+needs.Render(zh);}
            catch(Exception e){Warn(e);ShowError();return;}
            tip=Panel._itemUiContext.Tooltip;
            tip.Show(shown,default,0f,default,false);
            done=!pending;
        }
        void ShowError(){
            shown=(zh?"价格查询暂不可用":"Price lookup unavailable")+needs?.Render(zh);
            tip=Panel._itemUiContext.Tooltip;
            tip.Show(shown,default,0f,default,false);
            done=true;
        }
    }
    static void End(){
        var prev=active;active=null;
        try{prev?.Hide();}catch(Exception e){log.LogWarning(e.Message);}
    }
    internal static void Tick(){
        try{active?.Tick();}catch(Exception ex){End();log.LogWarning(ex);}
    }
    static GameObject Make(string name,Transform parent){
        var types=new Il2CppReferenceArray<Il2CppSystem.Type>(1);
        types[0]=Il2CppType.Of<RectTransform>();
        var o=new GameObject(name,types);
        o.transform.SetParent(parent,false);
        return o;
    }
    static void Bind(EventTrigger trigger,EventTriggerType type,Action action){
        var entry=new EventTrigger.Entry{eventID=type,callback=new EventTrigger.TriggerEvent()};
        entry.callback.AddListener((UnityEngine.Events.UnityAction<BaseEventData>)(_=>action()));
        trigger.triggers.Add(entry);
    }
    static Transform Container(ItemSpecificationPanel p)=>p._compactLayoutGroup?p._compactLayoutGroup.transform:p._compactPanel;
    static void Clear(ItemSpecificationPanel __instance){
        try{
            if(active?.Panel.Pointer==__instance.Pointer)End();
            var row=Container(__instance)?.Find(Key);
            if(row){
                row!.GetComponent<EventTrigger>()?.triggers.Clear();
                row.gameObject.SetActive(false);
                row.name=Key+".old";
                Obj.Destroy(row.gameObject);
            }
        }catch(Exception e){log.LogWarning(e.Message);}
    }
    static void Draw(ItemSpecificationPanel __instance){
        var p=__instance;
        GameObject? row=null;
        try{
            var parent=Container(p);
            if(!parent||p._item==null||!p.Examined)return;
            var existing=parent.Find(Key);
            if(existing){existing.SetAsLastSibling();p._compactPanel.gameObject.SetActive(true);parent.gameObject.SetActive(true);return;}
            var template=p._compactCharDropdownTemplate;
            var label=template.NameText;
            bool zh=!GameLanguage.UseEnglish(true,"English",out _);
            row=Make(Key,parent);
            row.SetActive(false);
            var bg=row.AddComponent<Image>();
            bg.color=new Color(.09f,.09f,.09f,.9f);
            bg.raycastTarget=true;
            var name=Make("Price",row.transform).AddComponent<TextMeshProUGUI>();
            name.font=label.font;name.fontSharedMaterial=label.fontSharedMaterial;
            name.color=Color.white;name.fontSize=label.fontSize>0?label.fontSize:16;
            name.alignment=TextAlignmentOptions.MidlineLeft;name.raycastTarget=false;
            name.text=zh?"价格":"PRICE";
            var rect=name.rectTransform;
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=new Vector2(10,0);rect.offsetMax=new Vector2(-32,0);
            // Copy only artwork, never native penetration callbacks.
            var arrow=Make("Dropdown",row.transform);
            var art=template._dropdownImage.GetComponentInChildren<Image>(true);
            if(art && art.sprite){
                var image=arrow.AddComponent<Image>();
                image.sprite=art.sprite;image.color=Color.white;image.preserveAspect=true;image.raycastTarget=false;
            }else{
                var glyph=arrow.AddComponent<TextMeshProUGUI>();
                glyph.font=label.font;glyph.fontSize=name.fontSize;glyph.alignment=TextAlignmentOptions.Center;
                glyph.text="▼";glyph.raycastTarget=false;
            }
            var ar=arrow.GetComponent<RectTransform>();
            ar.anchorMin=ar.anchorMax=ar.pivot=new Vector2(1,.5f);
            ar.anchoredPosition=new Vector2(-6,0);ar.sizeDelta=new Vector2(16,16);
            var events=row.AddComponent<EventTrigger>();
            Bind(events,EventTriggerType.PointerEnter,()=>{End();active=new Hover(p,row,zh);});
            Bind(events,EventTriggerType.PointerExit,()=>{if(active?.Row==row)End();});
            p._compactPanel.gameObject.SetActive(true);
            parent.gameObject.SetActive(true);
            row.SetActive(true);
            LayoutRebuilder.MarkLayoutForRebuild(parent.GetComponent<RectTransform>());
        }catch(Exception e){if(row)Obj.Destroy(row);log.LogWarning(e);}
    }
}
public sealed class HoverPump(IntPtr ptr):MonoBehaviour(ptr){
    public void Update()=>Plugin.Tick();
}
