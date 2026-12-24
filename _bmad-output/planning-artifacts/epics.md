---
status: draft
stepsCompleted: [1, 2, 3, 4]
inputDocuments:
  - prds/prd-Afterburn-2026-12-23/prd.md
  - architecture/architecture-Afterburn-2026-12-23/ARCHITECTURE-SPINE.md
  - briefs/brief-Afterburn-2026-12-23/brief.md
---

# Afterburn: Epic Breakdown

The epics follow the three build steps of the [PRD](prds/prd-Afterburn-2026-12-23/prd.md). Only Epic 1 is broken into stories: what we learn from flying will shape the next two. FR numbers refer to the PRD and AD numbers to the [architecture](architecture/architecture-Afterburn-2026-12-23/ARCHITECTURE-SPINE.md).

## Epic List

| Epic | Outcome | Requirements | Gate to the next epic |
| --- | --- | --- | --- |
| 1. Fly | Al flies alone in the arena and enjoys it | FR-1 to FR-5, FR-13, FR-14, FR-17, FR-18, and FR-8 in solo form | Flying alone is still fun after 10 minutes |
| 2. Shove | Two players on two PCs shove each other into walls | FR-6, FR-7, FR-8 with teams, FR-16 | Both players want to do it again |
| 3. Hunt | Two players fight over the Cargo and finish a Match | FR-9 to FR-12, FR-15 | A friend asks for a rematch unprompted |

## Rules for Every Story

- **Tests first.** Turn the acceptance criteria into automated tests before writing the feature. Criteria marked *(played)* are checked by Al with a controller.
- **Done** means: tests pass, the game runs in the Unity editor without errors, Al has done the played checks, and the code follows the architecture.
- **Forbidden everywhere:** changing game state outside `MatchSimulation.Step`; random values in Rules or Sim; tunable numbers written in code; `UnityEngine` in Rules; editing `_bmad/` or `.claude/`.

## Epic 1: Fly

Al can fly alone, cut the Engines, fall, Dash and crash in a large arena, and can tune how it feels.

### Story 1.1: Hover in a test room

As a player, I want to hover and move freely in a simple room, so that I can feel the first version of flight.

**Acceptance criteria:**

- **Given** a new Unity 6000.7 project with the four assemblies from the architecture, **when** the tests run, **then** they pass, and a test confirms that Rules does not reference `UnityEngine`.
- **Given** a hovering Ship with no input, **when** 5 seconds of ticks pass, **then** its speed is close to zero and its height is unchanged.
- **Given** full input in any direction, up and down included, **when** ticks pass, **then** the Ship moves that way and never exceeds the maximum speed in `GameTuning`.
- **Given** the same start and inputs on the same PC, **when** the simulation runs twice, **then** both runs end in the same state.
- **Given** a controller, **when** Al flies in the room with a simple follow camera, **then** the Ship moves and turns as expected *(played)*.

**Verified by:** Rules and Sim tests that run without rendering; a short flight.
**Out of scope:** Engine cut, damage, menus, networking, final Ship model.
**Forbidden:** adding Netcode for GameObjects; a second path for player input outside `ShipInput`.

### Story 1.2: Cut and relight the Engines

As a player, I want to cut my Engines and fall, so that I can use gravity in my moves.

**Acceptance criteria:**

- **Given** a moving Ship, **when** the Engines are cut, **then** it keeps its momentum and accelerates downward at the tuned gravity.
- **Given** a falling Ship, **when** the player steers, **then** it rotates but gains no thrust.
- **Given** a falling Ship, **when** the Engines are relit, **then** thrust returns on the next tick and the fall is not cancelled at once.
- **Given** a drop followed by a relight near the floor, **when** Al tries it several times, **then** the timing can be learned *(played)*.

**Verified by:** Sim tests; a short flight.
**Out of scope:** EMP, damage on landing.
**Forbidden:** writing velocity directly to start or stop a fall.

### Story 1.3: Dash

As a player, I want a short burst in the direction I steer, so that I can dodge.

**Acceptance criteria:**

- **Given** a ready Dash, **when** it is used, **then** the Ship receives the tuned impulse in the steered direction, or forward with no direction given.
- **Given** a Dash on cooldown, **when** it is used, **then** nothing happens and the cooldown is unchanged.
- **Given** Engines off, **when** the Dash is used, **then** the Engines relight.
- **Given** a Dash at maximum speed, **when** the player keeps pushing along the movement, **then** its speed is kept; letting go, braking, drifting, hard turns and walls lose it, back to the maximum speed.

**Verified by:** Rules tests for the cooldown; Sim tests for the impulse.
**Out of scope:** invulnerability, several charges.
**Forbidden:** a cooldown measured in real time instead of ticks.

### Story 1.4: Crash and come back

As a player, I want violent impacts to hurt and light ones to be harmless, so that walls are dangerous but fair.

**Acceptance criteria:**

- **Given** an impact below the minimum speed, **when** the Ship touches a wall, **then** the Hull is unchanged.
- **Given** two impacts above it, **when** the second is faster into the surface, **then** it causes more damage, and a violent impact destroys a full Hull.
- **Given** a fast Ship grazing a wall, **when** its speed into the surface is low, **then** the Hull is unchanged.
- **Given** one continuous contact, **when** several ticks pass, **then** damage is applied once.
- **Given** the floor, **when** the Ship lands slowly, **then** it survives; **when** it crashes, **then** it is destroyed.
- **Given** a destroyed Ship, **when** 3 seconds of ticks pass, **then** it returns at the start with a full Hull and no speed.

**Verified by:** Rules tests for damage values; Sim tests for wall, graze and floor.
**Out of scope:** Ram, team starting areas, Hull repair, explosion effects beyond a placeholder.
**Forbidden:** causing damage anywhere other than `ImpactResolver`.

### Story 1.5: Fly in the large arena

As a player, I want a huge round arena with obstacles and tight passages, so that I can build speed and thread through gaps.

**Acceptance criteria:**

- **Given** the arena, **when** a Ship crosses it at maximum speed, **then** it takes 15 to 20 seconds.
- **Given** the arena prefab, **when** the tests check it, **then** it has a floor, two team starts, Point A and Point B, and both starts are equally far from Point A and from Point B.
- **Given** a tight passage, **when** its route between two open areas is compared with the open route, **then** it is not shorter.
- **Given** the arena, **when** a Ship flies at full speed into any outer wall, **then** it never passes through.
- **Given** 10 minutes of flight, **when** Al explores, **then** there are both open stretches and gaps worth trying *(played)*.

**Verified by:** Sim tests on the prefab; a longer flight.
**Out of scope:** clouds, final art, a second arena.
**Forbidden:** finding places by name or coordinates in code.

### Story 1.6: Chase and hunt cameras

As a player, I want to switch between following my Ship and watching a target, so that I never lose my bearings.

**Acceptance criteria:**

- **Given** any Ship rotation or fall, **when** the camera moves, **then** the world's "down" stays at the bottom of the screen.
- **Given** the chase camera, **when** the button is pressed, **then** the hunt camera keeps the target in view, and a second press switches back. A beacon at Point A stands in for the Cargo.
- **Given** a wall between the camera and the Ship, **when** the Ship is close to it, **then** the Ship stays visible.
- **Given** the settings, **when** distance or field of view changes, **then** the view updates at once.
- **Given** 10 minutes of fast flight, falls included, **when** Al plays, **then** the view stays readable and comfortable *(played)*.

**Verified by:** tests for camera direction; a flight.
**Out of scope:** the Cargo itself, split screen, camera shake.
**Forbidden:** the simulation reading anything from the camera.

### Story 1.7: Start a solo flight

As a player, I want to start flying from a menu with a controller or a keyboard, so that anyone can try the game.

**Acceptance criteria:**

- **Given** the menu, **when** the player chooses solo flight, **then** they are flying within 5 seconds, and they can restart or quit at any time.
- **Given** a controller, or a keyboard and mouse, **when** the player uses it, **then** every action works, and switching between them needs no setting.
- **Given** a flight, **when** the Hull, Engines or Dash change, **then** the screen shows it.
- **Given** a Windows build, **when** it starts on Al's PC, **then** it flies at 60 frames per second or more.

**Verified by:** tests for input mapping; a build run on Al's PC.
**Out of scope:** remapping buttons, sound settings, hosting a Match.
**Forbidden:** game rules in menu or display code.

### Story 1.8: Tune until flying is fun

As Al, I want to adjust flight values and try again quickly, so that flying becomes a pleasure on its own.

**Acceptance criteria:**

- **Given** any value in `GameTuning`, **when** Al changes it, **then** the next flight uses it without a code change.
- **Given** the tuning session, **when** it ends, **then** the chosen values are saved in the project and the tests still pass.
- **Given** a 10-minute solo flight, **when** Al finishes, **then** Al wants to keep going *(played)*. This is the gate to Epic 2.

**Verified by:** Al's flights.
**Out of scope:** new abilities; anything from Epic 2 or 3.
**Forbidden:** starting Epic 2 before the gate passes.

## Coverage of Epic 1

| Requirement | Story |
| --- | --- |
| FR-1 Hover flight | 1.1 |
| FR-2 Engine cut | 1.2 |
| FR-3 Dash | 1.3 |
| FR-4 Impact damage, FR-5 Floor, FR-8 Return (solo) | 1.4 |
| FR-13 Arena | 1.5 |
| FR-14 Cameras | 1.6 |
| FR-17 Controls, FR-18 Solo flight | 1.1, 1.7 |
| Smooth, tunable, no hidden chance | 1.7, 1.8, 1.1 |
