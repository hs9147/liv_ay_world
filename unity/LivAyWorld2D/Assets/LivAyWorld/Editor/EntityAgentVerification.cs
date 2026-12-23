using LivAy.World.Plugin.Town;
using LivAy.World.Plugin.Village;
#if UNITY_EDITOR
using System;
using System.IO;
using LivAy.World.Kernel.Domain.Components;
using LivAy.World.Plugin.EntityAgent;
using LivAy.World.AgentRuntime;
using LivAy.World.View.Unity2D;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace LivAy.World.View.Unity2D.EditorTools
{
    /// <summary>실제 Play의 ShellDriver·Runtime·View를 Headless의 60 Tick 체크포인트와 대조한다.</summary>
    [InitializeOnLoad]
    public static class EntityAgentVerification
    {
        private const string Gesture="LivAy.VillageVerification.Gesture";
        private const string Active = "LivAy.EntityAgentVerification.Active";
        private const string Started = "LivAy.EntityAgentVerification.Started";
        private const string Errors = "LivAy.EntityAgentVerification.Errors";
        private const string Walking = "LivAy.EntityAgentVerification.Walking";
        private const string GateSeen = "LivAy.EntityAgentVerification.GateSeen";

        static EntityAgentVerification()
        {
            if (SessionState.GetBool(Active, false)) Attach();
        }

        public static void Run()
        {
            AgentModelResourceBuilder.Build();
            VillageBackdropBuilder.Build();
            AgentModelResourceBuilder.RenderPreviews();
            DemoSceneBuilder.CreateEntityAgentDemo();
            SessionState.SetBool(Active, true);
            SessionState.SetString(Started, DateTime.UtcNow.Ticks.ToString());
            SessionState.SetInt(Errors, 0);
            SessionState.SetBool(Gesture,false);
            SessionState.SetBool(Walking, false); SessionState.SetBool(GateSeen, false);
            Attach();
            EditorApplication.isPlaying = true;
        }

        private static void Attach()
        {
            EditorApplication.update -= Check;
            EditorApplication.update += Check;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                SessionState.SetInt(Errors, SessionState.GetInt(Errors, 0) + 1);
        }

        private static void Check()
        {
            if (!SessionState.GetBool(Active, false)) return;
            if (DateTime.UtcNow.Ticks - long.Parse(SessionState.GetString(Started, "0")) > TimeSpan.FromSeconds(90).Ticks)
            { Finish(false, "Play startup timeout"); return; }
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            var root = UnityEngine.Object.FindFirstObjectByType<WorldViewRoot>();
            if (root == null || root.Host == null || root.Host.Live.World.Meta.WorldId != "agent_village") return;
            try
            {
                // 먼저 실제 Update/LateUpdate를 30 Tick 동안 실행해 보행과 개폐를 관측한다.
                foreach (var motion in root.GetComponentsInChildren<ModelViewMotion>())
                {
                    if (motion.IsGate && motion.VisualState == "open") SessionState.SetBool(GateSeen, true);
                    var arm=motion.transform.Find("ArmR");
                    if((motion.VisualState=="greet" || motion.VisualState=="greet_receiver" || motion.VisualState=="work") && arm!=null && Quaternion.Angle(Quaternion.identity,arm.localRotation)>20f)
                        SessionState.SetBool(Gesture,true);
                    var leg = motion.transform.Find("LegL");
                    if (!motion.IsGate && leg != null && Quaternion.Angle(Quaternion.identity, leg.localRotation) > 2f)
                        SessionState.SetBool(Walking, true);
                }
                if (root.Host.Live.World.Tick < 30) return;
                if (!SessionState.GetBool(Walking, false)) throw new InvalidOperationException("walking was not observed in real frames");
                root.enabled = false;
                bool gateWasOpen = SessionState.GetBool(GateSeen, false);
                while (root.Host.Live.World.Tick < 600)
                {
                    root.Host.RunTick();
                    foreach (var motion in root.GetComponentsInChildren<ModelViewMotion>())
                        if (motion.IsGate && motion.VisualState == "open")
                        {
                            gateWasOpen = true;
                            if (Quaternion.Angle(Quaternion.identity, motion.transform.Find("GateLeft").localRotation) < 70f
                                || Quaternion.Angle(Quaternion.identity, motion.transform.Find("GateRight").localRotation) < 70f)
                                throw new InvalidOperationException("gate model leaves did not open");
                        }
                }
                var world = root.Host.Live.World;
                string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
                string expected = null;
                foreach (var line in File.ReadLines(Path.Combine(repo, "artifacts/entity-agent-town/hashes.jsonl")))
                {
                    var checkpoint = JObject.Parse(line);
                    if ((long)checkpoint["tick"] == world.Tick) expected = (string)checkpoint["stateHash"];
                }
                string actual = world.ComputeStateHash().ToString("x16");
                if (expected == null || actual != expected) throw new InvalidOperationException("Headless/Unity hash mismatch: " + actual + " vs " + expected);
                bool arrived = false, gate = false, guard = false;
                foreach (var kv in world.Components.Store<AgentState>().Ordered())
                {
                    if (kv.Value.LogicalId == "resident") arrived = kv.Value.Goal == "arrived";
                    if (kv.Value.LogicalId == "gate") gate = kv.Value.LastOutcome == "GRANTED";
                    if (kv.Value.LogicalId == "guard") guard = kv.Value.DecisionRevision > 2;
                }
                root.Host.AttachView(root); // 현 Tick의 위치를 즉시 화면에 투영한다.
                int activeModels = 0, activeGateModels = 0;
                foreach (var motion in root.GetComponentsInChildren<ModelViewMotion>())
                { activeModels++; if (motion.IsGate) activeGateModels++; }
                if (!arrived || !gate || !guard || root.VisibleEntityCount != TownPopulation.EntityCount || root.VisibleModelCount != TownPopulation.CharacterCount+1)
                    throw new InvalidOperationException("agent goal or 3D view projection failed");
                if (activeModels != TownPopulation.CharacterCount+1 || activeGateModels != 1) throw new InvalidOperationException("pooled model identity/visibility mismatch");
                if (!gateWasOpen) throw new InvalidOperationException("gate 3D open state was not projected");
                Camera.main.GetComponent<CameraRig>()?.ConfigureModelPresentation();
                Vector3 footScreen = Camera.main.WorldToScreenPoint(Vector3.zero);
                Vector3 heightScreen = Camera.main.WorldToScreenPoint(new Vector3(0, 0, -1));
                if (Mathf.Abs(footScreen.x - heightScreen.x) > 1f || heightScreen.y <= footScreen.y)
                    throw new InvalidOperationException("3D height is not upright on screen");
                foreach (var id in world.Entities.OrderedAlive())
                {
                    var actor = root.EntityRoot.Find("entity:" + id);
                    var mesh = actor.GetComponentInChildren<MeshRenderer>();
                    if(mesh==null) continue;
                    if(world.Components.Store<AgentState>().Get(id).LogicalId.StartsWith("local:",StringComparison.Ordinal)) continue;
                    var ray = Camera.main.ScreenPointToRay(Camera.main.WorldToScreenPoint(mesh.bounds.center));
                    if (root.PickAtRay(ray, Vector3.zero) != id.ToString())
                        throw new InvalidOperationException("3D model selection failed: " + id);
                }
                var inspector=root.GetComponent<LivAy.World.Shell.Unity2D.Driver.TownObjectInspector>();
                int profileCount=0,people=0;
                foreach(var kv in world.Components.Store<ObjectProfile>().Ordered())
                {
                    profileCount++;
                    if(kv.Value.Get("kind")=="character") people++;
                    if(kv.Value.Get("id")=="local:villager:4")
                    {
                        root.Select(kv.Key.ToString());
                        if(inspector==null || !inspector.DescribeSelection().Contains("대장장이")) throw new InvalidOperationException("individual resident inspector failed");
                    }
                    if(kv.Value.Get("id")=="building:9")
                    {
                        var center=new Vector3(37.5f*root.CellSize,16.5f*root.CellSize,-2.5f);
                        var ray=Camera.main.ScreenPointToRay(Camera.main.WorldToScreenPoint(center));
                        if(root.PickAtRay(ray,center)!=kv.Key.ToString()) throw new InvalidOperationException("building profile ray selection failed");
                    }
                }
                int completed=0;
                foreach(var activity in world.Components.Store<VillageCondition>().Ordered()) completed+=activity.Value.CompletedInteractions;
                if(completed==0 || !SessionState.GetBool(Gesture,false)) throw new InvalidOperationException("interactions or gestures not observed");
                if(root.CellSize!=2f || root.TicksPerSecond!=15) throw new InvalidOperationException("physical scale/time mismatch");
                foreach(var actorMotion in world.Components.Store<PhysicalMotion>().Ordered())
                {
                    var actor=root.EntityRoot.Find("entity:"+actorMotion.Key);
                    var expectedPosition=new Vector3(actorMotion.Value.PositionMillimetresX/1000f,actorMotion.Value.PositionMillimetresY/1000f,0);
                    if((actor.localPosition-expectedPosition).sqrMagnitude>.00001f) throw new InvalidOperationException("metric position/view mismatch");
                }
                if(profileCount!=TownPopulation.EntityCount || people!=TownPopulation.CharacterCount) throw new InvalidOperationException("population profile count mismatch");
                if (SessionState.GetInt(Errors, 0) != 0) throw new InvalidOperationException("runtime Console errors");
                string output = Path.Combine(repo, "artifacts/entity-agent-unity");
                Directory.CreateDirectory(output);
                Capture(Path.Combine(output, "tick-600.png"));
                Directory.CreateDirectory(Path.Combine(repo, "artifacts/agent-models"));
                Capture(Path.Combine(repo, "artifacts/agent-models/world-3d-tick-60.png"));
                File.WriteAllText(Path.Combine(output, "result.json"), new JObject {
                    ["tick"] = world.Tick, ["stateHash"] = actual, ["headlessStateHash"] = expected,
                    ["visibleEntities"] = root.VisibleEntityCount, ["residentArrived"] = arrived,
                    ["visibleModels"] = root.VisibleModelCount, ["gateModelOpened"] = gateWasOpen,
                    ["activeModelInstances"] = activeModels, ["activeGateModels"] = activeGateModels,
                    ["modelRayPicking"] = true,
                    ["uprightModelProjection"] = true,
                    ["walkingObserved"] = SessionState.GetBool(Walking, false),
                    ["individualProfiles"]=profileCount,["characters"]=people,["individualInspector"]=true,["buildingRayPicking"]=true,
                    ["cellMetres"]=root.CellSize,["simulationSeconds"]=world.Tick/(float)root.TicksPerSecond,["completedInteractionParticipants"]=completed,
                    ["interactionGestureObserved"]=SessionState.GetBool(Gesture,false),["metricViewPositions"]=true,
                    ["gateGranted"] = gate, ["guardPatrolling"] = guard, ["runtimeErrors"] = SessionState.GetInt(Errors, 0),
                }.ToString());
                // 실제 ShellDriver의 사용자 이동 배선을 통해 마을 반대편까지 우회한다.
                LivAy.World.Kernel.Ecs.EntityId guardId = default;
                foreach (var kv in world.Components.Store<AgentState>().Ordered())
                    if (kv.Value.LogicalId == "guard") guardId = kv.Key;
                var destination = new Vector3(42,30,0)*root.CellSize;
                var clickRay = Camera.main.ScreenPointToRay(Camera.main.WorldToScreenPoint(destination));
                var groundPlane = new Plane(Vector3.forward,Vector3.zero);
                if (!groundPlane.Raycast(clickRay,out float clickDistance)) throw new InvalidOperationException("town click projection failed");
                var targetCell = ViewSpace.ToGrid(clickRay.GetPoint(clickDistance),root.CellSize);
                if (targetCell.x != 42 || targetCell.y != 30) throw new InvalidOperationException("town ground coordinate mismatch");
                int waiting=0;
                while(world.Components.Store<VillageCondition>().Get(guardId).PendingAction.Length>0 && waiting++<200) root.Host.RunTick();
                var move = root.SubmitMove(guardId.ToString(),targetCell);
                if (move.Status != LivAy.World.Kernel.Commands.CommandStatus.Success) throw new InvalidOperationException("town navigation rejected");
                int steps = 0;
                while (world.Components.Store<GridPosition>().Get(guardId).Value != new LivAy.World.Kernel.Math.GridPos(42,30)
                    && steps++ < 4000)
                {
                    root.Host.RunTick();
                    var at = world.Components.Store<GridPosition>().Get(guardId);
                    if (world.GetRegion(at.RegionId).IsBlocked(at.Value)) throw new InvalidOperationException("navigation entered blocked scenery");
                }
                if (steps >= 4000) throw new InvalidOperationException("town navigation did not arrive");
                if (SessionState.GetInt(Errors,0) != 0) throw new InvalidOperationException("town navigation runtime error");
                root.Host.AttachView(root);
                Capture(Path.Combine(output,"town-navigation.png"));
                File.WriteAllText(Path.Combine(output,"navigation.json"),new JObject {
                    ["arrived"]=true,["targetX"]=42,["targetY"]=30,["steps"]=steps,
                    ["tick"]=world.Tick,["cameraGroundProjection"]=true,["runtimeErrors"]=SessionState.GetInt(Errors,0)
                }.ToString());
                Finish(true, "baseHash=" + actual + " visible=" + root.VisibleEntityCount
                    + " models=" + root.VisibleModelCount + " gateOpened=" + gateWasOpen + " townNavigation=True errors=0");
            }
            catch (Exception e) { Finish(false, e.ToString()); }
        }

        private static void Capture(string path)
        {
            var camera = Camera.main;
            if (camera == null) throw new InvalidOperationException("missing view camera");
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            var target = new RenderTexture(1440, 960, 24);
            var texture = new Texture2D(1440, 960, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 1440, 960), 0, 0); texture.Apply();
                File.WriteAllBytes(path, ImageConversion.EncodeToPNG(texture));
            }
            finally
            {
                camera.targetTexture = oldTarget; RenderTexture.active = oldActive;
                UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void Finish(bool ok, string message)
        {
            SessionState.SetBool(Active, false);
            EditorApplication.update -= Check;
            Application.logMessageReceived -= OnLog;
            if (ok) Debug.Log("ENTITY_AGENT_UNITY_VERIFY_PASS " + message);
            else Debug.LogError("ENTITY_AGENT_UNITY_VERIFY_FAIL " + message);
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
#endif
