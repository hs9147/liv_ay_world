using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Math;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Spatial
{
    public sealed class PathResult
    {
        public bool Found;
        public List<GridPos> Path = new List<GridPos>();
        public int Cost;
        /// <summary>노드 예산 초과로 중단됨 (KR-6). Found=false와 구분.</summary>
        public bool BudgetExhausted;
    }

    /// <summary>
    /// 정수 A* (Grid2D, 4방향, 비용 1/타일). 결정론:
    /// 우선순위 키 = (F << 24) | (Y << 12) | X — 동일 F의 타이브레이크까지 전순서.
    /// 좌표 상한 4096(스키마 world-spec의 region 최대 크기)이 12비트에 부합한다.
    /// </summary>
    public static class GridPathfinder
    {
        public const int DefaultNodeBudget = 65_536;

        public static PathResult FindPath(Region region, GridPos from, GridPos to,
            int nodeBudget = DefaultNodeBudget,Func<GridPos,bool>? additionalBlocked=null)
        {
            var result = new PathResult();
            if (!region.InBounds(from) || !region.InBounds(to)
                || region.IsBlocked(from) || region.IsBlocked(to) || (additionalBlocked?.Invoke(to) ?? false))
                return result;

            if (from == to)
            {
                result.Found = true;
                result.Path.Add(from);
                return result;
            }

            int width = region.Width;
            int Index(GridPos p) => p.Y * width + p.X;
            long Key(int f, GridPos p) => ((long)f << 24) | ((long)p.Y << 12) | (uint)p.X;
            GridPos FromKey(long key) => new GridPos((int)(key & 0xFFF), (int)((key >> 12) & 0xFFF));

            var open = new SortedSet<long>();
            var gScore = new Dictionary<int, int>();
            var cameFrom = new Dictionary<int, GridPos>();
            var closed = new HashSet<int>();

            gScore[Index(from)] = 0;
            open.Add(Key(from.ManhattanTo(to), from));

            int expanded = 0;
            Span<(int dx, int dy)> dirs = stackalloc (int, int)[]
                { (1, 0), (-1, 0), (0, 1), (0, -1) };   // 순서 고정 (결정론)

            while (open.Count > 0)
            {
                if (++expanded > nodeBudget)
                {
                    result.BudgetExhausted = true;
                    return result;
                }

                long minKey = open.Min;
                open.Remove(minKey);
                var current = FromKey(minKey);
                int currentIdx = Index(current);
                if (!closed.Add(currentIdx))
                    continue;

                if (current == to)
                {
                    // 경로 재구성
                    var path = new List<GridPos> { current };
                    var walk = current;
                    while (cameFrom.TryGetValue(Index(walk), out var prev))
                    {
                        path.Add(prev);
                        walk = prev;
                    }
                    path.Reverse();
                    result.Found = true;
                    result.Path = path;
                    result.Cost = gScore[currentIdx];
                    return result;
                }

                int g = gScore[currentIdx];
                for (int i = 0; i < dirs.Length; i++)
                {
                    var next = new GridPos(current.X + dirs[i].dx, current.Y + dirs[i].dy);
                    if (!region.InBounds(next) || (region.IsBlocked(next) || (additionalBlocked?.Invoke(next) ?? false)))
                        continue;
                    int nextIdx = Index(next);
                    if (closed.Contains(nextIdx))
                        continue;
                    int tentative = g + 1;
                    if (gScore.TryGetValue(nextIdx, out var known) && known <= tentative)
                        continue;

                    if (gScore.TryGetValue(nextIdx, out var old))
                        open.Remove(Key(old + next.ManhattanTo(to), next));
                    gScore[nextIdx] = tentative;
                    cameFrom[nextIdx] = current;
                    open.Add(Key(tentative + next.ManhattanTo(to), next));
                }
            }

            return result;
        }
    }
}
