---
name: 'Afterburn, First Playable'
type: architecture-spine
purpose: build-substrate
altitude: feature
paradigm: 'host-authoritative fixed-tick simulation with a separate presentation layer'
scope: 'The first playable version: flight, impacts, Force Field, Cargo, Rounds and 1v1 local network play'
status: final
created: '2026-12-23'
updated: '2026-12-23'
binds: [FR-1, FR-2, FR-3, FR-4, FR-5, FR-6, FR-7, FR-8, FR-9, FR-10, FR-11, FR-12, FR-13, FR-14, FR-15, FR-16, FR-17, FR-18]
sources: ['../../prds/prd-Afterburn-2026-12-23/prd.md']
companions: []
---

# Architecture Spine: Afterburn, First Playable

Terms follow the PRD glossary.

## Design Paradigm

One **host-authoritative, fixed-tick simulation** decides everything. Presentation only shows its state. Inputs go in, snapshots come out.

| Layer | Assembly | Holds |
| --- | --- | --- |
| Rules | `Afterburn.Rules` | Pure C#: damage, cooldowns, Cargo, Rounds, tick order. No `UnityEngine` reference |
| Simulation | `Afterburn.Sim` | Ship forces, PhysX stepping, contacts; calls Rules |
| Network | `Afterburn.Net` | Hosting, joining, input and snapshot messages |
| Presentation | `Afterburn.Client` | Input reading, cameras, HUD, sound, effects, menus |

```mermaid
graph TD
  Client[Afterburn.Client] --> Net[Afterburn.Net]
  Client --> Sim[Afterburn.Sim]
  Net --> Sim
  Client --> Rules[Afterburn.Rules]
  Net --> Rules
  Sim --> Rules
```

## Invariants & Rules

### AD-1: The simulation never depends on presentation

- **Binds:** all
- **Prevents:** game rules hidden in cameras, effects or UI, which could not be tested or run without a screen
- **Rule:** Dependencies follow the diagram only. A full Match must run with no camera, sound, UI or network loaded.

### AD-2: One entry point advances the game

- **Binds:** FR-1 to FR-12, FR-18
- **Prevents:** state changing in several `Update` or `FixedUpdate` methods, in an unpredictable order
- **Rule:** Only `MatchSimulation.Step(inputs)` changes game state. It runs at a fixed 120 ticks per second *(tunable)* and advances physics through `SimulationMode.Script`. Game time is counted in ticks, never read from the clock. The caller decides how fast to call it, so the same code runs in real time or accelerated.

### AD-3: Every tick runs in the same order

- **Binds:** FR-3 to FR-12
- **Prevents:** two features disagreeing on simultaneous events
- **Rule:** 1. inputs; 2. forces, Dash, Force Field; 3. physics step; 4. impacts and damage; 5. destruction and Cargo drop; 6. pick-up; 7. delivery; 8. timers and returns. If several players touch the free Cargo in one tick, the nearest to its centre takes it; on an exact tie, nobody does until the next tick.

### AD-4: The host decides, clients ask

- **Binds:** FR-16, fairness
- **Prevents:** two PCs reaching different results
- **Rule:** Only the host runs `MatchSimulation`. A client sends inputs and displays snapshots. It never decides a position, impact, destruction, pick-up or score. Solo flight uses the same path with a host and no remote player.

### AD-5: Every input takes the same path

- **Binds:** FR-16, FR-17, FR-18, fairness
- **Prevents:** a host advantage, and separate code for local, remote or computer players
- **Rule:** Each player is a source of `ShipInput`, whether it comes from a controller, the network, a test or a future bot. All go through one queue stamped with ticks. The host's own inputs are delayed to match the client's measured delay, up to a tunable cap.

### AD-6: Snapshots belong to us

- **Binds:** FR-15, FR-16
- **Prevents:** Unity's network components and the simulation both moving a Ship
- **Rule:** Netcode for GameObjects handles connections and messages only. `NetworkRigidbody` and `NetworkTransform` are not used on Ships or Cargo. Inputs and snapshots are sent unreliably. Each input message repeats the latest unacknowledged ticks, so a lost message never loses a Dash or a drop. Each snapshot holds the full state. On clients, Ships are visuals interpolated between snapshots, with no Rigidbody.

### AD-7: One way to push, one way to hurt

- **Binds:** FR-1 to FR-7
- **Prevents:** each ability inventing its own physics or damage
- **Rule:** Every push is an impulse or force applied through `ShipBody`; nothing else writes velocity or position, with two exceptions: the reset on return and Round start, and the wall guard in `ShipBody`, which runs right after physics, keeps no state, and moves a Ship back or slides it along the wall when a physics step has carried it through an arena surface. Only `ImpactResolver` causes damage, using the Ship's speed into the surface just before contact. The floor uses the same resolver with its own threshold. One contact counts once per Ship until they separate. Ship-to-Ship contact causes no damage.

### AD-8: Match state has one owner

- **Binds:** FR-3, FR-4, FR-7 to FR-12, FR-14, FR-15
- **Prevents:** duplicate Cargo, two Carriers, or a Round won twice
- **Rule:** `MatchState` in Rules is the only holder of Hull values, cooldowns, the Carrier, Cargo position, score, Round phase and timers. Sim owns only Ship position, rotation, velocity and Engine state. Other code requests a change or reads it. The Carrier is a player ID or none. `MatchState` also records whether the Cargo has been picked up this Round; the HUD and hunt camera show its position only from then on (FR-14, FR-15). The Cargo is not a physics body.

### AD-9: No hidden chance

- **Binds:** quality requirement "No hidden chance"
- **Prevents:** results that differ for the same play
- **Rule:** Rules and Sim never use random values. The future power draw happens once per Round, on the host, outside `Step`, and is then sent as part of the Round's state.

### AD-10: Tuning lives in one place

- **Binds:** all *(tunable)* values
- **Prevents:** numbers scattered in code, or two PCs playing with different values
- **Rule:** Every tunable value is a field of one `GameTuning` asset, passed to the simulation as plain data. The host's values apply to the Match and are sent to the client on joining.

### AD-11: Never assume two players

- **Binds:** FR-8, FR-11, FR-12, FR-16
- **Prevents:** a rewrite for 2v2 and 3v3
- **Rule:** Code iterates over players and teams. Each player has a team ID, and scores belong to teams. Only menu settings limit this version to 1v1.

### AD-12: The arena is data

- **Binds:** FR-5, FR-11, FR-13
- **Prevents:** rules that only work in one arena
- **Rule:** An arena is one prefab with static colliders and markers for Point A, Point B, team starts and the floor. The simulation finds places through markers, never through names or coordinates in code.

## Consistency Conventions

| Concern | Convention |
| --- | --- |
| Names | Use PRD glossary words in code: `Ship`, `Hull`, `Cargo`, `Carrier`, `Round`, `ForceField` |
| Units | Metres, seconds in tuning, ticks in state; Y is up. Rules uses `System.Numerics` vectors, converted only in Sim |
| Player and team IDs | Small integers given by the host on joining |
| Events | The simulation outputs a list of events per tick (impact, destroyed, picked up, delivered). Snapshots repeat recent events with their tick, so a lost message loses nothing and each event is shown once |
| Errors | A lost connection ends the Match and returns to the menu with a message; the simulation never hides an invalid state |
| Tests | Rules: plain C# tests. Simulation: Unity tests that call `Step` without rendering. Feel: played by a person |

## Stack

| Name | Version |
| --- | --- |
| Unity | 6000.7 (6.7 LTS), latest patch when the project is created |
| Netcode for GameObjects | 3.2.0 |
| Physics | Unity 3D physics (PhysX), bundled with 6000.7 |
| Rendering | Universal Render Pipeline, bundled with 6000.7 |
| Input | Input System, release verified for 6000.7 |
| Tests | Unity Test Framework, release verified for 6000.7 |

## Structural Seed

```mermaid
sequenceDiagram
  participant C as Client PC
  participant H as Host PC
  C->>H: ShipInput (tick)
  Note over H: Host input delayed to match
  H->>H: MatchSimulation.Step
  H-->>C: Snapshot (full state, recent events)
  Note over C: Interpolate and display
```

```text
Assets/Afterburn/
  Rules/    # pure C#, also testable without Unity
  Sim/      # forces, physics step, contacts
  Net/      # connection and messages
  Client/   # input, cameras, HUD, menus
  Arenas/   # arena prefabs
  Tuning/   # GameTuning asset
  Tests/    # Rules and Sim tests
```

**Environments.** Windows builds only. One PC hosts, the other joins with the host's local IP address, shown on the host's screen. There is no server, account or online service. Rules tests run anywhere; simulation tests need a machine with Unity installed. Builds are shared as a folder.

## Capability Map

| Area | Lives in | Governed by |
| --- | --- | --- |
| Flight, Dash (FR-1 to FR-3) | Sim | AD-2, AD-7, AD-10 |
| Impacts, floor, Ram, Force Field (FR-4 to FR-7) | Sim, Rules | AD-3, AD-7 |
| Return, Cargo, Rounds (FR-8 to FR-12) | Rules | AD-3, AD-8, AD-11 |
| Arena (FR-13) | Arenas | AD-12 |
| Cameras, HUD (FR-14, FR-15) | Client | AD-1, AD-6 |
| Local network (FR-16) | Net | AD-4, AD-5, AD-6 |
| Controls, solo flight (FR-17, FR-18) | Client, Sim | AD-4, AD-5 |

## Deferred

- **Client-side prediction.** Not in this version. In step 2 of the PRD, measure the delay from input to visible reaction and play on the client PC. If the delay is noticeable, add prediction of the player's own Ship, using `Step` and snapshots. Unity's own prediction for GameObjects is a first iteration, released in November 2026; review it then.
- **Remote play.** Needs prediction, a way to connect across the internet and probably a dedicated server. AD-1 and AD-4 keep this possible.
- **Computer players.** No training now. AD-1, AD-2 and AD-5 allow running without a screen, accelerated, with a bot as an input source. Check the achieved speed before planning any training.
- **Finding a host automatically.** Typing an address is enough for the first version.
- **Power system.** Force Field is the only power. Design a shared form when EMP and Grappling Hook are added.
- **Art, sound direction, installers and automated builds.** Not needed to learn whether the game is fun.
