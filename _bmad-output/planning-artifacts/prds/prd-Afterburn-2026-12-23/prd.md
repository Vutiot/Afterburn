---
title: "PRD: Afterburn, First Playable"
status: draft
created: 2026-12-23
updated: 2026-12-23
---

# PRD: Afterburn, First Playable

This PRD covers only the first playable version of Afterburn. It builds on the [product brief](../../briefs/brief-Afterburn-2026-12-23/brief.md), which holds the wider vision. Technical choices belong in the architecture. Items marked `[ASSUMPTION]` were inferred and are listed in section 8. Items marked *(tunable)* are starting values to adjust by playing.

## 1. Vision and Purpose

Two smugglers chase one stolen cargo through a huge arena, with no guns. They win by flying better and by shoving each other into the scenery.

The first playable answers one question: **is it fun to fly and shove someone into a wall?** If the answer is no, flight is reworked before anything is added.

**Player journey.** Al hosts a match and a friend joins from another PC on the same network. Both race to point A. The friend grabs the Cargo first, and Al hunts them through walls with the hunt camera. In a tight passage Al cuts the engines, drops below the friend, relights and uses the Force Field. The friend hits the rock and is destroyed. Al takes the Cargo, reaches point B and wins the round. The next one starts within seconds.

## 2. Glossary

- **Ship**: the vehicle each player flies. All Ships are identical.
- **Hull**: a Ship's health. At zero, the Ship is destroyed.
- **Engines**: on, the Ship hovers; off, it falls.
- **Dash**: a short burst of speed in a chosen direction.
- **Ram**: a collision between two Ships.
- **Force Field**: the only power in this version. Pushes opponents away at short range.
- **Cargo**: the single object both teams fight over.
- **Carrier**: the player holding the Cargo.
- **Point A / Point B**: where the Cargo starts / where it must be delivered.
- **Round**: from the start until a delivery. **Match**: a series of Rounds.

## 3. Functional Requirements

### 3.1 Flight

**FR-1: Hover flight.** With Engines on, a player can move and turn in every direction, up and down included.
- With no input, the Ship slows to a stable hover and does not sink.
- The Ship never goes above its maximum speed under its own thrust.

**FR-2: Engine cut.** A player can cut and relight the Engines at any time.
- When Engines are cut, the Ship keeps its current momentum and gravity pulls it down.
- The player can still rotate the Ship while falling.
- When Engines relight, thrust returns at once but momentum is not cancelled, so relighting too late still means a crash.

**FR-3: Dash.** A player can Dash in the direction they are steering, to dodge or attack.
- The Dash has a cooldown of 2 seconds *(tunable)*.
- `[ASSUMPTION]` It gives no invulnerability, and using it with Engines off relights them.

### 3.2 Impacts and Destruction

**FR-4: Impact damage.** Hitting a wall or obstacle damages the Hull according to the speed of the impact into the surface.
- Below a minimum impact speed, there is no damage: grazing or bumping a wall is harmless.
- Above it, damage grows with impact speed, and a violent impact destroys a full Hull.
- The same impact always causes the same damage, for every Ship.

**FR-5: Floor.** Crashing into the bottom of the arena destroys the Ship.
- `[ASSUMPTION]` A slow, controlled touch is safe.

**FR-6: Ram.** Two Ships that collide push each other according to their speed and direction.
- `[ASSUMPTION]` The collision itself causes no Hull damage. The danger is where it sends you.

**FR-7: Force Field.** A player can push away every opponent within short range.
- The push is strongest up close and has no effect beyond its range.
- It adds to the target's momentum and causes no direct damage.
- It has a cooldown of 5 seconds *(tunable)*, and both players can see and hear it.

**FR-8: Return to play.** A destroyed player returns after 3 seconds *(tunable)* with a full Hull.
- They return at their own team's starting area, never on top of an opponent.

### 3.3 Cargo and Rounds

**FR-9: Pick up.** The first player to touch the free Cargo becomes the Carrier.
- There is never more than one Cargo or one Carrier.
- Speed, handling and damage are exactly the same with or without the Cargo.

**FR-10: Drop.** When the Carrier is destroyed, the Cargo is released where it happened, and any player can take it.
- `[ASSUMPTION]` It floats in place and always stays reachable. A Carrier cannot drop it on purpose.

**FR-11: Delivery.** The Carrier wins the Round by reaching Point B with the Cargo.
- Both teams deliver to the same Point B.
- At the start, both teams are equally far from Point A, and Point B favours neither side.

**FR-12: Match flow.** A Match is won by the first player to win 3 Rounds `[ASSUMPTION]` *(tunable)*.
- The next Round starts within 5 seconds, with players, Cargo and Hulls reset.
- The score is visible, and a rematch can be started from the end screen.

### 3.4 Arena, Camera and Information

**FR-13: Arena.** One large, roughly round arena offers open space, obstacles and a few tight passages.
- Crossing it at maximum speed takes 15 to 20 seconds *(tunable)*.
- Tight passages help to lose a pursuer. None is a faster route to Point A or Point B.

**FR-14: Cameras.** A player can switch with one button between a chase camera behind the Ship and a hunt camera that keeps the Cargo in view.
- The camera keeps the world's "down" at the bottom of the screen.
- Distance and field of view can be adjusted.

**FR-15: Essential information.** A player can always see the Cargo's position through walls, their Hull, their cooldowns and whether their Engines are on.
- When the Cargo is off screen, an indicator points to it.

### 3.5 Playing Together

**FR-16: Local network match.** A player can host a 1v1 Match and another can join from a second PC on the same local network.
- No internet connection or account is needed.
- If one player disconnects, the other is told and returns to the menu.

**FR-17: Controls.** Every action works with a controller or with keyboard and mouse. The controller is the reference for tuning.

**FR-18: Solo flight.** A player can fly alone in the arena without a Match, to practise and to tune flight.

## 4. Quality Requirements

- **Responsive.** The Ship reacts to its own pilot's input without noticeable network delay.
- **Smooth.** 60 frames per second on Al's PC during a 1v1 Match.
- **Fair.** The host gains no noticeable advantage. Both PCs agree on every destruction, pick-up and delivery.
- **No hidden chance.** No random value affects flight, damage or Rounds.
- **Tunable.** Speeds, forces, cooldowns and damage can be changed without editing code.
- **Room to grow.** Nothing in this version should prevent remote play or 3v3 later.

## 5. Build Order and Checks

| Step | Content | Move on when |
| --- | --- | --- |
| 1. Fly | FR-1 to FR-5, FR-13, FR-14, FR-17, FR-18 | Flying alone is still fun after 10 minutes |
| 2. Shove | FR-6 to FR-8, FR-16 | Shoving a friend into a wall makes you both want to do it again |
| 3. Hunt | FR-9 to FR-12, FR-15 | A friend asks for a rematch unprompted |

Rules such as damage, cooldowns, Cargo ownership and scoring are checked by automated tests written before the code. Flight feel, camera comfort and fun are judged by playing.

**Do not optimize for** the number of powers or the look of the game before step 3 passes.

## 6. Out of Scope

- **Next versions:** Cushion, EMP and Grappling Hook, the power draw at the start of each Round, 2v2 and 3v3, clouds.
- **Later:** play over the internet, Portal, training tunnel, boost recharged by grazing walls, story and theming, final art.
- **Never planned:** guns, Cargo that slows the Carrier, tight passages used as shortcuts, permanent punishment.

## 7. Open Questions

1. Can a Carrier stall by hiding? The Cargo is visible through walls, so no rule is planned; check in step 3.
2. Is an arena this large still exciting with only two players? Check in step 2.
3. Should the Hull repair itself after a few seconds of clean flying? It does not in this version.
4. Does the early "ejection zone" idea still have a place? Decide after step 3.

## 8. Assumptions to Confirm

- FR-3: the Dash gives no invulnerability and relights the Engines.
- FR-5: a slow touch on the floor is safe.
- FR-6: Ramming causes no direct damage.
- FR-10: the Cargo floats where the Carrier was destroyed and cannot be dropped on purpose.
- FR-12: first to 3 Rounds wins the Match.
