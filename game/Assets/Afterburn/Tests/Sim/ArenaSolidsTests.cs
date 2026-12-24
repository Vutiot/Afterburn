using System.Collections.Generic;
using System.Linq;
using Afterburn.Arenas.Editor;
using NUnit.Framework;
using UnityEngine;
using Face = System.ValueTuple<UnityEngine.Vector3Int, UnityEngine.Vector3Int, UnityEngine.Vector3Int>;

namespace Afterburn.Sim.Tests
{
    /// <summary>What the import of an arena model notices.</summary>
    public sealed class ArenaSolidsTests
    {
        private static readonly Face[] Rock = Cube(0, 0, 0, 10);

        [Test]
        public void SoundSolidsAreFine()
        {
            Assert.That(ArenaSolids.FindProblem(Rock), Is.Null);
            Assert.That(ArenaSolids.FindTurned(Rock), Is.Empty);
        }

        [Test]
        public void SolidsMayTouchAlongAnEdge()
        {
            var faces = Rock.Concat(Cube(10, 0, 10, 10)).ToArray();
            Assert.That(ArenaSolids.FindTurned(faces), Is.Empty);
            Assert.That(ArenaSolids.FindProblem(faces), Is.Null);
        }

        [Test]
        public void SingleFaceTheWrongWayIsFound()
        {
            var faces = Rock.ToArray();
            faces[3] = Turn(faces[3]);
            Assert.That(ArenaSolids.FindTurned(faces), Is.EquivalentTo(new[] { faces[3] }));
            Assert.That(ArenaSolids.FindProblem(faces), Does.Contain("different ways"));
        }

        [TestCase(20)]
        [TestCase(10, Description = "It touches the other one along an edge.")]
        public void WholeSolidInsideOutIsFound(int x)
        {
            var faces = Rock.Concat(Cube(x, 0, 10, 10).Select(Turn)).ToArray();
            Assert.That(ArenaSolids.FindProblem(faces), Does.Contain("inside out"));
        }

        [Test]
        public void CaveAroundEverythingLooksInside()
        {
            var cave = Cube(-50, -50, -50, 200).Select(Turn).ToArray();
            Assert.That(ArenaSolids.FindProblem(cave.Concat(Rock).ToArray()), Is.Null);
            Assert.That(ArenaSolids.FindProblem(cave.Concat(Rock.Select(Turn)).ToArray()), Does.Contain("inside out"));
        }

        [Test]
        public void SurfaceWithAnOpenRimIsNotASolid() =>
            Assert.That(ArenaSolids.FindProblem(Rock.Take(10).Select(Turn).Concat(Cube(40, 0, 0, 10)).ToArray()), Is.Null);

        /// <summary>All the faces would seem wrong then, so nothing may be turned.</summary>
        [Test]
        public void SolidThatIsThereTwiceIsFound()
        {
            var faces = Rock.Concat(Rock).ToArray();
            Assert.That(ArenaSolids.FindDouble(faces), Does.Contain("twice"));
            Assert.That(ArenaSolids.FindDouble(Rock), Is.Null);
        }

        private static Face Turn(Face face) => ArenaSolids.Face(face.Item1, face.Item3, face.Item2);

        private static Face[] Cube(int x, int y, int z, int size)
        {
            var faces = new List<Face>();
            var axes = new[] { Vector3Int.right, Vector3Int.up, new Vector3Int(0, 0, 1) };
            var corner = new Vector3Int(x, y, z);
            for (var i = 0; i < 3; i++)
            {
                var (n, u, v) = (axes[i] * size, axes[(i + 1) % 3] * size, axes[(i + 2) % 3] * size);
                AddSquare(corner, v, u);
                AddSquare(corner + n, u, v);
            }
            return faces.ToArray();

            void AddSquare(Vector3Int from, Vector3Int u, Vector3Int v)
            {
                faces.Add(ArenaSolids.Face(from, from + u, from + u + v));
                faces.Add(ArenaSolids.Face(from, from + u + v, from + v));
            }
        }
    }
}
