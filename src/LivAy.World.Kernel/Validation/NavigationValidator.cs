using System.Collections.Generic;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Validation
{
    /// <summary>
    /// 플레이 가능성 검사 (기획서 §6.8). Agent가 만든 월드가 구조적으로는 유효해도
    /// 갈 수 없는 구역이나 갇힌 엔티티를 만들 수 있으므로, 연결성을 별도로 본다.
    ///
    /// 판정은 전부 Warning이다 — 고립 구역 자체가 잘못된 설계는 아니므로 Commit을
    /// 막지 않고, Agent의 Evaluator와 사용자가 판단하도록 보고만 한다.
    /// </summary>
    public sealed class NavigationValidator : IValidator
    {
        public const string IsolatedRegionCode = "NAV_ISOLATED_AREA";
        public const string UnreachableEntityCode = "NAV_ENTITY_UNREACHABLE";
        public const string TrappedEntityCode = "NAV_ENTITY_TRAPPED";

        /// <summary>보고 상한. 넘으면 요약 1건으로 대체한다 — 무한정 쏟아내지 않는다.</summary>
        public const int MaxIssuesPerKind = 10;

        public string Id => "nav.connectivity";
        public ValidationScope Scope => ValidationScope.Navigation;

        public void Run(WorldState world, ValidationReport report)
        {
            var positions = world.Components.Store<GridPosition>();

            foreach (var kv in world.Regions)
            {
                var region = kv.Value;
                var labels = LabelComponents(region, out int componentCount, out int mainLabel);
                if (componentCount == 0)
                    continue;

                ReportIsolatedAreas(region, labels, componentCount, mainLabel, report);
                ReportEntities(world, region, labels, mainLabel, positions, report);
            }
        }

        /// <summary>
        /// 통과 가능 셀을 연결 요소로 라벨링한다 (행 우선 4방향 BFS — 결정론).
        /// 반환 배열: -1 = 차단, 0.. = 연결 요소 번호. mainLabel은 가장 큰 요소.
        /// </summary>
        private static int[] LabelComponents(Region region, out int componentCount, out int mainLabel)
        {
            int width = region.Width, height = region.Height;
            var labels = new int[width * height];
            for (int i = 0; i < labels.Length; i++)
                labels[i] = -1;

            var queue = new Queue<int>();
            int label = 0, bestSize = 0;
            mainLabel = -1;

            for (int start = 0; start < labels.Length; start++)
            {
                if (labels[start] != -1)
                    continue;
                if (region.IsBlocked(new GridPos(start % width, start / width)))
                    continue;

                int size = 0;
                labels[start] = label;
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int index = queue.Dequeue();
                    size++;
                    int x = index % width, y = index / width;
                    // 방향 순서 고정 (KR-4)
                    TryVisit(region, labels, queue, x + 1, y, label);
                    TryVisit(region, labels, queue, x - 1, y, label);
                    TryVisit(region, labels, queue, x, y + 1, label);
                    TryVisit(region, labels, queue, x, y - 1, label);
                }

                if (size > bestSize)
                {
                    bestSize = size;
                    mainLabel = label;
                }
                label++;
            }

            componentCount = label;
            return labels;
        }

        private static void TryVisit(Region region, int[] labels, Queue<int> queue,
            int x, int y, int label)
        {
            var pos = new GridPos(x, y);
            if (!region.InBounds(pos) || region.IsBlocked(pos))
                return;
            int index = y * region.Width + x;
            if (labels[index] != -1)
                return;
            labels[index] = label;
            queue.Enqueue(index);
        }

        private static void ReportIsolatedAreas(Region region, int[] labels,
            int componentCount, int mainLabel, ValidationReport report)
        {
            if (componentCount <= 1)
                return;

            var sizes = new int[componentCount];
            var samples = new GridPos[componentCount];
            var hasSample = new bool[componentCount];
            for (int i = 0; i < labels.Length; i++)
            {
                int label = labels[i];
                if (label < 0) continue;
                sizes[label]++;
                if (!hasSample[label])
                {
                    samples[label] = new GridPos(i % region.Width, i / region.Width);
                    hasSample[label] = true;
                }
            }

            int reported = 0;
            for (int label = 0; label < componentCount; label++)
            {
                if (label == mainLabel)
                    continue;
                if (reported++ >= MaxIssuesPerKind)
                {
                    report.Issues.Add(new ValidationIssue
                    {
                        ValidatorId = "nav.connectivity",
                        Severity = IssueSeverity.Info,
                        Code = IsolatedRegionCode,
                        Message = $"{region.RegionId}: 고립 구역 {componentCount - 1}개 중 " +
                            $"{MaxIssuesPerKind}개만 보고했다",
                        RegionId = region.RegionId,
                    });
                    return;
                }
                report.Issues.Add(new ValidationIssue
                {
                    ValidatorId = "nav.connectivity",
                    Severity = IssueSeverity.Warning,
                    Code = IsolatedRegionCode,
                    Message = $"{region.RegionId}: 주 구역에서 도달 불가한 영역 " +
                        $"{sizes[label]}칸 (예: {samples[label]})",
                    RegionId = region.RegionId,
                });
            }
        }

        private static void ReportEntities(WorldState world, Region region, int[] labels,
            int mainLabel, ComponentStore<GridPosition> positions, ValidationReport report)
        {
            int unreachable = 0, trapped = 0;

            foreach (var kv in positions.Ordered())
            {
                var gp = kv.Value;
                if (gp.RegionId != region.RegionId || !region.InBounds(gp.Value))
                    continue;

                int label = labels[gp.Value.Y * region.Width + gp.Value.X];

                // 차단 셀 위 — 이동 자체가 불가능하다 (WorldValidator가 Error로 별도 보고)
                if (label < 0)
                {
                    if (trapped++ < MaxIssuesPerKind)
                        report.Issues.Add(new ValidationIssue
                        {
                            ValidatorId = "nav.connectivity",
                            Severity = IssueSeverity.Warning,
                            Code = TrappedEntityCode,
                            Message = $"{kv.Key}: 통과 불가 셀 {gp.Value}에 있어 이동할 수 없다",
                            Entity = kv.Key,
                            RegionId = region.RegionId,
                        });
                    continue;
                }

                if (label != mainLabel && unreachable++ < MaxIssuesPerKind)
                    report.Issues.Add(new ValidationIssue
                    {
                        ValidatorId = "nav.connectivity",
                        Severity = IssueSeverity.Warning,
                        Code = UnreachableEntityCode,
                        Message = $"{kv.Key}: {gp.Value}가 주 구역과 분리되어 있다",
                        Entity = kv.Key,
                        RegionId = region.RegionId,
                    });
            }
        }
    }

    /// <summary>
    /// 실행 중 이상 징후 검사 (기획서 §6.8). 성능 목표(§11) 초과를 경고한다.
    /// Error가 아닌 이유: 목표치 초과가 곧 잘못된 상태는 아니며, Commit을 막으면
    /// 대규모 월드를 만들 수 없다. 이벤트 폭주는 EventBus가 실행 시점에 이미 차단한다.
    /// </summary>
    public sealed class RuntimeValidator : IValidator
    {
        public const string EntityBudgetCode = "RUNTIME_ENTITY_BUDGET";

        private readonly int _activeWarnThreshold;

        public RuntimeValidator(int activeWarnThreshold = 1000)
        {
            _activeWarnThreshold = activeWarnThreshold;
        }

        public string Id => "runtime.budget";
        public ValidationScope Scope => ValidationScope.Runtime;

        public void Run(WorldState world, ValidationReport report)
        {
            int alive = world.Entities.AliveCount;
            if (alive > _activeWarnThreshold)
                report.Issues.Add(new ValidationIssue
                {
                    ValidatorId = Id,
                    Severity = IssueSeverity.Warning,
                    Code = EntityBudgetCode,
                    Message = $"활성 Entity {alive}개가 성능 목표 {_activeWarnThreshold}개를 초과한다",
                });
        }
    }
}
