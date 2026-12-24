using System;
using Afterburn.Client;
using Afterburn.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace Afterburn.Sim.Tests
{
    /// <summary>From one arena to the next.</summary>
    public sealed class FlightChoicesTests : InputTestFixture
    {
        private readonly SimulatedMouseLock mouseLock = new SimulatedMouseLock();

        public override void TearDown()
        {
            FlightChoices.Forget();
            base.TearDown();
        }

        [Test]
        public void NextArenaKeepsTheModelTheLimitAndTheMouse([Values] bool mouseSteers, [Values] bool panelOpen)
        {
            InAnArena((world, controls, panel) =>
            {
                world.Step(new ShipInput(default, toggleSpeedLimit: true, chosenModel: FlightModel.Rocket));
                controls.MouseCaptured = mouseSteers;
                if (panelOpen)
                    panel.Toggle();
                FlightChoices.Keep(world.Simulation, controls, panel);
            });
            InAnArena((world, controls, _) =>
            {
                Assert.That(world.Simulation.SpeedLimitOn, "It starts with the limit.");
                FlightChoices.GiveBack(world.Simulation, controls);
                Assert.That(world.Simulation.Model, Is.EqualTo(FlightModel.Rocket));
                Assert.That(world.Simulation.SpeedLimitOn, Is.False);
                Assert.That(controls.MouseCaptured, Is.EqualTo(mouseSteers));
            });
        }

        [Test]
        public void ChoiceIsUsedOnceAndANewGameStartsWithoutOne([Values] bool used)
        {
            InAnArena((world, controls, panel) =>
            {
                world.Step(new ShipInput(default, chosenModel: FlightModel.Rocket));
                FlightChoices.Keep(world.Simulation, controls, panel);
                if (used)
                    FlightChoices.GiveBack(world.Simulation, controls);
                else
                    FlightChoices.Forget();
            });
            InAnArena((world, controls, _) =>
            {
                FlightChoices.GiveBack(world.Simulation, controls);
                Assert.That(world.Simulation.Model, Is.EqualTo(FlightModel.Hover));
                Assert.That(world.Simulation.Tick, Is.Zero, "Nothing to do.");
            });
        }

        /// <summary>Hover, with the speed limit and a free mouse.</summary>
        private void InAnArena(Action<FlightWorld, PlayerControls, SettingsPanel> test)
        {
            var asset = FlightWorld.Load<InputActionAsset>("Client/FlightControls.inputactions");
            var owner = new GameObject("Flight");
            mouseLock.On = false;
            var controls = new PlayerControls(asset, mouseLock);
            try
            {
                using var world = new FlightWorld();
                var panel = owner.AddComponent<SettingsPanel>();
                panel.Begin(asset, controls, world.Simulation, owner.AddComponent<FlightComparison>());
                test(world, controls, panel);
            }
            finally
            {
                Object.DestroyImmediate(owner);
                controls.Dispose();
            }
        }
    }
}
