using System.IO;
using LivAy.World.Kernel.Parity;
using UnityEditor;
using UnityEngine;

namespace LivAy.World.View.Unity2D.EditorTools
{
    /// <summary>
    /// Headless와 동일한 시나리오를 Unity 런타임(Mono/IL2CPP)에서 실행해
    /// State Hash를 대조한다 (성공 기준 1, Phase 3 완료 조건).
    ///
    /// 시나리오 파싱·실행은 Kernel의 ParityScenario가 전담하므로 여기서는
    /// 파일을 읽어 넘기고 결과를 출력만 한다 — 양쪽이 같은 코드를 실행한다.
    /// </summary>
    public static class ParityCheck
    {
        private const string FixturePath = "Assets/LivAyWorld/Fixtures/basic.parity.txt";

        [MenuItem("LivAy/Run Parity Check")]
        public static void Run()
        {
            if (!File.Exists(FixturePath))
            {
                Debug.LogError($"[LivAy] parity 시나리오가 없습니다: {FixturePath}\n" +
                    "저장소 루트에서 ./unity/sync-kernel-dll.sh 를 실행하세요.");
                return;
            }

            var result = ParityScenario.Run(File.ReadAllText(FixturePath));
            Debug.Log($"[LivAy] Parity (Unity {Application.unityVersion} / {Application.platform})\n" +
                ParityScenario.Format(result) + "\n\n" +
                "동일 시나리오를 Headless에서 실행해 비교하세요:\n" +
                "  dotnet run --project src/LivAy.World.View.Headless -c Release -- parity " +
                $"--expect {result.FinalHash:x16}");
        }
    }
}
