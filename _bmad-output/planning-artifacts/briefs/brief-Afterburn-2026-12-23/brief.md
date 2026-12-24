---
title: "Product Brief: Afterburn"
status: complete
created: 2026-12-23
updated: 2026-12-23
---

# Product Brief: Afterburn

Statements marked `[ASSUMPTION]` were inferred and remain open to change.

## Summary

Afterburn is a third-person spaceship manhunt for two teams on PC. Rival smugglers fight over a single stolen cargo: grab it at point A, deliver it to point B, and stop everyone else from taking it. There are no guns. You win fights by shoving, dropping and trapping opponents so that the scenery destroys them.

It is a passion project, built solo in Unity with AI-native coding. It succeeds if it is fun to play, not if it sells.

## Why Make It

Rocket League is loved here for three things: everyone starts equal, nothing is random, and the player with the best control comes out on top. Afterburn applies those principles to free flight and hunting, with the mood of the Star Wars mine chase.

## The Experience

1. Both teams search for the one cargo, hidden at point A.
2. Whoever takes it becomes the prey, visible to everyone through walls.
3. Everyone else hunts the carrier and tries to push or drop them to steal the cargo.
4. A destroyed ship returns after 3 seconds. A destroyed carrier drops the cargo, and a carrier can also drop it on purpose, for instance to pass it to a teammate as a diversion.
5. Delivering to point B wins the round.

Every ship can always ram, dash to dodge, and throw a cushion to soften a crash, its own or a teammate's. Whether the cushion stays permanent will be settled by playtesting.

Each round also starts by drawing one power, and everyone gets the same one: force field, EMP or grappling hook. Rounds feel different, fights stay readable, and nobody has an edge.

The signature move is cutting your engines. Engines on, the ship hovers and moves freely in every direction. Engines off, it falls. A beginner has fun simply flying and avoiding walls; an expert cuts the engines on purpose and treats walls as "suggestions".

## Design Pillars

- **Equality.** One identical ship for all, the same power for all, and the same physics even when carrying the cargo.
- **Skill decides.** The power draw is the only chance element, and it affects everyone equally. Nothing is random during a round.
- **Feel before realism.** Flight must be a pleasure on its own.
- **The scenery is the weapon.** Impact speed decides the damage; crashing into the bottom destroys the ship.
- **Mistakes are cheap.** No permanent punishment and no long wait to play again.

## What Makes It Different

The individual ideas are not new. Fatal Velocity already offers combat with no guns and no health bar, and ClusterForce is an upcoming 3D flying game about delivering balls to a goal. Afterburn's bet is the combination: Rocket League-like equality and control, falling as a core flying skill, one cargo that turns every round into a manhunt, and a shared power that changes from round to round. The rest will come down to how good flight feels.

## Who It Is For

Al and friends first: players who enjoy Rocket League and want short, skill-based matches. `[ASSUMPTION]` A public release is a possible bonus, not a goal.

## Scope

**Platform:** PC, controller first, keyboard supported. Matches are 1v1, 2v2 or 3v3.

**First playable, to answer "is it fun to fly and shove someone into a wall?"**

- Hover, engine cut, fall, dash and ramming
- Damage from walls and floor based on impact speed
- One power, the short-range force field
- One large, roughly round arena with open space and a few tight passages for losing a pursuer
- One cargo from A to B, hidden until someone picks it up, then visible through walls, with a camera that can lock onto it
- 1v1 over a local network, each player on their own PC

**Next:** the cushion for every ship; EMP and grappling hook, with the power draw at the start of each round; clouds for ambushes; 2v2 and 3v3.

**Later:** remote play through a server, portal, training tunnel, boost recharged by grazing walls, smuggler theming.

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
- **Networked physics.** Fast ships that push each other are hard to synchronize, especially solo. A local network keeps delays low, but remote play will be harder, so the first networking choices should not block it.
- **Arena size.** A huge arena suits speed but may feel empty in 1v1.

## Open Questions

- Can the same power be drawn twice in a row?
- Does a permanent cushion make crashes too easy to survive? It may need a limit, such as one per life.
- Does the early "ejection zone" idea survive now that delivery wins the round?
- What happens when the carrier hides or stops?
