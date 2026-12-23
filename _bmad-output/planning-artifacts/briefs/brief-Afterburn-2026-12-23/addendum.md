# Addendum: Afterburn

Detail for the PRD and architecture work that does not belong in the brief.

## Abilities and Powers

Permanent abilities belong to every ship. One shared power is drawn from the pool each round.

| Element | Type | Effect | Status |
| --- | --- | --- | --- |
| Ramming | Permanent | Fly into an opponent to push them | First playable |
| Dash | Permanent | Short burst used to dodge, inspired by Astro Duel 2 | First playable |
| Force field | Pool | Pushes opponents away at short range | First playable |
| EMP | Pool | Cuts opponents' engines in a small radius | Next |
| Cushion | Permanent, to confirm in playtests | Thrown on a wall to absorb your own impact, or under a falling teammate | Next |
| Grappling hook | Pool | Pulls the targeted player toward you | Next |
| Portal | Possible later pool addition | Placed, then recalls its owner when activated | Later |

Unjudged proposals: the EMP also cuts its user's engines; a well-timed dash parries the EMP; short EMP immunity after a hit; hull repair through clean flying; the cargo slips away from a carrier who stops; 2-minute rounds; attacks telegraphed by sound and glow.

## Reference Values from Rocket League

- The standard field is 8192 x 10240 units (1 unit = 1 cm) and top speed is 2300 units per second, so crossing takes about 4.5 seconds ([game values](https://rlgym.org/Cheatsheets/game_values)). Proposed starting point for Afterburn: 15 to 20 seconds.
- Demolished cars respawn after 3 seconds (same source).
- Online arenas were standardized so that practice carries over ([Vice](https://www.vice.com/en/article/why-rocket-league-killed-all-its-weird-maps)).
- Its creator warns that a grappling hook makes players repeat the same moves ([Game Developer](https://gamedeveloper.com/design/game-design-deep-dive-rocket-jumping-in-i-rocket-league-i-)).

## Comparable Games

| Game | Overlap | Difference |
| --- | --- | --- |
| [Fatal Velocity](https://store.steampowered.com/app/722620/) | Physics combat, no guns, no health bar, lethal scenery, grapples | First person, on foot; Early Access since 2018, not updated in over 8 years |
| [ClusterForce](https://store.steampowered.com/app/5063650) | 3D flying, deliver balls to a goal | Uses weapons, and carrying slows you; planned for Q4 2026 as of October 2026 |
| [Retrograde Arena](https://store.steampowered.com/app/1055210/) | Pushes enemies into hazards | Top-down view, weapon recoil |
| [OverThrust](https://arakjin.itch.io/overthrust) | Thrust and inertia flight, grapple | 2D shooter |

This was a quick scan, not a market study.

## Technical Note: Online Physics in Unity

Unity announced a first iteration of prediction for GameObjects on 5 November 2026, with physics improvements in Unity 6000.7 to help predict and roll back Rigidbodies ([announcement](https://discussions.unity.com/t/prediction-in-gameobject-netcode-ghostobjects-released/1741239/1)). Prediction error smoothing was still on its to-do list. The first version targets a local network, where low latency may allow a simpler host-run simulation. The architecture work should decide this while keeping remote play possible later.
