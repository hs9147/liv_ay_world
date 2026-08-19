// Unity 컴파일은 nullable을 켜지 않는다. 이 파일은 테스트 프로젝트(nullable 켜짐)에도
// 링크되므로 실제 컴파일 조건을 명시해 경고 차이를 없앤다.
#nullable disable

using System;
using System.Collections.Generic;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.StoryAdapter;

namespace LivAy.World.Shell.Unity2D
{
    /// <summary>
    /// 저작된 장면을 순서대로 세계에 적용한다 — 튜토리얼의 재생 장치.
    ///
    /// <b>장면은 자산이다.</b> 런타임이 만들지 않고 읽기만 한다. 생성은 저작 시점의
    /// 별개 일이고, 여기는 그 산출물을 소비하는 쪽이다 — 그래서 이 클래스에 LLM도
    /// 망도 없다.
    ///
    /// <b>적용은 앱 셸의 일이다.</b> Plugin은 순수 변환이고(D-10) View는 단방향
    /// 수신자다(D-13). `WorldHost`를 받는 오버로드를 쓰는 것이 핵심이다 — Edit 모드
    /// 중에는 커널이 거절하고, 그때 **전진하지 않고 다음 기회에 다시 시도한다.**
    /// 그것이 설계서가 말하는 "앱 셸 큐잉"이다.
    /// </summary>
    public sealed class SceneSequence
    {
        private readonly IReadOnlyList<ScenePayload> _scenes;
        private readonly Action<string> _warn;
        private readonly HashSet<string> _applied = new HashSet<string>();
        private int _cursor;

        public SceneSequence(IReadOnlyList<ScenePayload> scenes, Action<string> warn = null)
        {
            _scenes = scenes ?? throw new ArgumentNullException(nameof(scenes));
            _warn = warn;
        }

        /// <summary>적용을 마친 장면 수.</summary>
        public int AppliedCount => _applied.Count;

        /// <summary>남은 장면이 없는가.</summary>
        public bool IsComplete => _cursor >= _scenes.Count;

        /// <summary>다음에 적용할 장면. 끝났으면 null.</summary>
        public string NextSceneId => IsComplete ? null : _scenes[_cursor].SceneId;

        /// <summary>
        /// 다음 장면을 한 번 적용한다. 적용해 전진했으면 <c>true</c>.
        ///
        /// Edit 모드면 <c>false</c>이고 커서는 그대로다 — 편집이 끝나면 같은 장면이
        /// 다시 시도된다. <b>이미 적용한 장면은 다시 적용하지 않는다</b>: 장면은 스폰과
        /// 상태 변경을 담으므로 두 번 적용하면 인물이 둘이 되고 감정 값이 두 번 덮인다.
        /// </summary>
        public SceneApplyResult ApplyNext(WorldHost host, ExecScope scope)
        {
            if (IsComplete)
                return null;

            var scene = _scenes[_cursor];
            if (_applied.Contains(scene.SceneId))
            {
                // 목록에 같은 sceneId가 두 번 들어온 경우. 건너뛰되 조용히 넘기지 않는다.
                _warn?.Invoke($"scene {scene.SceneId} 중복 — 건너뛴다");
                _cursor++;
                return null;
            }

            var result = SceneApplier.ApplyScene(host, scene, scope);
            if (!result.Applied)
            {
                // Edit 모드는 기다린다. 그 밖의 실패도 커서를 전진시키지 않는다 —
                // 순서가 있는 서사에서 실패한 장면을 건너뛰면 뒤 장면이 없는 인물을
                // 가리키게 된다.
                _warn?.Invoke($"scene {scene.SceneId} 적용 보류: {result.ErrorCode}");
                return result;
            }

            foreach (var w in result.Warnings)
                _warn?.Invoke($"scene {scene.SceneId}: {w}");

            _applied.Add(scene.SceneId);
            _cursor++;
            return result;
        }
    }
}
