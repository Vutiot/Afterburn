using System;
using System.Collections.Generic;
using System.Linq;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterburn.Sim.Tests
{
    /// <summary>A press must act exactly once, whether a frame runs no tick or several.</summary>
    public sealed class TickRunnerTests : InputTestFixture
    {
        private FlightWorld world;
        private PlayerControls controls;
        private TickRunner runner;
        private Gamepad gamepad;
        private int ticks;
        private int switches;
        private bool enginesWereOn;

        public override void Setup()
        {
            base.Setup();
            gamepad = InputSystem.AddDevice<Gamepad>();
            // Without a cooldown, a Dash used twice would show.
            world = new FlightWorld(tuning: FlightWorld.TuningWith(tuning => tuning.Dash.Cooldown = 0f));
            controls = new PlayerControls(FlightWorld.Load<InputActionAsset>("Client/FlightControls.inputactions"));
            runner = new TickRunner(world.Simulation, controls, FlightWorld.Tuning);
            ticks = switches = 0;
            enginesWereOn = true;
        }

        public override void TearDown()
        {
            controls.Dispose();
            world.Dispose();
            base.TearDown();
        }

        [Test]
        public void OnePressSwitchesTheEnginesOnceInAFrameOfSeveralTicks([Values(1, 2, 7)] int ticksPerFrame)
        {
            Press(gamepad.leftShoulder);
            RunFrame(ticksPerFrame);
            RunFrame(ticksPerFrame);
            Assert.That(ticks, Is.EqualTo(2 * ticksPerFrame));
            Assert.That(switches, Is.EqualTo(1), "Holding the button must not repeat it either.");
            Assert.That(world.Ship.EnginesOn, Is.False);
        }

        [Test]
        public void PressDuringFramesWithoutATickIsKeptForTheNextTick()
        {
            RunFrame(0.3f);
            PressAndRelease(gamepad.leftShoulder);
            RunFrame(0.3f);
            RunFrame(0.3f);
            Assert.That(ticks, Is.EqualTo(0));

            RunFrame(0.3f);
            Assert.That(ticks, Is.EqualTo(1));
            Assert.That(switches, Is.EqualTo(1));
        }

        [Test]
        public void TwoPressesInOneFrameBothCount([Values(0.3f, 1f, 5f)] float ticksPerFrame)
        {
            PressAndRelease(gamepad.leftShoulder);
            PressAndRelease(gamepad.leftShoulder);
            for (var frame = 0; frame < 10; frame++)
                RunFrame(ticksPerFrame);
            Assert.That(switches, Is.EqualTo(2));
            Assert.That(world.Ship.EnginesOn, Is.True);
        }

        [Test]
        public void OnePressDashesOnceInAFrameOfSeveralTicks([Values(1, 2, 7)] int ticksPerFrame)
        {
            Press(gamepad.rightShoulder);
            RunFrame(ticksPerFrame);
            RunFrame(ticksPerFrame);
            Assert.That(world.Ship.Velocity.magnitude,
                Is.InRange(FlightWorld.Tuning.Flight.MaxSpeed, FlightWorld.Tuning.Dash.Speed));
        }

        [Test]
        public void DashPressedDuringFramesWithoutATickIsKeptForTheNextTick()
        {
            RunFrame(0.3f);
            PressAndRelease(gamepad.rightShoulder);
            RunFrame(0.3f);
            RunFrame(0.3f);
            Assert.That(world.Ship.Velocity.magnitude, Is.EqualTo(0f));
            RunFrame(0.3f);
            Assert.That(world.Ship.Velocity.magnitude, Is.GreaterThan(FlightWorld.Tuning.Flight.MaxSpeed));
        }

        [Test]
        public void OnePressFlipsOnceEvenWhenTheButtonIsHeld([Values(0.3f, 1f, 7f)] float ticksPerFrame)
        {
            world.SwitchTo(FlightModel.Rocket);
            Press(gamepad.buttonSouth);
            var flips = 0;
            var flipping = false;
            for (var frame = 0; frame * ticksPerFrame < FlightWorld.Ticks(3f); frame++)
            {
                RunFrame(ticksPerFrame);
                flips += world.Simulation.IsFlipping(0) && !flipping ? 1 : 0;
                flipping = world.Simulation.IsFlipping(0);
            }
            Assert.That(flips, Is.EqualTo(1));
        }

        [Test]
        public void OnePressChangesTheFlightModelOnceInAFrameOfSeveralTicks([Values(1, 2, 7)] int ticksPerFrame)
        {
            Press(gamepad.dpad.right);
            RunFrame(ticksPerFrame);
            RunFrame(ticksPerFrame);
            Assert.That(world.Simulation.Model, Is.EqualTo(FlightModel.Rocket));
            Release(gamepad.dpad.right);
            PressAndRelease(gamepad.dpad.left);
            RunFrame(ticksPerFrame);
            Assert.That(world.Simulation.Model, Is.EqualTo(FlightModel.Hover));
        }

        [Test]
        public void OnePressSwitchesTheSpeedLimitOnceInAFrameOfSeveralTicks([Values(1, 2, 7)] int ticksPerFrame)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Press(gamepad.dpad.up);
            RunFrame(ticksPerFrame);
            RunFrame(ticksPerFrame);
            Assert.That(world.Simulation.SpeedLimitOn, Is.False);
            Release(gamepad.dpad.up);
            PressAndRelease(keyboard.pKey);
            RunFrame(ticksPerFrame);
            Assert.That(world.Simulation.SpeedLimitOn, Is.True);
        }

        [Test]
        public void ClicksOnTheTabsAndTheButtonReachTheSimulationOnce([Values(1, 2, 7)] int ticksPerFrame)
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            var speedLimit = new Rect(0f, 800f, 90f, 40f);
            foreach (var model in new[] { FlightModel.GripDrift, FlightModel.Rocket, FlightModel.Rocket, FlightModel.Hover })
            {
                Click(mouse, Tabs[FlightModels.PlaceOf(model)].center, speedLimit, ticksPerFrame);
                Assert.That(world.Simulation.Model, Is.EqualTo(model));
            }
            Click(mouse, speedLimit.center, speedLimit, ticksPerFrame);
            Assert.That(world.Simulation.Model, Is.EqualTo(FlightModel.Hover));
            Assert.That(world.Simulation.SpeedLimitOn, Is.False);
        }

        [Test]
        public void ControlsReachEveryModelOnOfferAndNoOther()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            foreach (var button in new[] { keyboard.tabKey, gamepad.dpad.right, gamepad.dpad.left })
            {
                AssertReachesThemAll(_ =>
                {
                    PressAndRelease(button);
                    RunFrame(1f);
                });
            }
            AssertReachesThemAll(press => Click(mouse, Tabs[press % Tabs.Length].center, default, 1f));

            void AssertReachesThemAll(Action<int> press)
            {
                var reached = new HashSet<FlightModel>();
                for (var i = 0; i < 2 * Tabs.Length; i++)
                {
                    press(i);
                    reached.Add(world.Simulation.Model);
                }
                Assert.That(reached, Is.EquivalentTo(FlightModels.Offered));
            }
        }

        [Test]
        public void EveryTickIsRunWhateverTheFrameRate([Values(30f, 60f, 144f, 500f)] float framesPerSecond)
        {
            for (var frame = 0; frame < framesPerSecond; frame++)
                RunFrame(FlightWorld.Tuning.TicksPerSecond / framesPerSecond);
            Assert.That(ticks, Is.EqualTo(FlightWorld.Tuning.TicksPerSecond).Within(1));
            Assert.That(runner.Blend, Is.InRange(0f, 1f));
        }

        private static Rect[] Tabs => FlightModels.Offered.Select((_, i) => new Rect(100f * i, 900f, 90f, 40f)).ToArray();

        private void Click(Mouse mouse, Vector2 position, Rect speedLimit, float ticksPerFrame)
        {
            Move(mouse.position, position);
            Press(mouse.leftButton);
            controls.UpdateMouse(Tabs, speedLimit);
            RunFrame(ticksPerFrame);
            Release(mouse.leftButton);
            controls.UpdateMouse(Tabs, speedLimit);
            RunFrame(ticksPerFrame);
        }

        private void RunFrame(float ticksInFrame)
        {
            // A hair more than asked, so that rounding never decides whether a tick runs.
            runner.RunFrame((ticksInFrame + 0.001f) * world.Simulation.TickSeconds, CountTick);
        }

        private void CountTick()
        {
            ticks++;
            if (world.Ship.EnginesOn != enginesWereOn)
                switches++;
            enginesWereOn = world.Ship.EnginesOn;
        }
    }
}
