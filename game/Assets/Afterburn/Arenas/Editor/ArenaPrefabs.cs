using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Afterburn.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Afterburn.Arenas.Editor
{
    /// <summary>
    /// Builds one prefab per arena from its model and its light texture: materials, static colliders and markers.
    /// Run it again after a new export, it replaces the prefabs. Then add the missing scenes. The materials and
    /// the import settings of their textures are only set up once, so they can be adjusted by hand.
    /// </summary>
    public static class ArenaPrefabs
    {
        internal const string Folder = "Assets/Afterburn/Arenas";
        const string Scenes = "Assets/Afterburn/Client";

        // Metres. The storm under the wrecks is 4.6 km from corner to corner.
        const float FurthestView = 5000f;

        // Linear colours; above 1 they feed URP's Bloom.
        static readonly Dictionary<string, Color> Lights = new()
        {
            ["NeonTeal"] = new Color(0.038f, 1.71f, 1.42f),
            ["NeonViolet"] = new Color(1.04f, 0.19f, 1.9f),
            ["NeonOrange"] = new Color(1.9f, 0.323f, 0.0285f),
            ["NeonBlue"] = new Color(0.038f, 0.304f, 1.9f),
            ["NeonRed"] = new Color(1.9f, 0.038f, 0.095f),
            ["Lava"] = new Color(1.6f, 0.16f, 0.048f),
        };

        /// <summary>
        /// The models only know the starts of two teams. Teams 2 and 3 start here, in open space, out of sight of
        /// every Cargo and about as far from them as each other. In metres.
        /// </summary>
        static readonly Dictionary<string, Vector3[]> MoreStarts = new()
        {
            ["mine"] = new[] { new Vector3(-315f, -1f, 402f), new Vector3(414f, -29f, 317f) },
            ["wrecks"] = new[] { new Vector3(-322f, 187f, -408f), new Vector3(332f, 187f, -408f) },
        };

        [MenuItem("Afterburn/Arenas/Build prefabs")]
        static void BuildAllAfterAsking()
        {
            if (Application.isBatchMode || EditorUtility.DisplayDialog(
                "Build the arena prefabs again?",
                "This replaces the prefabs of the arenas, with all that was changed in them by hand. Materials and scenes stay.",
                "Replace", "Cancel"))
                BuildAll();
        }

        public static void BuildAll()
        {
            Build("mine", "Arena Mine");
            Build("wrecks", "Arena Wrecks");
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// For each arena with a prefab but no scene: everything from the test room, in this arena. A scene that
        /// exists stays as it is. Each of them has to be in the build settings, so that the player can choose it.
        /// </summary>
        [MenuItem("Afterburn/Arenas/Add missing scenes")]
        public static void AddScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddScene("Arena Mine", "Mine", MineFog);
            AddScene("Arena Wrecks", "Wrecks", WrecksFog);
        }

        static void AddScene(string title, string name, Action useFog)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{title}.prefab");
            var path = $"{Scenes}/{name}.unity";
            if (prefab == null) return;
            if (!File.Exists(path))
                CreateScene(prefab, path, useFog);
            EditorBuildSettings.scenes = With(path, EditorBuildSettings.scenes);
        }

        /// <summary>One that is there already keeps its place, because the first scene is where the game starts.</summary>
        public static EditorBuildSettingsScene[] With(string path, EditorBuildSettingsScene[] scenes)
        {
            var added = new EditorBuildSettingsScene(path, true);
            return scenes.Any(scene => scene.path == path)
                ? scenes.Select(scene => scene.path == path ? added : scene).ToArray()
                : scenes.Append(added).ToArray();
        }

        static void CreateScene(GameObject prefab, string path, Action useFog)
        {
            AssetDatabase.CopyAsset($"{Scenes}/TestRoom.unity", path);
            var scene = EditorSceneManager.OpenScene(path);
            Object.DestroyImmediate(Object.FindFirstObjectByType<TeamStart>().transform.root.gameObject);
            PrefabUtility.InstantiatePrefab(prefab, scene);
            useFog();
            var camera = Camera.main;
            camera.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            camera.farClipPlane = FurthestView;
            EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("Afterburn/Arenas/Use the mine's fog in this scene")]
        static void MineFog() => Fog(new Color(0.05f, 0.035f, 0.085f), 0.00222f, null);

        [MenuItem("Afterburn/Arenas/Use the wrecks' fog and sky in this scene")]
        static void WrecksFog() => Fog(new Color(0.24f, 0.4f, 0.38f), 0.00074f, SkyMaterial());

        static void Fog(Color linear, float density, Material sky)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = linear.gamma;
            RenderSettings.fogDensity = density;
            RenderSettings.skybox = sky;
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        static void Build(string id, string title)
        {
            var modelPath = $"{Folder}/arena-{id}.fbx";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"{modelPath} is missing, {title} was not built.");
                return;
            }
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importNormals = ModelImporterNormals.None; // The light is in the texture.
            importer.importTangents = ModelImporterTangents.None;
            importer.SaveAndReimport();

            var baked = MaterialAt($"{Folder}/Materials/Arena {id} light.mat", "Universal Render Pipeline/Unlit",
                material => material.SetTexture("_BaseMap", LoadTexture($"{Folder}/arena-{id}-light.png")));

            var arena = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
            arena.name = title;
            foreach (var filter in arena.GetComponentsInChildren<MeshFilter>())
            {
                var part = filter.gameObject;
                var renderer = part.GetComponent<MeshRenderer>();
                var kind = part.name.Split('_')[0];
                part.isStatic = true;
                if (kind == "Collider")
                {
                    part.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                    if (part.name == "Collider_Floor")
                        part.AddComponent<ArenaFloor>();
                    if (part.name == "Collider_Limit")
                        part.AddComponent<ArenaLimit>();
                    Object.DestroyImmediate(renderer);
                    Object.DestroyImmediate(filter);
                    continue;
                }
                renderer.sharedMaterial = Lights.TryGetValue(kind, out var color) ? LightMaterial(kind, color) : baked;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                if (kind != "Cloud")
                    continue;
                // Ships and cameras go through it, but whoever asks for every layer finds what hides a Ship.
                part.layer = LayerMask.NameToLayer("Ignore Raycast");
                var cloud = part.AddComponent<MeshCollider>();
                cloud.sharedMesh = filter.sharedMesh;
                cloud.excludeLayers = ~0;
            }
            foreach (var place in arena.GetComponentsInChildren<Transform>())
                Mark(place);
            AddStarts(arena, MoreStarts[id]);
            PrefabUtility.SaveAsPrefabAsset(arena, $"{Folder}/{title}.prefab");
            Object.DestroyImmediate(arena);
        }

        /// <param name="places">Of the teams from 2 on.</param>
        internal static void AddStarts(GameObject arena, Vector3[] places)
        {
            for (var team = 2; team < places.Length + 2; team++)
            {
                var place = new GameObject($"TeamStart_{team + 1}").transform;
                place.SetParent(arena.transform, false);
                place.position = places[team - 2];
                Mark(place);
            }
        }

        /// <summary>The model can only name its places. The game finds them by these components.</summary>
        static void Mark(Transform place)
        {
            var name = place.name.Split('_');
            switch (name[0])
            {
                case "TeamStart":
                    var start = new SerializedObject(place.gameObject.AddComponent<TeamStart>());
                    start.FindProperty("teamId").intValue = int.Parse(name[1]) - 1;
                    start.ApplyModifiedPropertiesWithoutUndo();
                    // Towards the middle of the arena.
                    place.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(-place.position, Vector3.up));
                    break;
                case "PointA":
                    place.gameObject.AddComponent<PointA>();
                    break;
                case "PointB":
                    place.gameObject.AddComponent<PointB>();
                    break;
            }
        }

        static Material LightMaterial(string kind, Color linear) => MaterialAt(
            $"{Folder}/Materials/{kind}.mat", "Universal Render Pipeline/Unlit",
            material => material.SetColor("_BaseColor", linear.gamma));

        static Material SkyMaterial() => MaterialAt(
            $"{Folder}/Materials/Wrecks sky.mat", "Skybox/Panoramic",
            material => material.SetTexture("_MainTex", LoadTexture($"{Folder}/arena-wrecks-sky.png")));

        /// <param name="setUp">Only for a new one. What somebody changed in it later must stay.</param>
        static Material MaterialAt(string path, string shader, Action<Material> setUp)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader));
            setUp(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // Each facet has its own small place in the texture: smaller mipmap levels would mix neighbours.
        static Texture2D LoadTexture(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.sRGBTexture = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 4096;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
