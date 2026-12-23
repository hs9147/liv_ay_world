using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LivAy.World.View.Unity2D.EditorTools
{
    /// <summary>
    /// 데모 씬을 코드로 생성한다. 씬 YAML을 수작업으로 관리하지 않기 위한 도구이며,
    /// 메뉴 LivAy → Create Demo Scene 으로 실행한다.
    /// </summary>
    public static class DemoSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/LivAyWorldDemo.unity";

        [MenuItem("LivAy/Create Demo Scene")]
        public static void CreateDemoScene() => BuildScene(false);

        [MenuItem("LivAy/Create Entity Agent Demo")]
        public static void CreateEntityAgentDemo() => BuildScene(true);

        private static void BuildScene(bool agents)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.transform.position = new Vector3(12f, 12f, -10f);

            // Grid + Tilemaps
            var gridGo = new GameObject("Grid");
            var grid = gridGo.AddComponent<Grid>();
            grid.cellSize = new Vector3(ViewSpace.TileSize, ViewSpace.TileSize, 0f)*(agents ? 2f : 1f);

            var ground = CreateTilemap(gridGo.transform, "Ground", 0);
            var blocked = CreateTilemap(gridGo.transform, "Blocked", 1);

            // World root
            var worldGo = new GameObject("WorldViewRoot");
            var entityRoot = new GameObject("Entities");
            entityRoot.transform.SetParent(worldGo.transform, false);

            var root = worldGo.AddComponent<WorldViewRoot>();
            root.GroundTilemap = ground;
            root.BlockedTilemap = blocked;
            root.EntityRoot = entityRoot.transform;
            if (agents)
            {
                root.Width = 48; root.Height = 36;root.CellSize=2f;
                var driver = worldGo.AddComponent<LivAy.World.Shell.Unity2D.Driver.EntityAgentDriver>();
                driver.DemoVillage = true; driver.TownScale = true;
                worldGo.AddComponent<LivAy.World.Shell.Unity2D.Driver.TownObjectInspector>();
            }

            var router = worldGo.AddComponent<InputRouter>();
            router.ViewCamera = camera;

            var inspector = worldGo.AddComponent<DebugInspector>();
            inspector.Router = router;

            var rig = cameraGo.AddComponent<CameraRig>();
            rig.Root = root;

            System.IO.Directory.CreateDirectory("Assets/Scenes");
            string path = agents ? "Assets/Scenes/LivAyEntityAgents.unity" : ScenePath;
            EditorSceneManager.SaveScene(scene, path);
            AssetDatabase.Refresh();

            Debug.Log($"[LivAy] 데모 씬 생성 완료: {path} — Play 버튼으로 실행하세요.");
        }

        private static Tilemap CreateTilemap(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tilemap = go.AddComponent<Tilemap>();
            var renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = sortingOrder;
            return tilemap;
        }
    }
}
