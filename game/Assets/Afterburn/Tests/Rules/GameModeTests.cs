using System.Linq;
using Afterburn.Rules;
using NUnit.Framework;

namespace Afterburn.Rules.Tests
{
    public sealed class GameModeTests
    {
        [Test]
        public void DuelPutsTheHostAndTheGuestInTwoTeams()
        {
            Assert.That(GameMode.Duel.TeamOfEach(), Is.EqualTo(new[] { 0, 1 }));
        }

        [TestCase("1v1", 2, new[] { 0, 1 })]
        [TestCase("1v1v1", 3, new[] { 0, 1, 2 })]
        [TestCase("1v1v1v1", 4, new[] { 0, 1, 2, 3 })]
        [TestCase("2v2", 4, new[] { 0, 1, 0, 1 })]
        [TestCase("2v2v2", 6, new[] { 0, 1, 2, 0, 1, 2 })]
        public void EveryModeDealsPlayersToTeamsInTurn(string name, int players, int[] teams)
        {
            var mode = GameMode.All.Single(each => each.Name == name);
            Assert.That(mode.Players, Is.EqualTo(players));
            Assert.That(mode.TeamOfEach(), Is.EqualTo(teams));
        }

        [Test]
        public void NextGoesRoundAllModes()
        {
            var mode = GameMode.Duel;
            var seen = Enumerable.Range(0, GameMode.All.Count).Select(_ => mode = GameMode.Next(mode)).ToArray();
            Assert.That(seen.Last(), Is.SameAs(GameMode.Duel));
            Assert.That(seen.Distinct().Count(), Is.EqualTo(GameMode.All.Count));
        }

        [Test]
        public void SessionWithoutModeKeepsTwoTeams()
        {
            Assert.That(GameMode.OfPlayers(3).TeamOfEach(), Is.EqualTo(new[] { 0, 1, 0 }));
        }
    }
}
