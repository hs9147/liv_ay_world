#nullable disable

using System.Collections.Generic;
using System.IO;
using LivAy.World.Kernel.Commands;
using LivAy.World.Kernel.Transactions;
using LivAy.World.Plugin.StoryAdapter;
using UnityEngine;

namespace LivAy.World.Shell.Unity2D.Driver
{
    /// <summary>
    /// 저작된 튜토리얼 장면을 순서대로 세계에 적용한다.
    ///
    /// <b>장면은 자산이다.</b> `StreamingAssets`에서 읽기만 하고 만들지 않는다 — 생성은
    /// 저작 시점의 별개 일이고, 그것이 붙어도 이 컴포넌트는 바뀌지 않는다(소스만 갈린다).
    ///
    /// 순서·중복 방지·Edit 큐잉은 <see cref="SceneSequence"/>에 있다. 그쪽은 엔진에
    /// 묶이지 않아 CI가 규칙을 검증한다 — 여기는 **파일을 읽어 넘기는 일**만 한다.
    /// </summary>
    public sealed class TutorialSceneDriver : MonoBehaviour
    {
        [Tooltip("StreamingAssets 안의 장면 파일. 이 순서대로 적용한다.")]
        public string[] SceneFiles =
        {
            "s01-the-name.scene.json",
            "s02-audience.scene.json",
            "s03-mother-room.scene.json",
            "s04-mother-room-pontius.scene.json",
            "s05-heaven.scene.json",
            "s06-possession.scene.json",
        };

        [Tooltip("장면 간 간격(초). Edit 모드면 그동안 적용을 보류하고 다음 기회에 다시 시도한다.")]
        [Range(0.5f, 60f)] public float IntervalSeconds = 3f;

        /// <summary>적용 대상 월드. `WorldViewRoot`가 들고 있는 Host를 넣는다.</summary>
        public WorldHost Host;

        private SceneSequence _sequence;
        private float _elapsed;
        private bool _pluginsLoaded;

        /// <summary>적용을 마친 장면 수. 진단용 표시에 쓴다.</summary>
        public int AppliedCount => _sequence?.AppliedCount ?? 0;

        private void Start()
        {
            var scenes = new List<ScenePayload>();
            foreach (var file in SceneFiles)
            {
                string path = Path.Combine(Application.streamingAssetsPath, file);
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"TutorialSceneDriver: 장면 파일 없음 — {file}");
                    continue;
                }
                scenes.Add(ScenePayloadLoader.Load(path));
            }
            if (scenes.Count == 0)
            {
                Debug.Log("TutorialSceneDriver: 적용할 장면이 없어 꺼진다");
                enabled = false;
                return;
            }
            _sequence = new SceneSequence(scenes, Debug.LogWarning);
        }

        private void Update()
        {
            if (Host == null || _sequence == null || _sequence.IsComplete)
                return;

            // story.* Command는 StoryAdapterPlugin이 등록해야 존재한다. View는
            // Plugin을 참조하지 않으므로(D-13) 여기서 늦게 로드한다 — Host는 Awake
            // 이후에나 연결되므로 Start가 아니라 Update에서 한 번만 한다.
            // Host.Live가 아니라 Host에 설치한다 — Live에 직접 넣으면 Commit이 런타임을
            // 재조립할 때 story.* Command가 사라진다 (WorldHost.InstallPlugins 참조).
            if (!_pluginsLoaded)
            {
                Host.InstallPlugins(new StoryAdapterPlugin());
                _pluginsLoaded = true;
            }

            _elapsed += Time.deltaTime;
            if (_elapsed < IntervalSeconds)
                return;
            _elapsed = 0f;

            // 적용은 앱 셸의 액터로 한다 — 누가 세계를 바꿨는지가 Command Log에 남는다.
            var scope = new ExecScope(new ActorRef(ActorKind.Plugin, "app-shell"),
                $"tutorial-{_sequence.AppliedCount}");
            _sequence.ApplyNext(Host, scope);
        }
    }
}
