#nullable disable
using LivAy.World.Plugin.Town;
using System.Text;
using LivAy.World.AgentRuntime;
using LivAy.World.Kernel.Commands;
using EntityId = LivAy.World.Kernel.Ecs.EntityId;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.View.Unity2D;
using UnityEngine;

namespace LivAy.World.Shell.Unity2D.Driver
{
    [RequireComponent(typeof(WorldViewRoot))]
    public sealed class EntityAgentDriver : MonoBehaviour
    {
        [Tooltip("별도 로컬 시연 세계로 시작한다. 기존 원격 장면과 함께 사용하지 않는다.")]
        public bool DemoVillage;
        public bool TownScale;
        public bool AllowPassage = true;
        public bool ShowAgents = true;
        private WorldViewRoot _root;
        private WorldHost _attached;
        private EntityAgentRuntime _runtime;
        private PlayerNavigation _navigation;
        private readonly StringBuilder _text = new StringBuilder();
        private GUIStyle _style;
        private int _controlSequence;

        private void Start()
        {
            _root = GetComponent<WorldViewRoot>();
            if(TownScale) { _root.SetCellSize(LivAy.World.Plugin.Village.VillagePlugin.CellMillimetres/1000f);_root.TicksPerSecond=LivAy.World.Plugin.Village.VillagePlugin.TickRate; }
            if (DemoVillage) _root.LoadWorld(AgentVillageScenario.CreateHost(AllowPassage,TownScale));
            if (TownScale && DemoVillage)
            {
                var prefab = Resources.Load<GameObject>("LivAyVillage");
                if (prefab != null)
                {
                    var village=Instantiate(prefab, _root.transform, false);
                    village.transform.localScale=new Vector3(_root.CellSize,_root.CellSize,1f);
                    if (_root.GroundTilemap != null) _root.GroundTilemap.gameObject.SetActive(false);
                    if (_root.BlockedTilemap != null) _root.BlockedTilemap.gameObject.SetActive(false);
                }
            }
            Attach();
        }

        private void Update()
        {
            if (_root != null && (_runtime == null || !ReferenceEquals(_attached, _root.Host))) Attach();
        }

        private void Attach()
        {
            _runtime?.Dispose();
            _navigation?.Dispose();
            _attached = _root.Host;
            _runtime = new EntityAgentRuntime(_attached);
            _root.RequestPlayerControl = TakeControl;
            if (TownScale) { _navigation = new PlayerNavigation(_attached); _root.RequestPlayerMove = _navigation.Navigate; }
        }

        private CommandResult TakeControl(EntityId entity)
        {
            if (!_attached.Live.World.Components.Store<AgentState>().Has(entity)) return CommandResult.Ok("control");
            var source = new ActorRef(ActorKind.User, "player");
            return _attached.SubmitPlayCommand(new CommandEnvelope
            {
                CommandId = "player_control_" + ++_controlSequence,
                Type = EntityAgentPlugin.TransferControl, Source = source,
                Payload = new AgentControlChange { Entity = entity, Controller = "player", ControllerId = "player",
                    LeaseUntilTick = _attached.Live.World.Tick + 30 },
            }, new ExecScope(source, "player-control"));
        }

        private void OnDisable()
        {
            _runtime?.Dispose(); _runtime = null;
            _navigation?.Dispose(); _navigation = null;
            if (_root != null) { _root.RequestPlayerControl = null; _root.RequestPlayerMove = null; }
        }

        private void OnGUI()
        {
            if (!ShowAgents || _attached == null) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 13, richText = false };
            _text.Clear(); _text.AppendLine("Town: left-click select / right-click walk / arrows pan / wheel zoom");
            int shown = 0;
            foreach (var kv in _attached.Live.World.Components.Store<AgentState>().Ordered())
            {
                if (shown++ >= 8) break;
                var s = kv.Value;
                string name=_attached.Live.World.Components.HasSchema("ObjectProfile") && _attached.Live.World.Components.Store<ObjectProfile>().TryGet(kv.Key,out var profile)
                    ? profile.Get("static.name",s.LogicalId) : s.LogicalId;
                _text.AppendLine($"{name}: {s.Controller} / {s.Goal} / {s.Action}");
            }
            GUI.Box(new Rect(8, 340, 650, 175), string.Empty);
            GUI.Label(new Rect(16, 344, 640, 165), _text.ToString(), _style);
        }
    }
}
