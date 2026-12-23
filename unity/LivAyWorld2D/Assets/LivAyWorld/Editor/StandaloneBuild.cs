#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LivAy.World.View.Unity2D.EditorTools
{
    public static class StandaloneBuild
    {
        [MenuItem("LivAy/Build macOS App")]
        public static void BuildMacOS()
        {
            VillageBackdropBuilder.Build();
            DemoSceneBuilder.CreateEntityAgentDemo();
            string project = Path.GetDirectoryName(Application.dataPath);
            string output = Path.Combine(project, "Builds/LivAyWorld.app");
            string[] scenes = {
                "Assets/Scenes/LivAyEntityAgents.unity",
                "Assets/Scenes/LivAyWorldDemo.unity"
            };
            foreach (string scene in scenes)
                if (!File.Exists(Path.Combine(project, scene)))
                    throw new BuildFailedException("Missing scene: " + scene);

            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            });
            Debug.Log($"LIVAY_MACOS_BUILD: {report.summary.result}; " +
                $"errors={report.summary.totalErrors}; " +
                $"seconds={report.summary.totalTime.TotalSeconds:F1}; path={output}");
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("macOS build failed: " + report.summary.result);
        }
    }
}
#endif
