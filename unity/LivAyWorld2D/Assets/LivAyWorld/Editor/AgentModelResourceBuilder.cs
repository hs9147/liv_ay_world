#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using LivAy.World.View.Unity2D;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace LivAy.World.View.Unity2D.EditorTools
{
    /// <summary>재현 가능한 원본 Mesh JSON → Unity Mesh/Material/Prefab + 논리 Asset Profile.</summary>
    public static class AgentModelResourceBuilder
    {
        private const string Source = "Assets/LivAyWorld/Art/AgentModels/Source";
        private const string Output = "Assets/LivAyWorld/Art/AgentModels/Generated";
        private const string ProfilePath = "Assets/Resources/LivAyAgentModels.asset";

        [MenuItem("LivAy/Build Agent 3D Resources")]
        public static void Build()
        {
            var manifest = JObject.Parse(File.ReadAllText(Source + "/manifest.json"));
            Directory.CreateDirectory(Output + "/Meshes");
            Directory.CreateDirectory(Output + "/Materials");
            Directory.CreateDirectory(Output + "/Prefabs");
            Directory.CreateDirectory("Assets/Resources");
            AssetDatabase.Refresh();
            var materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (var property in (JObject)manifest["materials"])
            {
                string path = Output + "/Materials/" + property.Key + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool create = material == null;
                if (create) material = new Material(Shader.Find("Standard"));
                var spec = property.Value;
                var c = (JArray)spec["color"];
                material.name = property.Key;
                material.color = new Color((float)c[0], (float)c[1], (float)c[2], (float)c[3]);
                material.SetFloat("_Metallic", (float)spec["metallic"]);
                material.SetFloat("_Glossiness", 1f - (float)spec["roughness"]);
                material.enableInstancing = true;
                if (create) AssetDatabase.CreateAsset(material, path); else EditorUtility.SetDirty(material);
                materials[property.Key] = material;
            }

            var prefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            foreach (var model in (JArray)manifest["models"])
            {
                string id = (string)model["id"];
                var document = JObject.Parse(File.ReadAllText(Source + "/" + (string)model["mesh"]));
                if ((string)document["format"] != "livay.mesh/1") throw new InvalidDataException("Unknown model format");
                var root = new GameObject(id);
                try
                {
                    int triangles = 0;
                    foreach (var part in (JArray)document["parts"])
                    {
                        string name = (string)part["name"];
                        string path = Output + "/Meshes/" + id + "_" + name + ".asset";
                        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                        bool create = mesh == null;
                        if (create) mesh = new Mesh(); else mesh.Clear();
                        mesh.name = id + "_" + name;
                        var vertices = new List<Vector3>(); var normals = new List<Vector3>();
                        foreach (var v in (JArray)part["vertices"]) vertices.Add(Vec(v));
                        foreach (var n in (JArray)part["normals"]) normals.Add(Vec(n));
                        mesh.SetVertices(vertices); mesh.SetNormals(normals);
                        var subs = (JArray)part["submeshes"];
                        mesh.subMeshCount = subs.Count;
                        var slots = new Material[subs.Count];
                        for (int i = 0; i < subs.Count; i++)
                        {
                            var array = (JArray)subs[i]["indices"];
                            var indices = new int[array.Count];
                            for (int j = 0; j < indices.Length; j++) indices[j] = (int)array[j];
                            mesh.SetTriangles(indices, i); triangles += indices.Length / 3;
                            slots[i] = materials[(string)subs[i]["material"]];
                        }
                        mesh.RecalculateBounds();
                        if (create) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
                        var go = new GameObject(name);
                        go.transform.SetParent(root.transform, false);
                        go.transform.localPosition = Vec(part["position"]);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        go.AddComponent<MeshRenderer>().sharedMaterials = slots;
                    }
                    if (triangles != (int)model["triangles"]) throw new InvalidDataException("Triangle manifest mismatch: " + id);
                    root.AddComponent<ModelViewMotion>().IsGate = id == "gate";
                    prefabs[id] = PrefabUtility.SaveAsPrefabAsset(root, Output + "/Prefabs/" + id + ".prefab");
                    Debug.Log("AGENT_MODEL_BUILT " + id + " triangles=" + triangles);
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }

            var profile = AssetDatabase.LoadAssetAtPath<ModelAssetProfile>(ProfilePath);
            bool newProfile = profile == null;
            if (newProfile) profile = ScriptableObject.CreateInstance<ModelAssetProfile>();
            var entries = new List<ModelAssetProfile.Entry>();
            void Entry(string id, string tag, string model)
            {
                entries.Add(new ModelAssetProfile.Entry { AssetId = id, Tag = tag, Prefab = prefabs[model],
                    Scale = Vector3.one, EulerOffset = model == "gate" ? new Vector3(0, -90, 0) : Vector3.zero });
            }
            Entry("guard", "guard", "guard"); Entry("character.guard_01", null, "guard");
            Entry("gate", "gate", "gate");
            Entry("resident", "resident", "resident"); Entry("character.villager_01", "civilian", "resident");
            Entry(null, "npc", "resident");
            profile.Entries = entries.ToArray(); profile.Rebuild();
            if (newProfile) AssetDatabase.CreateAsset(profile, ProfilePath); else EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        }

        private static Vector3 Vec(JToken array) => new Vector3((float)array[0], (float)array[1], (float)array[2]);

        [MenuItem("LivAy/Render Agent 3D Previews")]
        public static void RenderPreviews()
        {
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
            string output = Path.Combine(repo, "artifacts/agent-models");
            Directory.CreateDirectory(output);
            var images = new List<Texture2D>();
            try
            {
                foreach (var id in new[] { "guard", "resident", "gate" })
                {
                    var image = RenderPreview(AssetDatabase.LoadAssetAtPath<GameObject>(Output + "/Prefabs/" + id + ".prefab"));
                    images.Add(image);
                    File.WriteAllBytes(Path.Combine(output, id + "-preview.png"), ImageConversion.EncodeToPNG(image));
                }
                var sheet = new Texture2D(1536, 640, TextureFormat.RGB24, false);
                try
                {
                    var pixels = new Color32[1536 * 640];
                    for (int n = 0; n < images.Count; n++)
                    {
                        var source = images[n].GetPixels32();
                        for (int y = 0; y < 640; y++) Array.Copy(source, y * 512, pixels, y * 1536 + n * 512, 512);
                    }
                    sheet.SetPixels32(pixels); sheet.Apply();
                    File.WriteAllBytes(Path.Combine(output, "models-contact-sheet.png"), ImageConversion.EncodeToPNG(sheet));
                }
                finally { UnityEngine.Object.DestroyImmediate(sheet); }
            }
            finally { foreach (var image in images) UnityEngine.Object.DestroyImmediate(image); }
        }

        private static Texture2D RenderPreview(GameObject prefab)
        {
            const int layer = 31;
            var stage = new GameObject("model-preview-stage");
            var target = new RenderTexture(512, 640, 24) { antiAliasing = 4 };
            var previous = RenderTexture.active;
            var previousAmbient = RenderSettings.ambientLight;
            var previousMode = RenderSettings.ambientMode;
            var floorMesh = new Mesh();
            var floorMaterial = new Material(Shader.Find("Standard")) { color = new Color(.12f, .15f, .18f) };
            try
            {
                var subject = UnityEngine.Object.Instantiate(prefab, stage.transform, false);
                foreach (var tr in subject.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = layer;
                var renderers = subject.GetComponentsInChildren<MeshRenderer>();
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                var floor = new GameObject("floor") { layer = layer };
                floor.transform.SetParent(stage.transform, false);
                floorMesh.vertices = new[] { new Vector3(-5, -.015f, -5), new Vector3(-5, -.015f, 5),
                    new Vector3(5, -.015f, 5), new Vector3(5, -.015f, -5) };
                floorMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; floorMesh.RecalculateNormals();
                floor.AddComponent<MeshFilter>().sharedMesh = floorMesh;
                floor.AddComponent<MeshRenderer>().sharedMaterial = floorMaterial;
                var cameraGo = new GameObject("preview-camera"); cameraGo.transform.SetParent(stage.transform, false);
                var camera = cameraGo.AddComponent<Camera>(); camera.orthographic = true;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.055f, .075f, .10f);
                camera.cullingMask = 1 << layer; camera.nearClipPlane = .01f; camera.farClipPlane = 30;
                camera.orthographicSize = Mathf.Max(bounds.size.y * .65f, bounds.size.x * .78f);
                camera.transform.position = bounds.center + new Vector3(2.3f, 1.1f, -3.9f);
                camera.transform.LookAt(bounds.center);
                camera.targetTexture = target;
                var keyGo = new GameObject("preview-key"); keyGo.transform.SetParent(stage.transform, false);
                var key = keyGo.AddComponent<Light>(); key.type = LightType.Directional; key.cullingMask = 1 << layer;
                key.intensity = 1.2f; key.color = new Color(1, .93f, .82f); key.transform.rotation = Quaternion.Euler(45, -30, 0);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.52f, .58f, .68f);
                camera.Render(); RenderTexture.active = target;
                var image = new Texture2D(512, 640, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 512, 640), 0, 0); image.Apply();
                return image;
            }
            finally
            {
                RenderTexture.active = previous; RenderSettings.ambientLight = previousAmbient; RenderSettings.ambientMode = previousMode;
                UnityEngine.Object.DestroyImmediate(stage); UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(floorMesh); UnityEngine.Object.DestroyImmediate(floorMaterial);
            }
        }
    }
}
#endif
