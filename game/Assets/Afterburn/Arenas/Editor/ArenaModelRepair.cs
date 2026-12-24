using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Afterburn.Arenas.Editor
{
    /// <summary>
    /// Turns the few faces round that an arena model has the wrong way. Nothing would stop a Ship there, and
    /// the player would see through the rock.
    /// </summary>
    public sealed class ArenaModelRepair : AssetPostprocessor
    {
        // Metres. The models have details of a few centimetres.
        const float SamePlace = 0.001f;

        /// <summary>Unity imports the models again when this changes.</summary>
        public override uint GetVersion() => 1;

        void OnPostprocessModel(GameObject model)
        {
            if (!assetPath.StartsWith(ArenaPrefabs.Folder + "/arena-")) return;
            var filters = model.GetComponentsInChildren<MeshFilter>();
            var solid = filters.Where(filter => filter.name.StartsWith("Collider")).SelectMany(Faces).ToArray();
            var wrong = FindWrong(solid);
            if (wrong.Count == 0) return;
            foreach (var filter in filters)
                Turn(filter, wrong);
            Debug.Log($"{assetPath}: {wrong.Count} faces were the wrong way round.");
        }

        /// <summary>Two neighbours go along their common edge in opposite directions, unless one of them is wrong.</summary>
        static HashSet<(Vector3Int, Vector3Int, Vector3Int)> FindWrong((Vector3Int, Vector3Int, Vector3Int)[] faces)
        {
            var uses = faces.SelectMany(Edges).GroupBy(edge => edge).ToDictionary(edge => edge.Key, edge => edge.Count());
            // The neighbour of a wrong face has one such edge too, but a wrong face has at least two.
            return new HashSet<(Vector3Int, Vector3Int, Vector3Int)>(
                faces.Where(face => Edges(face).Count(edge => uses[edge] > 1) > 1));
        }

        static void Turn(MeshFilter filter, HashSet<(Vector3Int, Vector3Int, Vector3Int)> wrong)
        {
            var mesh = filter.sharedMesh;
            var corners = mesh.triangles;
            var faces = Faces(filter).ToArray();
            for (var face = 0; face < faces.Length; face++)
            {
                if (wrong.Contains(faces[face]))
                    (corners[3 * face + 1], corners[3 * face + 2]) = (corners[3 * face + 2], corners[3 * face + 1]);
            }
            mesh.triangles = corners;
        }

        static IEnumerable<(Vector3Int, Vector3Int, Vector3Int)> Faces(MeshFilter filter)
        {
            var places = filter.sharedMesh.vertices
                .Select(place => Vector3Int.RoundToInt(filter.transform.TransformPoint(place) / SamePlace)).ToArray();
            var corners = filter.sharedMesh.triangles;
            for (var i = 0; i < corners.Length; i += 3)
                yield return First(places[corners[i]], places[corners[i + 1]], places[corners[i + 2]]);
        }

        /// <summary>The same face in every mesh, whatever corner it starts with there.</summary>
        static (Vector3Int, Vector3Int, Vector3Int) First(Vector3Int a, Vector3Int b, Vector3Int c)
        {
            if (Before(b, a) && !Before(c, b)) return (b, c, a);
            return Before(c, a) ? (c, a, b) : (a, b, c);
        }

        static bool Before(Vector3Int one, Vector3Int other) =>
            (one.x, one.y, one.z).CompareTo((other.x, other.y, other.z)) < 0;

        static IEnumerable<(Vector3Int, Vector3Int)> Edges((Vector3Int a, Vector3Int b, Vector3Int c) face)
        {
            yield return (face.a, face.b);
            yield return (face.b, face.c);
            yield return (face.c, face.a);
        }
    }
}
