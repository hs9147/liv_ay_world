using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Kernel.Ecs;
using LivAy.World.Kernel.WorldModel;

namespace LivAy.World.Kernel.Validation
{
    public enum ValidationScope { Schema, World, Navigation, Runtime, Plugin }
    public enum IssueSeverity { Error, Warning, Info }

    public sealed class ValidationIssue
    {
        public string ValidatorId = "";
        public IssueSeverity Severity;
        public string Code = "";
        public string Message = "";
        public EntityId? Entity;
        public string? RegionId;
    }

    public sealed class ValidationReport
    {
        public List<ValidationIssue> Issues { get; } = new List<ValidationIssue>();

        public bool Passed
        {
            get
            {
                for (int i = 0; i < Issues.Count; i++)
                    if (Issues[i].Severity == IssueSeverity.Error)
                        return false;
                return true;
            }
        }
    }

    public interface IValidator
    {
        string Id { get; }
        ValidationScope Scope { get; }
        void Run(WorldState world, ValidationReport report);
    }

    public sealed class ValidationService
    {
        private readonly List<IValidator> _validators = new List<IValidator>();

        public ValidationReport? LastReport { get; private set; }

        public void Register(IValidator validator) => _validators.Add(validator);

        public IReadOnlyList<IValidator> Validators => _validators;

        /// <summary>
        /// scopes를 비우면 전체를 돌린다. 실행 순서는 등록 순서로 고정한다 —
        /// Issue 목록 순서가 결과 비교에 쓰이므로 흔들리면 안 된다.
        /// </summary>
        public ValidationReport Run(WorldState world, params ValidationScope[] scopes)
        {
            var report = new ValidationReport();
            for (int i = 0; i < _validators.Count; i++)
            {
                if (scopes.Length > 0 && Array.IndexOf(scopes, _validators[i].Scope) < 0)
                    continue;
                _validators[i].Run(world, report);
            }
            LastReport = report;
            return report;
        }
    }

    /// <summary>
    /// World scope: GridPosition의 Region 존재·경계·차단 셀 점유를 검사한다.
    /// Transaction Commit의 필수 게이트 (ADR-016).
    /// </summary>
    public sealed class WorldValidator : IValidator
    {
        public string Id => "world.grid_refs";
        public ValidationScope Scope => ValidationScope.World;

        public void Run(WorldState world, ValidationReport report)
        {
            foreach (var kv in world.Components.Store<GridPosition>().Ordered())
            {
                var gp = kv.Value;
                if (!world.Regions.TryGetValue(gp.RegionId, out var region))
                {
                    report.Issues.Add(new ValidationIssue
                    {
                        ValidatorId = Id, Severity = IssueSeverity.Error,
                        Code = ErrorCodes.RegionNotFound,
                        Message = $"{kv.Key}: region '{gp.RegionId}' 없음",
                        Entity = kv.Key, RegionId = gp.RegionId,
                    });
                    continue;
                }
                if (!region.InBounds(gp.Value))
                {
                    report.Issues.Add(new ValidationIssue
                    {
                        ValidatorId = Id, Severity = IssueSeverity.Error,
                        Code = ErrorCodes.OutOfBounds,
                        Message = $"{kv.Key}: {gp.Value} 경계 밖",
                        Entity = kv.Key, RegionId = gp.RegionId,
                    });
                    continue;
                }
                if (region.IsBlocked(gp.Value))
                {
                    report.Issues.Add(new ValidationIssue
                    {
                        ValidatorId = Id, Severity = IssueSeverity.Error,
                        Code = ErrorCodes.TileBlocked,
                        Message = $"{kv.Key}: 차단 셀 {gp.Value} 점유",
                        Entity = kv.Key, RegionId = gp.RegionId,
                    });
                }
            }
        }
    }
}
