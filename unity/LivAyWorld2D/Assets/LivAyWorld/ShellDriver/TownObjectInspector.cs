#nullable disable
using LivAy.World.Plugin.Town;
using System.Text;
using System;
using LivAy.World.Plugin.Village;
using LivAy.World.Kernel.Simulation;
using EntityId = LivAy.World.Kernel.Ecs.EntityId;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.WorldModel;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.Plugin.StoryAdapter;
using LivAy.World.View.Unity2D;
using UnityEngine;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>선택한 주민·건물·자연물의 공개 속성만 표시한다.</summary>
    public sealed class TownObjectInspector : MonoBehaviour
    {
        private WorldViewRoot _root;
        private GUIStyle _style;
        private int _tab;
        private string _actor;
        private float _nextRequestAt;
        private string _interactionStatus="";
        private void Start()
        {
            _root=GetComponent<WorldViewRoot>();
            _root.PointerOverOverlay=()=>_root.SelectedEntityId!=null && Panel.Contains(new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y));
        }
        private Rect Panel=>new Rect(Screen.width-348,8,340,Mathf.Min(Screen.height-16,590));
        private static string Name(WorldState world,string id)
        {
            if(id=="community") return "마을 공동체";
            foreach(var kv in world.Components.Store<ObjectProfile>().Ordered())
                if(kv.Value.Get("id")==id) return kv.Value.Get("static.name",id);
            return id;
        }
        public string DescribeSelection()
        {
            if(_root==null || string.IsNullOrEmpty(_root.SelectedEntityId) || !EntityId.TryParse(_root.SelectedEntityId,out var id)) return "주민이나 건물을 선택하세요";
            var w=_root.Host.Live.World;
            if(!w.Components.HasSchema("ObjectProfile") || !w.Components.Store<ObjectProfile>().TryGet(id,out var p)) return "개체 정보가 없습니다";
            var b=new StringBuilder();b.AppendLine(p.Get("static.name"));
            if(w.Components.HasSchema("PhysicalMotion") && w.Components.Store<PhysicalMotion>().TryGet(id,out var motion))
                b.AppendLine($"보행: {motion.SpeedMillimetresPerSecond/1000f:F1} m/s / 이동: {motion.TravelledMillimetres/1000f:F1} m");
            if(w.Components.HasSchema("VillageCondition") && w.Components.Store<VillageCondition>().TryGet(id,out var condition) && p.Get("kind")=="character")
                b.AppendLine($"에너지 {condition.Energy} / 허기 {condition.Hunger} / 갈증 {condition.Thirst}\n행동: {condition.PendingAction} {condition.LastAction} {condition.LastResult}");
            if(w.Components.HasSchema("VillageInventory") && w.Components.Store<VillageInventory>().TryGet(id,out var inventory))
                b.AppendLine($"동전 {inventory.Coins} / 빵 {inventory.Bread}\n곡물 {inventory.Grain} / 목재 {inventory.Wood}");
            if(!string.IsNullOrEmpty(_actor) && EntityId.TryParse(_actor,out var actor) && w.Entities.IsAlive(actor))
                b.AppendLine($"선택한 행동 주체와 거리: {Math.Sqrt(w.Components.HasSchema("VillageCondition") ? VillagePlugin.DistanceSquared(w,actor,id) : MetricSpace.DistanceSquared(w,actor,id))/1000:F1} m");

            void Field(string key,string label) { string value=p.Get(key);if(value.Length>0) b.AppendLine(label+": "+value); }
            if(p.Get("kind")=="character")
            {
                if(_tab==0)
                {
                    Field("static.intro","소개");Field("static.age","나이");Field("static.gender","성별");Field("static.race","종족");
                    Field("static.job","직업");Field("static.personality","성격");Field("static.speech_style","말투");
                    Field("static.appearance","외모");Field("static.talent","특기");
                    b.AppendLine("거처: "+Name(w,p.Get("object.home_id")));
                }
                else if(_tab==1)
                {
                    Field("behavioral.background","배경");Field("behavioral.goals","목표");Field("behavioral.plans","계획");
                    Field("behavioral.tasks","할 일");Field("behavioral.values","가치관");Field("behavioral.restrictions","제한");
                    Field("behavioral.desires","욕망");Field("behavioral.abilities","능력");
                    if(w.Components.Store<AgentState>().TryGet(id,out var s)) b.AppendLine("현재 행동: "+s.Goal);
                }
                else if(w.Components.Store<NarrativeState>().TryGet(id,out var n))
                {
                    b.AppendLine($"기쁨 {n.Joy} / 분노 {n.Anger}\n슬픔 {n.Sadness} / 즐거움 {n.Pleasure}");
                    foreach(var r in n.Relations)
                        b.AppendLine($"\n{Name(w,r.Key)}\n호의 {r.Value.Affection} / 적대 {r.Value.Hostility}\n신뢰 {r.Value.Trust} / 두려움 {r.Value.Fear}");
                }
            }
            else
            {
                Field("kind","종류");Field("object.purpose","용도");Field("object.material","재질");Field("object.capacity","정원");
                Field("object.condition","상태");b.AppendLine("소유: "+Name(w,p.Get("object.owner_id")));
                if(w.Components.Store<AgentState>().TryGet(id,out var s) && s.Role=="gate")
                    b.AppendLine("통행문: "+(s.GetVisualState(w.Tick)=="open" ? "열림" : "닫힘"));
            }
            if(w.Components.Store<GridPosition>().TryGet(id,out var at)) b.AppendLine($"\n위치: ({at.Value.X}, {at.Value.Y})");
            return b.ToString();
        }
        private void OnGUI()
        {
            if(_root==null || _root.SelectedEntityId==null) return;
            _style ??=new GUIStyle(GUI.skin.label) { fontSize=14,wordWrap=true,richText=false };
            var p=Panel;GUI.Box(p,"");float x=Screen.width-340;
            if(GUI.Button(new Rect(x,16,102,26),"기본 정보")) _tab=0;
            if(GUI.Button(new Rect(x+106,16,102,26),"목표·생활")) _tab=1;
            if(GUI.Button(new Rect(x+212,16,102,26),"감정·관계")) _tab=2;
            GUI.Label(new Rect(x,50,320,Mathf.Min(Screen.height-160,440)),DescribeSelection(),_style);
            if(EntityId.TryParse(_root.SelectedEntityId,out var selected) && _root.Host.Live.World.Components.Store<ObjectProfile>().TryGet(selected,out var profile))
            {
                float y=Mathf.Min(Screen.height-100,505);
                if(profile.Get("kind")=="character" && GUI.Button(new Rect(x,y,320,24),"이 주민으로 행동")) _actor=selected.ToString();
                if(_actor!=null && GUI.Button(new Rect(x,y+28,150,24),"상호작용")) Interact(selected,VillageInteraction.DefaultAction(profile));
                if(_actor!=null && profile.Get("kind")=="building" && GUI.Button(new Rect(x+160,y+28,150,24),"시설에서 쉬기")) Interact(selected,"rest");
                if(_actor==selected.ToString() && profile.Get("kind")=="character" && GUI.Button(new Rect(x+160,y+28,150,24),"빵 먹기")) Interact(selected,"eat");
                GUI.Label(new Rect(x,y+54,320,28),_interactionStatus,_style);
            }
        }
        private void Interact(EntityId target,string action)
        {
            if(Time.unscaledTime<_nextRequestAt || string.IsNullOrEmpty(_actor) || !EntityId.TryParse(_actor,out var actor)) return;
            _nextRequestAt=Time.unscaledTime+.2f;
            var result=LivAy.World.AgentRuntime.VillageSimulation.Submit(_root.Host,actor,target,action,true);
            _interactionStatus=result.Status==LivAy.World.Kernel.Commands.CommandStatus.Success ? "상호작용 요청됨" : result.Message;
        }
        private void OnDestroy() { if(_root!=null) _root.PointerOverOverlay=null; }
    }
}
