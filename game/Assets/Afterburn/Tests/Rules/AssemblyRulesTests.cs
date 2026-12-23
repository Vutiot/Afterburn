using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class AssemblyRulesTests
    {
        [TestCase("Afterburn.Rules", new string[0])]
        [TestCase("Afterburn.Sim", new[] { "Afterburn.Rules" })]
        [TestCase("Afterburn.Net", new[] { "Afterburn.Rules", "Afterburn.Sim" })]
        [TestCase("Afterburn.Client", new[] { "Afterburn.Rules", "Afterburn.Sim", "Afterburn.Net" })]
        public void DependenciesFollowTheArchitecture(string name, string[] allowed)
        {
            var used = References(name).Where(reference => reference.StartsWith("Afterburn."));
            Assert.That(used, Is.SubsetOf(allowed));
        }

        [Test]
        public void RulesDoesNotReferenceUnity()
        {
            Assert.That(References("Afterburn.Rules"), Has.None.StartsWith("UnityEngine").And.None.StartsWith("UnityEditor"));
        }

        [Test]
        public void SimulationDoesNotReadDevices()
        {
            Assert.That(References("Afterburn.Sim"), Has.None.StartsWith("Unity.InputSystem"));
        }

        private static string[] References(string name) =>
            Assembly.Load(name).GetReferencedAssemblies().Select(reference => reference.Name).ToArray();
    }
}
