using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Edge = System.ValueTuple<UnityEngine.Vector3Int, UnityEngine.Vector3Int>;
using Face = System.ValueTuple<UnityEngine.Vector3Int, UnityEngine.Vector3Int, UnityEngine.Vector3Int>;

namespace Afterburn.Arenas.Editor
{
    /// <summary>
    /// What must be true of the faces that stop a Ship. Their corners are in whole millimetres, so equal
    /// places are equal in every mesh.
    /// </summary>
    public static class ArenaSolids
    {
        /// <summary>The same for every order of the corners that looks the same way.</summary>
        public static Face Face(Vector3Int a, Vector3Int b, Vector3Int c)
        {
            if (Before(b, a) && !Before(c, b)) return (b, c, a);
            return Before(c, a) ? (c, a, b) : (a, b, c);
        }

        /// <summary>
        /// Single faces that look the wrong way: two neighbours go along their common edge in opposite
        /// directions, unless one of them is wrong.
        /// </summary>
        public static HashSet<Face> FindTurned(IReadOnlyList<Face> faces)
        {
            var uses = Uses(faces);
            // The neighbour of a wrong face has one such edge too, but a wrong face has at least two.
            return new HashSet<Face>(faces.Where(face => Edges(face).Count(edge => IsWrong(edge, uses)) > 1));
        }

        /// <summary>Explains where a face is present twice, or returns null. Its neighbours then all seem wrong.</summary>
        public static string FindDouble(IReadOnlyList<Face> faces)
        {
            var seen = new HashSet<Face>();
            foreach (var face in faces)
            {
                if (!seen.Add(face))
                    return $"The face at {Place(face.Item1)} is there twice.";
            }
            return null;
        }

        /// <summary>Explains the first thing that is wrong and cannot be repaired here, or returns null.</summary>
        public static string FindProblem(IReadOnlyList<Face> faces)
        {
            var uses = Uses(faces);
            foreach (var edge in uses.Keys)
            {
                if (IsWrong(edge, uses))
                    return $"The faces at {Place(edge.Item1)} look different ways.";
            }

            // Only the cave around everything else may be hollow: the biggest one, that all the others are in, at
            // least with a part.
            var solids = Solids(faces, uses);
            foreach (var solid in solids)
            {
                if (solid.volume < 0.0 && !solids.All(other => Overlap(solid.box, other.box) && Size(other.box) <= Size(solid.box)))
                    return $"The solid at {Place(solid.box.min)} to {Place(solid.box.max)} is inside out.";
            }
            return null;
        }

        /// <summary>Two solids that touch along an edge use it twice in each direction, and that is fine.</summary>
        static bool IsWrong(Edge edge, Dictionary<Edge, List<int>> uses) =>
            uses[edge].Count > 1 && uses[edge].Count > Count(uses, Back(edge));

        /// <summary>The closed surfaces, with the volume in them. It is below 0 when they look inside.</summary>
        static List<(double volume, BoundsInt box)> Solids(IReadOnlyList<Face> faces, Dictionary<Edge, List<int>> uses)
        {
            var parts = new Groups(faces.Count);
            var shared = new List<Edge>();
            foreach (var (edge, users) in uses)
            {
                if (users.Count == 1 && Count(uses, Back(edge)) == 1)
                    parts.Join(users[0], uses[Back(edge)][0]);
                else
                    shared.Add(edge);
            }
            // Solids that only touch stay apart, if each of them is closed without the other.
            var open = Open();
            foreach (var edge in shared)
            {
                var users = uses[edge].Concat(uses.TryGetValue(Back(edge), out var back) ? back : new List<int>())
                    .Where(face => open.Contains(parts.Of(face))).ToArray();
                foreach (var face in users)
                    parts.Join(users[0], face);
            }
            open = Open();
            return Enumerable.Range(0, faces.Count).GroupBy(parts.Of).Where(part => !open.Contains(part.Key))
                .Select(part => Measure(part.Select(face => faces[face]).ToArray())).ToList();

            HashSet<int> Open()
            {
                var found = new HashSet<int>();
                foreach (var edge in shared)
                {
                    var back = uses.TryGetValue(Back(edge), out var others) ? others : new List<int>();
                    foreach (var part in uses[edge].Select(parts.Of).Distinct())
                    {
                        if (uses[edge].Count(face => parts.Of(face) == part) != back.Count(face => parts.Of(face) == part))
                            found.Add(part);
                    }
                }
                return found;
            }
        }

        static (double, BoundsInt) Measure(Face[] faces)
        {
            var from = faces[0].Item1;
            var (volume, min, max) = (0.0, from, from);
            foreach (var (a, b, c) in faces)
            {
                foreach (var corner in new[] { a, b, c })
                    (min, max) = (Vector3Int.Min(min, corner), Vector3Int.Max(max, corner));
                var (u, v, w) = (a - from, b - from, c - from);
                volume += u.x * ((double)v.y * w.z - (double)v.z * w.y)
                    + u.y * ((double)v.z * w.x - (double)v.x * w.z)
                    + u.z * ((double)v.x * w.y - (double)v.y * w.x);
            }
            var box = new BoundsInt();
            box.SetMinMax(min, max);
            return (volume / 6.0, box);
        }

        static double Size(BoundsInt box) => (double)box.size.x * box.size.y * box.size.z;

        static bool Overlap(BoundsInt box, BoundsInt other) =>
            box.xMin < other.xMax && other.xMin < box.xMax && box.yMin < other.yMax && other.yMin < box.yMax
            && box.zMin < other.zMax && other.zMin < box.zMax;

        static Dictionary<Edge, List<int>> Uses(IReadOnlyList<Face> faces)
        {
            var uses = new Dictionary<Edge, List<int>>();
            for (var i = 0; i < faces.Count; i++)
            {
                foreach (var edge in Edges(faces[i]))
                {
                    if (!uses.TryGetValue(edge, out var users))
                        uses[edge] = users = new List<int>(1);
                    users.Add(i);
                }
            }
            return uses;
        }

        static int Count(Dictionary<Edge, List<int>> uses, Edge edge) =>
            uses.TryGetValue(edge, out var users) ? users.Count : 0;

        static Edge[] Edges(Face face) =>
            new Edge[] { (face.Item1, face.Item2), (face.Item2, face.Item3), (face.Item3, face.Item1) };

        static Edge Back(Edge edge) => (edge.Item2, edge.Item1);

        static bool Before(Vector3Int one, Vector3Int other) =>
            (one.x, one.y, one.z).CompareTo((other.x, other.y, other.z)) < 0;

        static string Place(Vector3Int millimetres) => ((Vector3)millimetres / 1000f).ToString("F2");

        /// <summary>Faces that belong together.</summary>
        sealed class Groups
        {
            readonly int[] next;

            public Groups(int count) => next = Enumerable.Range(0, count).ToArray();

            public int Of(int member)
            {
                while (next[member] != member)
                    member = next[member] = next[next[member]];
                return member;
            }

            public void Join(int one, int other) => next[Of(one)] = Of(other);
        }
    }
}
