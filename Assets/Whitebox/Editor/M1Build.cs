using System;
using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HideAndSeek.Editor
{
    public static class M1Build
    {
        const string Root = "Assets/Whitebox/";
        const string Room = Root + "M1Room.unity", Road = Root + "M1Road.unity";

        static Material MaterialAsset(string name, string html)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader);
            ColorUtility.TryParseHtmlString(html, out var color);
            mat.color = color;
            AssetDatabase.CreateAsset(mat, Root + name + ".mat");
            return mat;
        }

        static void Block(string name, Vector3 p, Vector3 size, Material mat, bool solid = true)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.position = p;
            obj.transform.localScale = size;
            obj.GetComponent<Renderer>().sharedMaterial = mat;
            obj.layer = solid ? 8 : 0;
        }

        static void CreateScenes()
        {
            var floor = MaterialAsset("Concrete", "#BBC3BC");
            var wall = MaterialAsset("Barrier", "#718086");
            var cover = MaterialAsset("Crate", "#AE8667");
            var mark = MaterialAsset("CountMark", "#E8A148");
            var green = MaterialAsset("StartMark", "#399C87");
            var rules = ScriptableObject.CreateInstance<M1Rules>();
            AssetDatabase.CreateAsset(rules, Root + "M1Rules.asset");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            Block("主路", new Vector3(0,-.25f,0), new Vector3(12,.5f,30), floor, false);
            foreach (int side in new[] { -1, 1 })
            {
                Block("侧墙", new Vector3(side * 6.2f,1.1f,0), new Vector3(.4f,2.2f,30.8f), wall);
                Block("端墙", new Vector3(0,1.4f, side * 15.2f), new Vector3(12.4f,2.8f,.4f), wall);
            }
            Block("数数位", M1GameState.Mark, new Vector3(2,.04f,2), mark, false);
            Block("起点", new Vector3(0,0,-12), new Vector3(10,.04f,1.8f), green, false);
            for (int i = 0; i < 4; i++)
            {
                int side = i % 2 == 0 ? 1 : -1;
                Block("固定遮挡 " + (i+1), new Vector3(2.5f * side, .95f, -8 + i * 5),
                    new Vector3(2.5f,1.9f,1.3f), cover);
                Block("箱子 " + (i+1), new Vector3(4.4f * -side, .45f, -7 + i * 5),
                    new Vector3(.85f,.9f,.85f), green);
            }
            EditorSceneManager.SaveScene(scene, Road);
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var go = new GameObject("Match state");
            go.AddComponent<NetworkObject>();
            go.AddComponent<M1GameState>().rules = rules;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Root + "MatchState.prefab");
            UnityEngine.Object.DestroyImmediate(go);
            var list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            list.Add(new NetworkPrefab { Prefab = prefab });
            AssetDatabase.CreateAsset(list, Root + "M1Prefabs.asset");
            var network = new GameObject("Network");
            var transport = network.AddComponent<UnityTransport>();
            var nm = network.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false,
                ConnectionApproval = true, TickRate = 30 };
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            var room = new GameObject("Room").AddComponent<M1Room>();
            room.net = nm;
            room.statePrefab = prefab.GetComponent<M1GameState>();
            var view = room.gameObject.AddComponent<M1View>();
            view.room = room;
            room.view = view;
            view.hunterMaterial = mark;
            view.runnerMaterial = green;
            view.possessionHighlight = AssetDatabase.LoadAssetAtPath<Material>(Root + "PossessionHighlight.mat");
            view.eye = new GameObject("Player camera").AddComponent<Camera>();
            view.eye.tag = "MainCamera";
            view.eye.nearClipPlane = .05f;
            view.eye.clearFlags = CameraClearFlags.SolidColor;
            view.eye.backgroundColor = new Color(.32f,.39f,.42f);
            view.eye.gameObject.AddComponent<AudioListener>();
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52, -28, 0);
            room.gameObject.AddComponent<M1Smoke>().room = room;
            EditorSceneManager.SaveScene(scene, Room);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Room,true), new EditorBuildSettingsScene(Road,true) }
                .Concat(EditorBuildSettings.scenes.Where(s => s.path != Room && s.path != Road)
                .Select(s => new EditorBuildSettingsScene(s.path,false))).ToArray();
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1024;
            PlayerSettings.defaultScreenHeight = 640;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Hide and Seek/Build Windows M1")]
        public static void Build()
        {
            if (!File.Exists(Room))
            {
                CreateScenes();
                ParcelStreetLayout.Bake();
            }
            else if (!File.Exists(Road)) ParcelStreetLayout.Bake();
            if (!File.Exists(ParcelStreetLayout.MarketScene)) ParcelStreetLayout.BakeMarket();
            Directory.CreateDirectory("Builds/M1");
            var build = BuildPipeline.BuildPlayer(new[] {Room, Road, ParcelStreetLayout.MarketScene}, "Builds/M1/HideAndSeek.exe",
                BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (build.summary.result != BuildResult.Succeeded)
                throw new Exception("M1 Windows build failed: " + build.summary.result);
        }
    }
}
