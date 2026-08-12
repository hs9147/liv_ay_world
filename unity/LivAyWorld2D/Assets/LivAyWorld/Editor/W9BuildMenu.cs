using UnityEditor;
using UnityEngine;

namespace LivAy.World.View.Unity2D.Editor
{
    /// <summary>
    /// W-9 V-4 스탠드얼론 빌드 메뉴. Development Build (Profiler 연결 가능).
    /// </summary>
    public static class W9BuildMenu
    {
        private const string BuildPath =
            "Builds/LivAyWorld_W9.app";

        [MenuItem("LivAy/Build W-9 Standalone (macOS, Dev)")]
        public static void Build()
        {
            string fullPath = System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(Application.dataPath)!, BuildPath);

            System.IO.Directory.CreateDirectory(
                System.IO.Path.GetDirectoryName(fullPath)!);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/LivAyWorldDemo.unity" },
                locationPathName = fullPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development
            });

            string msg = $"W-9 Build: {report.summary.result}  →  {fullPath}\n" +
                         $"Errors={report.summary.totalErrors}  " +
                         $"Duration={report.summary.totalTime.TotalSeconds:F1}s";
            Debug.Log(msg);

            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorUtility.RevealInFinder(fullPath);
        }
    }
}
