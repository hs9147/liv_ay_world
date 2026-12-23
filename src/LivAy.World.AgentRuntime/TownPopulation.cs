using LivAy.World.Plugin.Town;
using System;
using System.Globalization;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.Plugin.StoryAdapter;

namespace LivAy.World.AgentRuntime
{
    /// <summary>실제 서비스 인물을 복사하지 않는 신규 마을 저작 데이터. Liv-Ay 모델의 공개 필드를 따른다.</summary>
    public static class TownPopulation
    {
        public const int AddedResidents=16, CharacterCount=18, SceneryCount=38, EntityCount=57;
        private static string N(int n)=>n.ToString(CultureInfo.InvariantCulture);
        private static readonly string[] Names={"지윤","태석","하린","도현","서연","민호","유진","준서","수아","현우","은채","시우","나래","건우","다은","정우"};
        private static readonly string[] Jobs={"농부","농부","약초사","대장장이","여관 주인","요리사","상인","목수","재봉사","교사","제빵사","심부름꾼","목축인","벌목꾼","마을 원로","도공"};
        private static readonly int[] Ages={33,41,29,46,38,25,31,36,27,52,44,23,35,40,60,32};
        private static readonly string[] Traits={"성실하고 낙천적","과묵하고 꼼꼼함","관찰력이 높고 신중함","직설적이고 책임감이 강함","사교적이고 배려심이 깊음","활기차고 호기심이 많음","협상에 능하고 현실적","차분하고 완벽주의적","섬세하고 독립적","인내심이 많고 원칙적","너그럽고 부지런함","재치 있고 모험을 즐김","동물을 아끼고 침착함","용감하고 솔직함","통찰력이 깊고 온화함","창의적이고 몰입도가 높음"};
        private static readonly string[] Skills={"곡물 재배","토양 관리","약초 감별","금속 가공","손님 응대","조리","교역과 흥정","목공","의복 제작","교육과 기록","제빵","길 찾기와 배달","가축 돌보기","벌목과 운반","갈등 중재","도자기 성형"};
        private static readonly GridPos[] Work={new GridPos(30,4),new GridPos(32,4),new GridPos(11,10),new GridPos(11,14),new GridPos(37,14),new GridPos(39,14),new GridPos(26,20),new GridPos(12,11),new GridPos(29,26),new GridPos(23,28),new GridPos(21,20),new GridPos(25,24),new GridPos(33,7),new GridPos(4,24),new GridPos(25,28),new GridPos(31,11)};
        private static readonly string[] Colors={"#BFA25F","#87855A","#5B997D","#AB684C","#B77183","#7298AD","#9E82BD","#6E7EAA","#C592AA","#8C6D4E","#C7A379","#8DBE92","#72948D","#A57B52","#9C919B","#C88B62"};
        private static ObjectProfile Profile(string id,string kind,string name)
        {
            var p=new ObjectProfile();p.Attributes["id"]=id;p.Attributes["kind"]=kind;
            p.Attributes["source"]="local-authored/livay-model-reference";p.Attributes["static.name"]=name;return p;
        }
        private static void Person(WorldHost host,EntityId entity,string id,string name,int age,string job,string traits,string skill,string home,int index)
        {
            var p=Profile(id,"character",name);var a=p.Attributes;
            a["static.character_id"]=id;a["static.age"]=N(age);a["static.gender"]=index%2==0 ? "female" : "male";
            a["static.race"]="human";a["static.intro"]=name+"은(는) 마을에서 "+job+" 일을 맡고 있다.";
            a["static.job"]=job;a["static.personality"]=traits;a["static.speech_style"]=index%3==0 ? "간결하고 차분한 존댓말" : index%3==1 ? "친근하고 솔직한 말투" : "공손하고 설명이 자세한 말투";
            a["static.appearance"]="일할 때 편한 마을 일상복";a["static.talent"]=skill;
            a["behavioral.background"]="이 마을에 정착하여 "+job+" 일을 이어 왔다.";
            a["behavioral.goals"]=job=="경비원" ? "마을의 통행 안전을 지킨다" : "마을의 "+skill+" 일을 완수한다";
            a["behavioral.plans"]="거처와 일터 사이를 오가며 맡은 일을 한다";
            a["behavioral.tasks"]=skill+" 준비와 이웃 돕기";a["behavioral.values"]=index%2==0 ? "공동체의 신뢰와 상호 돌봄" : "정직한 노동과 약속";
            a["behavioral.restrictions"]="건물과 물을 통과하지 않는다";a["behavioral.desires"]="안정적인 생활과 이웃의 인정";
            a["behavioral.abilities"]=skill;a["behavioral.trauma"]="";
            a["object.home_id"]=home;a["appearance.tint"]=Colors[(index+Colors.Length)%Colors.Length];
            a["routine.period"]=N(360+index%4*60);a["routine.phase"]=N(index*19);
            host.Live.World.Components.Store<ObjectProfile>().Set(entity,p);
            host.Live.World.Components.Store<NarrativeState>().Set(entity,new NarrativeState {
                CharacterId=id,Joy=45+index%6*7,Anger=5+index%4*3,Sadness=8+index%5*3,Pleasure=50+index%5*6 });
        }
        private static EntityId Scenery(WorldHost host,string id,string kind,string name,GridPos anchor,
            float cx,float cy,float width,float depth,float height,string owner,string purpose,string material)
        {
            var e=AgentVillageScenario.AddAgent(host,id,"dormant",anchor,anchor);
            var p=Profile(id,kind,name);var a=p.Attributes;
            a["object.owner_id"]=owner;a["object.purpose"]=purpose;a["object.material"]=material;
            a["object.condition"]="100";a["object.interaction"]="inspect";a["appearance.hidden"]="true";
            a["bounds.x"]=cx.ToString(CultureInfo.InvariantCulture);a["bounds.y"]=cy.ToString(CultureInfo.InvariantCulture);
            a["bounds.width"]=width.ToString(CultureInfo.InvariantCulture);a["bounds.depth"]=depth.ToString(CultureInfo.InvariantCulture);a["bounds.height"]=height.ToString(CultureInfo.InvariantCulture);
            host.Live.World.Components.Store<ObjectProfile>().Set(e,p);return e;
        }
        public static void Populate(WorldHost host)
        {
            var w=host.Live.World;var people=new EntityId[CharacterCount];
            foreach(var kv in w.Components.Store<AgentState>().Ordered())
                if(kv.Value.LogicalId=="guard") people[0]=kv.Key;else if(kv.Value.LogicalId=="resident") people[1]=kv.Key;
            Person(host,people[0],"local:guard","윤철",39,"경비원","신중하고 책임감이 강함","순찰과 상황 판단","building:6",1);
            Person(host,people[1],"local:traveler","소율",28,"여행 상인","호기심이 많고 사교적","교역과 길 찾기","building:9",0);
            for(int i=0;i<AddedResidents;i++)
            {
                var b=TownLayout.Buildings[i/2];var home=new GridPos(b.X+b.Width/2-(i%2),b.Y-1);
                string id="local:villager:"+N(i+1);
                var e=AgentVillageScenario.AddAgent(host,id,"resident",home,Work[i]);people[i+2]=e;
                Person(host,e,id,Names[i],Ages[i],Jobs[i],Traits[i],Skills[i],"building:"+N(i/2),i);
                var s=w.Components.Store<AgentState>().Get(e);s.DecisionInterval=3+i%3;s.SenseRadius=6+i%5;
                w.Components.Store<Movement>().Get(e).MilliTilesPerTick=350+(i%4)*80;
            }
            for(int i=0;i<people.Length;i++)
            {
                var state=w.Components.Store<NarrativeState>().Get(people[i]);
                var partner=w.Components.Store<NarrativeState>().Get(people[(i+1)%people.Length]);
                state.Relations[partner.CharacterId]=new Relation { Affection=40+i%5*8,Trust=55+i%4*10,Hostility=0,Fear=5 };
            }
            foreach(var kv in w.Components.Store<AgentState>().Ordered()) if(kv.Value.Role=="gate")
            {
                var p=Profile("gate:central","gate","광장 통행문");p.Attributes["object.owner_id"]="community";
                p.Attributes["object.purpose"]="통행 요청 허가·거절";p.Attributes["object.material"]="wood/iron";
                p.Attributes["object.condition"]="100";w.Components.Store<ObjectProfile>().Set(kv.Key,p);break;
            }
            string[] labels={"지윤·태석의 집","하린·도현의 집","서연·민호의 집","유진·준서의 집","수아·현우의 집","은채·시우의 집","나래·건우의 집","다은·정우의 집","대장간","나그네 여관","마을회관","곡물 헛간"};
            for(int i=0;i<TownLayout.Buildings.Count;i++)
            {
                var b=TownLayout.Buildings[i];string owner=i<8 ? "local:villager:"+N(i*2+1) : i==8 ? "local:villager:4" : i==9 ? "local:villager:5" : i==11 ? "local:villager:1" : "community";
                var e=Scenery(host,"building:"+N(i),"building",labels[i],new GridPos(b.X+b.Width/2,b.Y-1),b.X+(b.Width-1)*.5f,b.Y+(b.Depth-1)*.5f,b.Width,b.Depth,b.Kind=="hall" ? 8.6f : b.Kind=="inn" ? 4.9f : 4.2f,owner,b.Kind,"stone/wood");
                w.Components.Store<ObjectProfile>().Get(e).Attributes["object.capacity"]=i<8 ? "2" : i==9 ? "8" : "12";
            }
            for(int i=0;i<TownLayout.Trees.Count;i++)
            {
                var t=TownLayout.Trees[i];GridPos anchor=new GridPos(t.X+1,t.Y);
                if(w.GetRegion("main").IsBlocked(anchor)) anchor=new GridPos(t.X-1,t.Y);
                Scenery(host,"tree:"+N(i),"tree","소나무 "+N(i+1),anchor,t.X,t.Y,2.2f,2.2f,4.4f,"community","그늘과 경관","wood");
            }
            Scenery(host,"water:pond","water","서쪽 연못",new GridPos(10,10),6,8,9,7,.08f,"community","용수와 휴식","water");
            Scenery(host,"field:grain","field","공동 곡물밭",new GridPos(33,4),30.5f,5,6,7,.4f,"local:villager:1","곡물 재배","soil/wheat");
        }
    }
}
