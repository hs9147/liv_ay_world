using System.Collections.Generic;
using System.IO;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Kernel.View;
using LivAy.World.Kernel.WorldModel;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LivAy.World.View.Unity2D
{
    /// <summary>
    /// View Plane의 진입점 (설계서 §9.2). WorldHost 수명을 소유하고 Tick 레이트를
    /// 결정한다 — 커널은 벽시계를 알지 않는다.
    /// IViewProjection 구현: 커널로부터 단방향 푸시만 받는다 (D-13 가드레일 2).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldViewRoot : MonoBehaviour, IViewProjection
    {
        [Header("World")]
        [Tooltip("WorldSpec JSON 경로. 비우면 아래 값으로 데모 월드를 생성한다.\n" +
                 "상대 경로는 StreamingAssets 기준")]
        public string WorldSpecPath = "";
        [Tooltip("데모 월드 크기 (타일)")]
        public int Width = 24;
        public int Height = 24;
        public float CellSize = 1f;
        public ulong Seed = 1234;

        [Header("Simulation")]
        [Range(1, 60)] public int TicksPerSecond = 15;
        [Tooltip("화면 보간 속도 (타일/초). 논리 이동과 독립")]
        public float InterpolationSpeed = 6f;

        [Header("Scene refs")]
        public Tilemap GroundTilemap;
        public Tilemap BlockedTilemap;
        public Transform EntityRoot;

        [Header("Asset Profile")]
        [Tooltip("논리 AssetId → Sprite 매핑. 비우면 태그 기반 색상 사각형으로 폴백한다.")]
        public AssetProfile AssetProfile;
        [Tooltip("생성한 3D 모델 Profile. 비우면 Resources/LivAyAgentModels를 사용한다.")]
        public ModelAssetProfile ModelProfile;
        public bool Prefer3DModels = true;

        public WorldHost Host { get; private set; }
        public string CurrentRegionId { get; private set; } = "main";
        public WorldMode Mode { get; private set; } = WorldMode.Play;
        public long Tick { get; private set; }
        public int VisibleEntityCount => _binder?.LiveCount ?? 0;
        public int VisibleModelCount => _binder?.ModelCount ?? 0;
        public bool ModelsActive => _binder?.HasModelProfile ?? false;
        public string SelectedEntityId { get; private set; }
        /// <summary>앱 셸이 사용자 제어권 획득을 연결한다. View는 Plugin 타입을 모른다.</summary>
        public System.Func<LivAy.World.Kernel.Ecs.EntityId, CommandResult> RequestPlayerControl;
        public System.Func<LivAy.World.Kernel.Ecs.EntityId, GridPos, CommandResult> RequestPlayerMove;
        public System.Func<bool> PointerOverOverlay;

        private EntityViewBinder _binder;
        private TilemapSync _tilemap;
        private float _tickAccumulator;
        private int _cmdCounter;
        private readonly List<string> _recentEvents = new List<string>();

        public IReadOnlyList<string> RecentEvents => _recentEvents;

        private void Awake()
        {
            if (Prefer3DModels && ModelProfile == null) ModelProfile = Resources.Load<ModelAssetProfile>("LivAyAgentModels");
            _binder = new EntityViewBinder(EntityRoot != null ? EntityRoot : transform, AssetProfile,
                Prefer3DModels ? ModelProfile : null,CellSize);
            if (GroundTilemap != null && BlockedTilemap != null)
                _tilemap = new TilemapSync(GroundTilemap, BlockedTilemap);

            Host = string.IsNullOrEmpty(WorldSpecPath) ? BuildDemoHost() : BuildSpecHost();
            Host.AttachView(this);   // Attach 시 전량 1회 푸시
        }

        /// <summary>
        /// WorldSpec 파일로 월드를 만든다. Spec은 지형만 담으므로 엔티티는 없다 —
        /// 엔티티는 Command로 들어온다 (기획서 §2.1: 데이터가 원본).
        /// </summary>
        private WorldHost BuildSpecHost()
        {
            string path = Path.IsPathRooted(WorldSpecPath)
                ? WorldSpecPath
                : Path.Combine(Application.streamingAssetsPath, WorldSpecPath);

            var runtime = WorldSpecLoader.Load(path);
            foreach (var regionId in runtime.World.Regions.Keys)
            {
                CurrentRegionId = regionId;   // SortedDictionary — 첫 Region이 결정적으로 정해진다
                break;
            }
            return new WorldHost(runtime);
        }

        private void OnDestroy() => Host?.DetachView();

        public void SetCellSize(float size) { CellSize=size;if(_binder!=null) _binder.CellSize=size; }

        public void LoadWorld(WorldHost host)
        {
            Host?.DetachView();
            Host = host;
            SelectedEntityId = null;
            _tickAccumulator = 0f;
            _recentEvents.Clear();
            foreach (var id in host.Live.World.Regions.Keys) { CurrentRegionId = id; break; }
            Host.AttachView(this);
        }

        private void Update()
        {
            if (Mode == WorldMode.Play)
            {
                _tickAccumulator += Time.deltaTime;
                float tickInterval = 1f / TicksPerSecond;
                // 프레임 드랍 시 몰아치기 방지 — 최대 3틱/프레임
                int budget = 3;
                while (_tickAccumulator >= tickInterval && budget-- > 0)
                {
                    _tickAccumulator -= tickInterval;
                    Host.RunTick();
                }
            }
            _binder.Interpolate(Time.deltaTime, InterpolationSpeed);
        }

        // ── IViewProjection (Kernel → View 단방향) ──

        public void OnWorldLoaded(WorldViewSnapshot snapshot)
        {
            Tick = snapshot.Tick;
            _binder.Clear();
            foreach (var region in snapshot.Regions)
            {
                if (region.RegionId != CurrentRegionId)
                    continue;
                _tilemap?.Apply(region);
            }
            foreach (var entity in snapshot.Entities)
                if (entity.RegionId == CurrentRegionId)
                    _binder.Apply(entity);
        }

        public void OnTickAdvanced(long tick, IReadOnlyList<WorldEventDto> events)
        {
            Tick = tick;
            for (int i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Type == "ENTITY_MOVED" || e.Type == "ENTITY_SPAWNED" || e.Type == "PROPERTY_CHANGED")
                    RefreshEntity(e.Source);
                else if (e.Type == "ENTITY_DESTROYED" && e.Source != null)
                    _binder.Remove(e.Source);

                _recentEvents.Add($"[{tick}] {e.Type} {e.Source}");
            }
            if (_recentEvents.Count > 40)
                _recentEvents.RemoveRange(0, _recentEvents.Count - 40);
        }

        public void OnChangeSetApplied(ChangeSetViewDto changeSet)
        {
            foreach (var region in changeSet.ChangedRegions)
                if (region.RegionId == CurrentRegionId)
                    _tilemap?.Apply(region);
            foreach (var entity in changeSet.Created)
                if (entity.RegionId == CurrentRegionId)
                    _binder.Apply(entity);
            foreach (var entity in changeSet.Updated)
                if (entity.RegionId == CurrentRegionId)
                    _binder.Apply(entity);
            foreach (var id in changeSet.Destroyed)
                _binder.Remove(id);

            _recentEvents.Add($"[commit] {changeSet.ChangeSetId} " +
                $"+{changeSet.Created.Length} ~{changeSet.Updated.Length} -{changeSet.Destroyed.Length}");
        }

        public void OnModeChanged(int mode)
        {
            Mode = (WorldMode)mode;
            _tickAccumulator = 0f;
        }

        // ── View → Kernel (Command 발행만) ──

        public void Select(string entityId) => SelectedEntityId = entityId;

        public string PickAt(Vector3 scenePos) => _binder.PickNearest(scenePos, 0.7f);
        public string PickAtRay(Ray ray, Vector3 groundPoint) => _binder.PickRay(ray) ?? PickAt(groundPoint);

        public CommandResult SubmitMove(string entityId, Vector2Int target)
        {
            if (!LivAy.World.Kernel.Ecs.EntityId.TryParse(entityId, out var id))
                return CommandResult.Fail("view", ErrorCodes.InvalidArgs, $"bad entity id: {entityId}");

            if (RequestPlayerMove != null) return RequestPlayerMove(id, new GridPos(target.x,target.y));

            if (RequestPlayerControl != null)
            {
                var control = RequestPlayerControl(id);
                if (control.Status != CommandStatus.Success) return control;
            }

            return Host.SubmitPlayCommand(new CommandEnvelope
            {
                CommandId = $"view_{++_cmdCounter}",
                Type = CoreCommands.MoveEntity,
                Source = new ActorRef(ActorKind.User, "player"),
                Payload = new MoveEntityPayload
                {
                    Entity = id,
                    Target = new GridPos(target.x, target.y),
                },
            }, new ExecScope(new ActorRef(ActorKind.User, "player"), "trace-view"));
        }

        public void ToggleMode()
        {
            if (Mode == WorldMode.Play)
                Host.EnterEditMode();
            else
                Host.EnterPlayMode();
        }

        private void RefreshEntity(string entityId)
        {
            if (entityId == null
                || !LivAy.World.Kernel.Ecs.EntityId.TryParse(entityId, out var id))
                return;
            var dto = ViewProjector.Entity(Host.Live.World, id);
            if (dto != null && dto.RegionId == CurrentRegionId)
                _binder.Apply(dto);
        }

        /// <summary>
        /// 데모 월드 구성. WorldSpec JSON 로딩은 Headless CLI가 담당하며,
        /// Unity 측 로더는 State Hash 대조 단계에서 추가한다.
        /// </summary>
        private WorldHost BuildDemoHost()
        {
            var runtime = KernelBootstrap.Create(new WorldMeta
            {
                WorldId = "unity_demo",
                Seed = Seed,
            });

            var region = new Region(CurrentRegionId, Width, Height);
            // 데모 장애물: 중앙 십자벽
            for (int y = 4; y < Height - 4; y++)
                region.SetBlocked(new GridPos(Width / 2, y), true);
            for (int x = 4; x < Width - 4; x++)
                region.SetBlocked(new GridPos(x, Height / 2), true);
            region.SetBlocked(new GridPos(Width / 2, Height / 2 + 2), false);   // 통로
            runtime.World.Regions.Add(region.RegionId, region);

            var host = new WorldHost(runtime);
            var scope = new ExecScope(new ActorRef(ActorKind.System, "bootstrap"), "trace-boot");

            SpawnDemo(runtime, scope, 2, 2, "npc", "civilian");
            SpawnDemo(runtime, scope, 3, 6, "npc", "guard");
            SpawnDemo(runtime, scope, Width - 3, Height - 3, "prop");

            return host;
        }

        private static void SpawnDemo(KernelRuntime runtime, ExecScope scope,
            int x, int y, params string[] tags)
        {
            runtime.Bus.Execute(new CommandEnvelope
            {
                CommandId = $"boot_{x}_{y}",
                Type = CoreCommands.SpawnEntity,
                Source = scope.Actor,
                Payload = new SpawnEntityPayload
                {
                    RegionId = "main",
                    Pos = new GridPos(x, y),
                    Components =
                    {
                        new Movement { MilliTilesPerTick = 400 },
                        new Tags { Values = new List<string>(tags) },
                    },
                },
            }, scope);
        }
    }
}
