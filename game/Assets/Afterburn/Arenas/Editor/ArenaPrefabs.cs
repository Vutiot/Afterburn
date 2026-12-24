using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterburn.Arenas.Editor
{
    /// <summary>
    /// Builds one prefab per arena from its model and its light texture: materials, static colliders and markers.
    /// Run it again after a new export, it replaces the prefabs.
    /// </summary>
    public static class ArenaPrefabs
    {
        const string Folder = "Assets/Afterburn/Arenas";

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

        [MenuItem("Afterburn/Arenas/Build prefabs")]
        static void BuildAll()
        {
            Build("mine", "Arena Mine");
            Build("wrecks", "Arena Wrecks");
            AssetDatabase.SaveAssets();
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
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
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

            var baked = NewMaterial($"{Folder}/Arena {id} light.mat", "Universal Render Pipeline/Unlit");
            baked.SetTexture("_BaseMap", LoadTexture($"{Folder}/arena-{id}-light.png"));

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
                    Object.DestroyImmediate(renderer);
                    Object.DestroyImmediate(filter);
                    continue;
                }
                renderer.sharedMaterial = Lights.TryGetValue(kind, out var color) ? LightMaterial(kind, color) : baked;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            PrefabUtility.SaveAsPrefabAsset(arena, $"{Folder}/{title}.prefab");
            Object.DestroyImmediate(arena);
        }

        static Material LightMaterial(string kind, Color linear)
        {
            var material = NewMaterial($"{Folder}/{kind}.mat", "Universal Render Pipeline/Unlit");
            material.SetColor("_BaseColor", linear.gamma);
            return material;
        }

        static Material SkyMaterial()
        {
            var material = NewMaterial($"{Folder}/Wrecks sky.mat", "Skybox/Panoramic");
            material.SetTexture("_MainTex", LoadTexture($"{Folder}/arena-wrecks-sky.png"));
            return material;
        }

        static Material NewMaterial(string path, string shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find(shader));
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
