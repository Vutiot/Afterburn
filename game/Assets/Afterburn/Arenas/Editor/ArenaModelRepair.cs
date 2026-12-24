using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Face = System.ValueTuple<UnityEngine.Vector3Int, UnityEngine.Vector3Int, UnityEngine.Vector3Int>;

namespace Afterburn.Arenas.Editor
{
    /// <summary>
    /// Turns the few faces round that an arena model has the wrong way. Nothing would stop a Ship there, and
    /// the player would see through the rock. What it cannot repair becomes an error.
    /// </summary>
    public sealed class ArenaModelRepair : AssetPostprocessor
    {
        /// <summary>Unity imports the models again when this changes.</summary>
        public override uint GetVersion() => 3;

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith(ArenaPrefabs.Folder + "/arena-")) return;
            var filters = model.GetComponentsInChildren<MeshFilter>();
            var solid = Solid();
            if (ArenaSolids.FindDouble(solid) is string twice)
            {
                Debug.LogError($"{assetPath}: {twice} Nothing was repaired.");
                return;
            }
            var turned = ArenaSolids.FindTurned(solid);
            if (turned.Count > 0)
            {
                foreach (var filter in filters)
                    Turn(filter, turned);
                Debug.Log($"{assetPath}: {turned.Count} faces were the wrong way round.");
                solid = Solid();
            }
            if (ArenaSolids.FindProblem(solid) is string problem)
                Debug.LogError($"{assetPath}: {problem}");

            Face[] Solid() => filters.Where(filter => filter.name.StartsWith("Collider")).SelectMany(Faces).ToArray();
        }

        static void Turn(MeshFilter filter, HashSet<Face> turned)
        {
            var mesh = filter.sharedMesh;
            var corners = mesh.triangles;
            var faces = Faces(filter).ToArray();
            for (var face = 0; face < faces.Length; face++)
            {
                if (turned.Contains(faces[face]))
                    (corners[3 * face + 1], corners[3 * face + 2]) = (corners[3 * face + 2], corners[3 * face + 1]);
            }
            mesh.triangles = corners;
        }

        static IEnumerable<Face> Faces(MeshFilter filter)
        {
            var places = filter.sharedMesh.vertices
                .Select(place => Vector3Int.RoundToInt(filter.transform.TransformPoint(place) * 1000f)).ToArray();
            var corners = filter.sharedMesh.triangles;
            for (var i = 0; i < corners.Length; i += 3)
                yield return ArenaSolids.Face(places[corners[i]], places[corners[i + 1]], places[corners[i + 2]]);
        }
    }
}
