using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Bootstrap;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Hashing;
using LivAy.World.Kernel.Validation;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Transactions
{
    public enum WorldMode { Play = 0, Edit = 1 }

    public sealed class TransactionHandle
    {
        public string TxId { get; }
        /// <summary>Agent 쓰기·Fast Simulation·Validation의 대상. Live는 불변.</summary>
        public KernelRuntime Staging { get; }
        public string SnapshotIdBefore { get; }

        /// <summary>
        /// Begin 시점 부모 Command Log의 길이 = 분기점. 분기 세계는 여기까지만 승계한다.
        /// 부모가 편집 중에도 진행하므로, 현재 길이를 쓰면 분기 이후 부모의 Command가
        /// 자식 로그에 섞여 Replay가 자식 세계를 재현하지 못한다.
        /// </summary>
        internal int ParentLogCutoff { get; }

        /// <summary>분기 발행 전용 — 원자 교체(Commit)를 허용하지 않는다.</summary>
        internal bool BranchOnly { get; }

        internal TransactionHandle(string txId, KernelRuntime staging, string snapshotIdBefore,
            int parentLogCutoff, bool branchOnly)
        {
            TxId = txId;
            Staging = staging;
            SnapshotIdBefore = snapshotIdBefore;
            ParentLogCutoff = parentLogCutoff;
            BranchOnly = branchOnly;
        }
    }

    public sealed class ChangeSet
    {
        public string ChangeSetId = "";
        public List<EntityId> Created { get; } = new List<EntityId>();
        public List<EntityId> Destroyed { get; } = new List<EntityId>();
        public List<EntityId> Updated { get; } = new List<EntityId>();
        public List<string> ChangedGlobalKeys { get; } = new List<string>();
        public List<string> ChangedRegions { get; } = new List<string>();
        public string SnapshotIdBefore = "";
        public string SnapshotIdAfter = "";
    }

    public sealed class TxBeginResult
    {
        public bool Ok;
        public string? ErrorCode;
        public TransactionHandle? Tx;
    }

    public sealed class CommitResult
    {
        public bool Committed;
        public string? ErrorCode;
        public ChangeSet? Changes;
        public ValidationReport? Validation;
    }

    /// <summary>
    /// 편집을 새 세계로 발행한 결과 (R-5 — "편집으로 세계가 증가한다").
    /// 부모는 그대로 살아 있으므로 ChangeSet 차분이 없다 — 자식은 차분이 아니라 세계다.
    /// </summary>
    public sealed class BranchResult
    {
        public bool Published;
        public string? ErrorCode;
        public ValidationReport? Validation;
        /// <summary>발행된 세계. 소유·목록화는 호출자(Control Plane) 소관이다.</summary>
        public WorldHost? Branch;
        /// <summary>분기점 = 부모의 Begin 시점 스냅샷 ID.</summary>
        public string ParentSnapshotId = "";
        public string BranchSnapshotId = "";
    }

    /// <summary>
    /// 프로세스 내 월드 1개의 소유자 (ADR-016).
    /// Play: Tick 진행 + 플레이어 입력. Agent는 읽기 전용.
    /// Edit: Tick 정지(View 소관). Agent 쓰기 Transaction은 Edit에서만.
    /// Staging = 커널 딥 클론 + 해시 동등성 검증 (D-05 개정: 직렬화 왕복은
    /// K-3 예산 초과 — 측정 근거). Commit = Validation → 원자 교체 → ChangeSet.
    /// </summary>
    public sealed class WorldHost
    {
        private ValidationService _validation;
        private int _txCounter;

        public KernelRuntime Live { get; private set; }
        public string WorldEpoch { get; private set; } = Guid.NewGuid().ToString("N");
        public event Action<WorldHost>? PreparingTick;
        public WorldMode Mode { get; private set; } = WorldMode.Play;
        /// <summary>원자 교체(<see cref="Commit"/>) 대상 Transaction. 한 번에 하나뿐이다.</summary>
        public TransactionHandle? ActiveTx { get; private set; }

        /// <summary>
        /// 열려 있는 분기 Transaction들. <b>여럿이 동시에 열릴 수 있다</b> — 편집으로 세계가
        /// 증가하므로 편집자 N명은 각자의 자식 세계를 낸다 (R-5). 한 미니스터의 편집이 다른
        /// 미니스터를 막을 이유가 없다. 부모는 Play를 유지하므로 서로 간섭하지 않는다.
        /// </summary>
        private readonly List<TransactionHandle> _openBranches = new List<TransactionHandle>();

        /// <summary>열려 있는 분기 Transaction 수.</summary>
        public int OpenBranchCount => _openBranches.Count;
        public ChangeSet? LastChangeSet { get; private set; }

        private readonly List<Plugins.IWorldPlugin> _plugins;

        /// <summary>
        /// Transaction Staging과 Commit 승격은 런타임을 재조립하므로, Host가 Plugin 목록을
        /// 소유해 모든 런타임에 동일하게 적용한다. 그러지 않으면 Commit 후 Plugin의
        /// System·Command·Validator가 조용히 사라진다.
        /// </summary>
        public WorldHost(KernelRuntime live, params Plugins.IWorldPlugin[] plugins)
        {
            _plugins = new List<Plugins.IWorldPlugin>(
                plugins ?? Array.Empty<Plugins.IWorldPlugin>());
            if (_plugins.Count > 0)
                live.LoadPlugins(_plugins.ToArray());
            Live = live;
            _validation = live.Validation;
        }

        /// <summary>
        /// Host를 만든 뒤에 Plugin을 설치한다 — <b>세계를 만든 쪽이 Plugin을 모를 때</b>
        /// 쓴다. Unity View는 Plugin 어셈블리를 참조하지 않으므로(D-13) 생성자에 넘길
        /// 것이 없고, 앱 셸이 나중에 이것으로 채운다.
        ///
        /// <b><c>Live.LoadPlugins</c>를 직접 부르면 안 된다.</b> 그쪽은 지금 런타임에만
        /// 넣으므로 Commit이 런타임을 재조립하는 순간 Plugin의 Command가 조용히 사라지고,
        /// Staging·분기 세계에는 처음부터 없다. 목록에 남겨야 모든 런타임이 같아진다.
        /// </summary>
        public void InstallPlugins(params Plugins.IWorldPlugin[] plugins)
        {
            if (plugins == null || plugins.Length == 0)
                return;
            // 이미 열린 Staging은 지금 목록으로 조립돼 있어 뒤늦은 설치가 닿지 않는다.
            // 조용히 갈리게 두는 대신 거절한다 — 갈린 세계는 Commit 때야 드러난다.
            if (ActiveTx != null || _openBranches.Count > 0)
                throw new Plugins.PluginLoadError("PLUGIN_LOAD_AFTER_TX", plugins[0].Manifest.Id,
                    "열려 있는 Transaction이 있는 동안에는 Plugin을 설치할 수 없다");
            Live.LoadPlugins(plugins);
            _plugins.AddRange(plugins);
        }

        /// <summary>Commit 게이트가 쓰는 검증기 집합 (Core + Plugin Validator).</summary>
        public ValidationService Validation => _validation;

        // ── View Contract (설계서 §9.1) — 단방향 푸시 ──

        private View.IViewProjection? _view;
        private long _lastPushedEventSeq;

        /// <summary>View를 연결하고 현재 상태를 1회 전량 푸시한다.</summary>
        public void AttachView(View.IViewProjection view)
        {
            _view = view;
            _lastPushedEventSeq = Live.World.EventSeq;
            view.OnWorldLoaded(View.ViewProjector.Snapshot(Live.World));
            view.OnModeChanged((int)Mode);
        }

        public void DetachView() => _view = null;

        /// <summary>
        /// Play 모드 Tick 1회 실행 후 신규 이벤트를 View에 푸시한다.
        /// Edit 모드에서는 세계가 멈추므로 아무 일도 하지 않는다 — Live를 진행시키면
        /// Commit의 원자 교체(<c>Live = promoted</c>)가 그 진행을 되감는다.
        /// </summary>
        public void RunTick()
        {
            if (Mode == WorldMode.Edit)
                return;

            PreparingTick?.Invoke(this);
            Live.Simulator.RunTick();
            if (_view == null)
                return;

            var events = new List<View.WorldEventDto>();
            foreach (var e in Live.World.Events.All())
                if (e.Seq > _lastPushedEventSeq)
                    events.Add(View.ViewProjector.Event(e));
            _lastPushedEventSeq = Live.World.EventSeq;
            _view.OnTickAdvanced(Live.World.Tick, events);
        }

        // ── 모드 전환 ──

        public void EnterEditMode()
        {
            if (Mode == WorldMode.Edit)
                return;
            // Play 큐의 미처리 입력은 flush 후 전환 (설계서 §5.1)
            if (Live.Simulator.PendingCommandCount > 0)
                RunTick();
            Mode = WorldMode.Edit;
            _view?.OnModeChanged((int)Mode);
        }

        public (bool Ok, string? ErrorCode) EnterPlayMode()
        {
            if (ActiveTx != null)
                return (false, ErrorCodes.TxAlreadyActive);
            Mode = WorldMode.Play;
            _view?.OnModeChanged((int)Mode);
            return (true, null);
        }

        /// <summary>플레이어 입력 경로. Edit 모드 중에는 거절한다 (ADR-016).</summary>
        public CommandResult SubmitPlayCommand(CommandEnvelope cmd, ExecScope scope)
        {
            if (Mode == WorldMode.Edit)
                return CommandResult.Fail(cmd.CommandId, ErrorCodes.WorldInEditMode,
                    "Edit 모드 중에는 플레이어 Command를 받지 않는다");
            Live.Simulator.Submit(cmd, scope);
            return CommandResult.Ok(cmd.CommandId);
        }

        // ── Transaction ──

        public TxBeginResult Begin()
        {
            if (Mode != WorldMode.Edit)
                return new TxBeginResult { Ok = false, ErrorCode = ErrorCodes.EditModeRequired };
            return BeginCore(branchOnly: false);
        }

        /// <summary>
        /// 분기 발행 전용 Transaction. <b>Edit 모드를 요구하지 않는다</b> — 부모는 Play를
        /// 유지하고 계속 Tick하므로 그 안의 비아토레는 편집 중에도 여행을 계속한다 (R-5).
        /// 원자 교체(<see cref="Commit"/>)는 이 Transaction에 허용되지 않는다: 부모가 분기
        /// 이후 진행했으므로 교체하면 그 진행이 사라진다.
        /// </summary>
        public TxBeginResult BeginBranch() => BeginCore(branchOnly: true);

        private TxBeginResult BeginCore(bool branchOnly)
        {
            // 교체 Tx는 배타다 (Live를 통째 바꾼다). 분기 Tx는 서로 간섭하지 않으므로
            // 여럿이 열릴 수 있고, 교체 Tx가 열려 있어도 분기는 낼 수 있다 —
            // 분기는 자기 시점의 사본과 이력만 쓴다.
            if (!branchOnly && ActiveTx != null)
                return new TxBeginResult { Ok = false, ErrorCode = ErrorCodes.TxAlreadyActive };

            ulong liveHash = Live.World.ComputeStateHash();
            var stagingWorld = Live.World.Clone();
            if (stagingWorld.ComputeStateHash() != liveHash)
                throw new InvalidOperationException(
                    "staging clone 정합성 실패 — Component.Clone/Hash 구현 누락 의심 (D-05)");

            // 분기는 새 세계다 — 방문자(비아토레)는 따라오지 않는다. 정합성 검사 뒤에
            // 제거하므로 D-05 클론 검증은 그대로 유지된다.
            if (branchOnly)
                VisitorPresence.StripFrom(stagingWorld);

            var staging = KernelBootstrap.CreateAround(stagingWorld, isStaging: true);
            if (_plugins.Count > 0)
                staging.LoadPlugins(_plugins.ToArray());
            var tx = new TransactionHandle(
                $"tx_{++_txCounter}",
                staging,
                $"snap_{Live.World.Tick}_{liveHash:x8}",
                Live.Bus.ExecutedLog.Count,
                branchOnly);
            if (branchOnly)
                _openBranches.Add(tx);
            else
                ActiveTx = tx;
            return new TxBeginResult { Ok = true, Tx = tx };
        }

        public CommitResult Commit(TransactionHandle tx)
        {
            // 분기 Tx는 목록에 있으므로 "없다"가 아니라 "허용되지 않는다"로 답한다
            if (_openBranches.Contains(tx))
                return new CommitResult { Committed = false, ErrorCode = ErrorCodes.TxBranchOnly };
            if (ActiveTx == null || !ReferenceEquals(ActiveTx, tx))
                return new CommitResult { Committed = false, ErrorCode = ErrorCodes.TxNotFound };

            // 1) Commit 전 최종 Validation (error 있으면 거절 — Tx는 유지, Harness가 rollback/replan 결정)
            var report = tx.Staging.Validation.Run(tx.Staging.World,
                ValidationScope.World, ValidationScope.Navigation);
            if (!report.Passed)
                return new CommitResult
                {
                    Committed = false,
                    ErrorCode = ErrorCodes.ValidationFailed,
                    Validation = report,
                };

            // 2) ChangeSet = 정렬 순회 diff (D-05 개정: 이벤트 링버퍼 유한 → 로그 유래는 누락 위험)
            var changes = DiffChangeSet(Live.World, tx.Staging.World);
            changes.SnapshotIdBefore = tx.SnapshotIdBefore;
            changes.SnapshotIdAfter =
                $"snap_{tx.Staging.World.Tick}_{tx.Staging.World.ComputeStateHash():x8}";
            changes.ChangeSetId = $"chg_{tx.TxId}";

            // 3) 원자 교체 — Staging 런타임을 비스테이징으로 재조립, Command Log 이력 승계
            var promoted = KernelBootstrap.CreateAround(tx.Staging.World, isStaging: false);
            if (_plugins.Count > 0)
                promoted.LoadPlugins(_plugins.ToArray());
            promoted.Bus.ImportExecutedLog(Live.Bus.ExecutedLog);
            promoted.Bus.ImportExecutedLog(tx.Staging.Bus.ExecutedLog);
            Live = promoted;
            WorldEpoch = Guid.NewGuid().ToString("N");
            _validation = promoted.Validation;
            ActiveTx = null;
            LastChangeSet = changes;

            // View에는 전체 리로드가 아니라 ChangeSet 차분을 전달한다 (설계서 §5.2)
            _lastPushedEventSeq = Live.World.EventSeq;
            _view?.OnChangeSetApplied(View.ViewProjector.ChangeSet(Live.World, changes));

            return new CommitResult { Committed = true, Changes = changes, Validation = report };
        }

        /// <summary>
        /// 편집을 <b>새 세계로 발행</b>한다 (R-5). Commit과 달리 부모를 덮어쓰지 않는다 —
        /// <c>Live</c>·Mode·View 모두 그대로이고, 부모에 있는 비아토레는 계속 여행한다.
        /// 발행된 세계의 소유·목록화·이동 허용은 호출자(Control Plane) 소관이다.
        /// </summary>
        /// <param name="branchWorldId">
        /// 발행될 세계의 이름. **호출자가 짓는다** — 소유·목록화가 호출자 소관이기 때문이다.
        /// 비워 두면 부모와 같은 이름의 세계가 둘이 되고, 그러면 레지스트리·보고 커서가
        /// 한 문서를 공유해 서로를 밀어낸다. 그래서 필수 인자다.
        /// </param>
        public BranchResult PublishAsBranch(TransactionHandle tx, string branchWorldId)
        {
            if (!_openBranches.Contains(tx) && !ReferenceEquals(ActiveTx, tx))
                return new BranchResult { Published = false, ErrorCode = ErrorCodes.TxNotFound };
            if (string.IsNullOrEmpty(branchWorldId))
                return new BranchResult { Published = false, ErrorCode = ErrorCodes.BranchIdRequired };
            if (branchWorldId == Live.World.Meta.WorldId)
                return new BranchResult { Published = false, ErrorCode = ErrorCodes.BranchIdRequired };

            var report = tx.Staging.Validation.Run(tx.Staging.World,
                ValidationScope.World, ValidationScope.Navigation);
            if (!report.Passed)
                return new BranchResult
                {
                    Published = false,
                    ErrorCode = ErrorCodes.ValidationFailed,
                    Validation = report,
                };

            // 이름을 먼저 붙인다 — 이 값이 StateHash에 들어가므로 아래 BranchSnapshotId가
            // 부모와 갈린다. 계보(ParentWorldId)는 해시에 들어가지 않는다(WorldMeta 참조).
            tx.Staging.World.Meta.ParentWorldId = Live.World.Meta.WorldId;
            tx.Staging.World.Meta.WorldId = branchWorldId;

            // Plugin은 아래 WorldHost 생성자가 적재한다 (이중 적재 금지)
            var branchRuntime = KernelBootstrap.CreateAround(tx.Staging.World, isStaging: false);

            // 분기점까지의 부모 이력 + 편집 이력. 분기 이후 부모의 Command는 자식 것이 아니다.
            // 부모가 그사이 원자 교체를 했어도 앞쪽 ParentLogCutoff개는 같은 항목이다 —
            // Commit이 부모 로그를 먼저 import하므로 prefix가 보존된다. 테스트
            // "분기: 부모의 원자 교체를 건너서도 분기점 이력 승계"가 이 순서를 지킨다.
            var inherited = new List<CommandEnvelope>(tx.ParentLogCutoff);
            for (int i = 0; i < tx.ParentLogCutoff; i++)
                inherited.Add(Live.Bus.ExecutedLog[i]);
            branchRuntime.Bus.ImportExecutedLog(inherited);
            branchRuntime.Bus.ImportExecutedLog(tx.Staging.Bus.ExecutedLog);

            // 부모는 무변경 — Live·_validation·_view 손대지 않는다
            if (!_openBranches.Remove(tx))
                ActiveTx = null;

            return new BranchResult
            {
                Published = true,
                Validation = report,
                Branch = new WorldHost(branchRuntime, _plugins.ToArray()),
                ParentSnapshotId = tx.SnapshotIdBefore,
                BranchSnapshotId =
                    $"snap_{tx.Staging.World.Tick}_{tx.Staging.World.ComputeStateHash():x8}",
            };
        }

        public bool Rollback(TransactionHandle tx)
        {
            if (_openBranches.Remove(tx))
                return true;   // 분기 폐기. Live 무변경.
            if (ActiveTx == null || !ReferenceEquals(ActiveTx, tx))
                return false;
            ActiveTx = null;   // Staging 폐기. Live 무변경.
            return true;
        }

        // ── Diff ──

        private static ChangeSet DiffChangeSet(WorldState before, WorldState after)
        {
            var changes = new ChangeSet();

            var beforeHashes = EntityHashes(before);
            var afterHashes = EntityHashes(after);

            foreach (var kv in afterHashes)
            {
                if (!beforeHashes.TryGetValue(kv.Key, out var prev))
                    changes.Created.Add(kv.Key);
                else if (prev != kv.Value)
                    changes.Updated.Add(kv.Key);
            }
            foreach (var kv in beforeHashes)
                if (!afterHashes.ContainsKey(kv.Key))
                    changes.Destroyed.Add(kv.Key);

            changes.Created.Sort();
            changes.Updated.Sort();
            changes.Destroyed.Sort();

            foreach (var kv in after.Globals)
                if (!before.Globals.TryGetValue(kv.Key, out var prev) || prev != kv.Value)
                    changes.ChangedGlobalKeys.Add(kv.Key);
            foreach (var kv in before.Globals)
                if (!after.Globals.ContainsKey(kv.Key))
                    changes.ChangedGlobalKeys.Add(kv.Key);

            foreach (var kv in after.Regions)
            {
                if (!before.Regions.TryGetValue(kv.Key, out var prevRegion))
                {
                    changes.ChangedRegions.Add(kv.Key);
                    continue;
                }
                var a = prevRegion.ExportCollision();
                var b = kv.Value.ExportCollision();
                if (a.Length != b.Length) { changes.ChangedRegions.Add(kv.Key); continue; }
                for (int i = 0; i < a.Length; i++)
                    if (a[i] != b[i]) { changes.ChangedRegions.Add(kv.Key); break; }
            }

            return changes;
        }

        /// <summary>Entity별 결합 Component 해시. 양쪽 모두 Store 사전순·EntityId 오름차순이라 비교 가능.</summary>
        private static Dictionary<EntityId, ulong> EntityHashes(WorldState world)
        {
            var map = new Dictionary<EntityId, ulong>();
            foreach (var store in world.Components.Ordered())
            {
                foreach (var kv in store.OrderedBoxed())
                {
                    var h = new StateHasher();
                    h.Add(store.SchemaName);
                    kv.Value.HashInto(h);
                    map[kv.Key] = map.TryGetValue(kv.Key, out var cur)
                        ? (cur ^ h.Hash) * Fnv1a.Prime
                        : h.Hash;
                }
            }
            return map;
        }
    }
}
