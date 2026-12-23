---
title: "Product Brief: Afterburn"
status: draft
created: 2026-12-23
updated: 2026-12-23
---

# Product Brief: Afterburn

Statements marked `[ASSUMPTION]` were inferred and still need Al's confirmation.

## Summary

Afterburn is a third-person spaceship manhunt for two teams on PC. Rival smugglers fight over a single stolen cargo: grab it at point A, deliver it to point B, and stop everyone else from taking it. There are no guns. You win fights by shoving, dropping and trapping opponents so that the scenery destroys them.

It is a passion project, built solo in Unity with AI-native coding. It succeeds if it is fun to play, not if it sells.

## Why Make It

Rocket League is loved here for three things: everyone starts equal, nothing is random, and the player with the best control comes out on top. Afterburn applies those principles to free flight and hunting, with the mood of the Star Wars mine chase.

## The Experience

1. Both teams race to point A for the one cargo.
2. Whoever takes it becomes the prey, visible to everyone through walls.
3. Everyone else hunts the carrier and tries to push or drop them to steal the cargo.
4. A destroyed ship returns after 3 seconds. A destroyed carrier drops the cargo.
5. Delivering to point B wins the round.

The signature move is cutting your engines. Engines on, the ship hovers and moves freely in every direction. Engines off, it falls. A beginner has fun simply flying and avoiding walls; an expert cuts the engines on purpose and treats walls as "suggestions".

## Design Pillars

- **Equality.** Same physics for everyone, and carrying the cargo changes nothing. `[ASSUMPTION]` One identical ship for all, with the same gadgets.
- **No randomness.** Skill decides, with strategy second.
- **Feel before realism.** Flight must be a pleasure on its own.
- **The scenery is the weapon.** Impact speed decides the damage; crashing into the bottom destroys the ship.
- **Mistakes are cheap.** No permanent punishment and no long wait to play again.

## What Makes It Different

The individual ideas are not new. Fatal Velocity already offers combat with no guns and no health bar, and ClusterForce is an upcoming 3D flying game about delivering balls to a goal. Afterburn's bet is the combination: Rocket League-like equality and control, falling as a core flying skill, and one cargo that turns every round into a manhunt. The rest will come down to how good flight feels.

## Who It Is For

Al and friends first: players who enjoy Rocket League and want short, skill-based matches. `[ASSUMPTION]` A public release is a possible bonus, not a goal.

## Scope

**Platform:** PC, controller first, keyboard supported. Matches are 1v1, 2v2 or 3v3.

**First playable, to answer "is it fun to fly and shove someone into a wall?"**

- Hover, engine cut, fall and dash
- Damage from walls and floor based on impact speed
- Short-range force field
- One large, roughly round arena with open space and a few tight passages for losing a pursuer
- One cargo from A to B, visible through walls, with a camera that can lock onto it
- `[ASSUMPTION]` 1v1 on one PC in split screen, before any online play

**Next:** EMP, cushion, grappling hook, clouds for ambushes, 2v2 and 3v3, then `[ASSUMPTION]` online play.

**Later:** portal, training tunnel, boost recharged by grazing walls, smuggler theming.

**Out:** guns, cargo that slows its carrier, narrow lanes that act as shortcuts, permanent punishment.

## Success Criteria

`[ASSUMPTION]` These targets are proposals.

- Flying alone in an empty arena is fun for 10 minutes.
- A first-time player finishes a first match smiling and asks for another.
- Friends start a rematch unprompted.
- After several sessions, better pilots win clearly more often.

## Main Risks

- **Flight feel.** Nothing else matters if flight is not fun, so it is tested first.
- **Readability.** Falling, turning and tracking a carrier in 3D can disorient. The camera needs early testing with a controller.
- **Online physics.** Fast ships that push each other are hard to synchronize, especially solo. This is why online play comes after the fun is proven.
- **Arena size.** A huge arena suits speed but may feel empty in 1v1.

## Open Questions

- Local or online: how will friends actually play together?
- One ship for all, or several, including one with a portal?
- Does the early "ejection zone" idea survive now that delivery wins the round?
- How many rounds make a match?
- What happens when the carrier hides or stops?
