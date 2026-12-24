using System.Collections.Generic;
using System.Linq;
using Afterburn.Net;
using Afterburn.Rules;
using NUnit.Framework;
using Numerics = System.Numerics;

namespace Afterburn.Sim.Tests
{
    /// <summary>Whatever the network does, each press happens once.</summary>
    public sealed class InputQueueTests
    {
        private static readonly ShipInput Dash = new ShipInput(new Numerics.Vector3(0f, 0f, 1f), 0.5f, dash: true);

        [Test]
        public void MissingInputRepeatsTheSteeringButNotThePress()
        {
            var queue = new InputQueue();
            Assert.That(queue.Take(), Is.EqualTo(ShipInput.None));
            queue.Add(Dash);
            Assert.That(queue.Take(), Is.EqualTo(Dash));
            Assert.That(queue.Take(), Is.EqualTo(Dash.WithoutPresses()));
        }

        [Test]
        public void ShorterQueueKeepsEveryPressAndTheOrder()
        {
            var queue = new InputQueue();
            queue.Add(Dash);
            queue.Add(new ShipInput(default, flip: true));
            queue.Add(Steer(0.3f));
            queue.Add(Steer(0.4f));
            queue.Shorten(2);
            Assert.That(queue.Count, Is.EqualTo(2));
            Assert.That(queue.Take(), Is.EqualTo(Dash));
            Assert.That(queue.Take(), Is.EqualTo(new ShipInput(default, flip: true)));
            queue.Add(Dash);
            queue.Shorten(100);
            Assert.That(queue.Take(), Is.EqualTo(Dash), "The last one always stays.");
        }

        [Test]
        public void DashGoesWhereItsOwnInputSteers()
        {
            var together = InputQueue.Together(Dash, Steer(0.3f));
            Assert.That(together, Is.EqualTo(Dash));
            together = InputQueue.Together(Steer(0.3f), Dash);
            Assert.That(together, Is.EqualTo(Dash));
        }

        [Test]
        public void DashAndTheEnginesAfterItKeepTheirOwnTicks()
        {
            var engines = new ShipInput(default, toggleEngines: true);
            var queue = new InputQueue();
            foreach (var input in new[] { Steer(0.1f), Dash, engines, Steer(0.2f) })
                queue.Add(input);
            queue.Shorten(100);
            Assert.That(queue.Take(), Is.EqualTo(Dash));
            Assert.That(queue.Take(), Is.EqualTo(InputQueue.Together(engines, Steer(0.2f))));
            Assert.That(queue.Count, Is.Zero);
        }

        [Test]
        public void PressOlderThanTheMessageStillCountsOnce()
        {
            var pilot = new RemotePilot(1, 120);
            var message = Message(50, Steer(0.1f));
            message.Older = new[] { (3L, Dash) };
            pilot.Receive(message);
            pilot.Receive(message);
            var taken = Enumerable.Range(0, 5).Select(tick => pilot.Take(tick)).ToArray();
            Assert.That(taken.Count(input => input.Dash), Is.EqualTo(1));
            Assert.That(pilot.Newest, Is.EqualTo(50));
        }

        [Test]
        public void PressInEveryTickDoesNotFillTheHost()
        {
            var pilot = new RemotePilot(1, 120);
            for (var i = 0; i < 100; i++)
                pilot.Receive(Message(1 + 10 * i, Enumerable.Repeat(Dash, 10).ToArray()));
            Assert.That(Enumerable.Range(0, 500).Count(tick => pilot.Take(tick).Dash), Is.LessThanOrEqualTo(120));
        }

        [Test]
        public void TwoPressesOfASwitchLeaveItAsItWas()
        {
            var engines = new ShipInput(default, toggleEngines: true, toggleSpeedLimit: true);
            var twice = InputQueue.Together(engines, engines);
            Assert.That((twice.ToggleEngines, twice.ToggleSpeedLimit), Is.EqualTo((false, false)));
            var once = InputQueue.Together(engines, ShipInput.None);
            Assert.That((once.ToggleEngines, once.ToggleSpeedLimit), Is.EqualTo((true, true)));
        }

        [Test]
        public void ChoicesOfTheHostAreNotLostBetweenTwoTicks()
        {
            var settings = FlightSettings.None.With(FlightModel.Hover, FlightSetting.CruiseSpeed, 100f);
            var choice = new ShipInput(default, nextModel: true, chosenModel: FlightModel.Rocket, settings: settings);
            var together = InputQueue.Together(choice, ShipInput.None);
            Assert.That(together.ChosenModel, Is.EqualTo(FlightModel.Rocket));
            Assert.That(together.NextModel, Is.True);
            Assert.That(together.Settings, Is.EqualTo(settings));
        }

        [Test]
        public void RemoteInputsArriveOnceWhateverTheNetworkRepeats()
        {
            var pilot = new RemotePilot(1, 120);
            pilot.Receive(Message(1, Dash, Steer(0.1f)));
            pilot.Receive(Message(1, Dash, Steer(0.1f), Steer(0.2f)));
            pilot.Receive(Message(2, Steer(0.1f)));
            Assert.That(pilot.Newest, Is.EqualTo(3));
            var taken = Enumerable.Range(0, 5).Select(tick => pilot.Take(tick)).ToArray();
            Assert.That(taken.Select(input => input.Yaw), Is.EqualTo(new[] { 0.5f, 0.1f, 0.2f, 0.2f, 0.2f }));
            Assert.That(taken.Count(input => input.Dash), Is.EqualTo(1));
        }

        [Test]
        public void RemotePilotCatchesUpAfterAPauseWithoutLosingAPress()
        {
            var pilot = new RemotePilot(1, 120);
            var number = 1L;
            pilot.Receive(Message(number, Enumerable.Range(0, 40).Select(i => i == 20 ? Dash : Steer(0f)).ToArray()));
            number += 40;
            var taken = new List<ShipInput>();
            for (var tick = 0; tick < 240; tick++)
            {
                pilot.Receive(Message(number++, Steer(0f)));
                taken.Add(pilot.Take(tick));
            }
            Assert.That(taken.Count(input => input.Dash), Is.EqualTo(1));
            // The next press comes within a few ticks again, and not a third of a second later.
            pilot.Receive(Message(number, new ShipInput(default, flip: true)));
            var waited = 0;
            while (!pilot.Take(240 + waited).Flip)
                waited++;
            Assert.That(waited, Is.LessThanOrEqualTo(3));
        }

        [Test]
        public void DelayCountsTheInputsThatStillWait()
        {
            var pilot = new RemotePilot(1, 120);
            // The newest of three inputs belongs to the picture of tick 10, and its turn comes in tick 22.
            var message = Message(1, Steer(0f), Steer(0f), Steer(0f));
            message.ShownTick = 10;
            pilot.Receive(message);
            pilot.Take(20);
            Assert.That(pilot.Delay, Is.EqualTo(12f));
        }

        [Test]
        public void NobodyCanMakeTheHostRememberForever()
        {
            var pilot = new RemotePilot(1, 120);
            for (var i = 0; i < 100; i++)
                pilot.Receive(Message(1 + 40 * i, new ShipInput[40]));
            var waiting = 0;
            // An empty queue repeats the last input, so a mark at the end tells how long it was.
            pilot.Receive(Message(4001, new ShipInput(default, flip: true)));
            while (!pilot.Take(waiting).Flip)
                waiting++;
            Assert.That(waiting, Is.LessThanOrEqualTo(120));
        }

        [Test]
        public void HostWaitsAsLongAsWantedAndEachPressStillCountsOnce()
        {
            var pilot = new LocalPilot();
            var pressedAt = 30;
            var taken = Enumerable.Range(0, 60)
                .Select(tick => pilot.Take(tick == pressedAt ? Dash : ShipInput.None, 5.4f)).ToArray();
            Assert.That(pilot.Delay, Is.EqualTo(5));
            Assert.That(taken.Count(input => input.Dash), Is.EqualTo(1));
            Assert.That(taken.ToList().FindIndex(input => input.Dash), Is.EqualTo(pressedAt + 5));

            var after = Enumerable.Range(0, 20).Select(tick => pilot.Take(tick == 2 ? Dash : ShipInput.None, 0f)).ToArray();
            Assert.That(after.Count(input => input.Dash), Is.EqualTo(1));
            Assert.That(pilot.Take(Dash, 0f).Dash, Is.True, "Without a delay it happens at once.");
        }

        private static ShipInput Steer(float yaw) => new ShipInput(default, yaw);

        private static InputMessage Message(long first, params ShipInput[] inputs) =>
            new InputMessage { First = first, Inputs = inputs };
    }
}
