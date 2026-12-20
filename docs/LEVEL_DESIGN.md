# Brain Blocks — Level Design Document (Levels 1–10)

## Design pillars

1. **One new idea per level** for the first 10 levels, then combinations.
2. **Solution first, then scramble** — every level is generated from a known
   solution path, so it is always solvable and the AI can hint precisely.
3. **Readable neon language**: cyan = interactive/beam, green = satisfied,
   red = danger/blocked, glass = boundary.
4. **Two modes everywhere**: Relax teaches, Time Attack tests.

## Campaign curve (50 levels)

| Levels | Focus |
|---|---|
| 1–10 | Tutorial arc (below) |
| 11–20 | Movable mirrors, 2–3 mirror paths, first combos |
| 21–30 | Heavy crates (combined mass), longer circuits, gravity wells |
| 31–40 | 4–5 mirrors, faster platforms, blockers + circuits together |
| 41–50 | Expert: 5–6 mirrors, all systems combined, tight star times |
| 51+ | AI procedural generator (endless, seeded) |

## First 10 levels

### Level 1 — First Light
- **Teaches:** the laser and target. No mirrors: beam already aligned.
- **Solution:** wait 0.6s; target energises. Instant first win, stars/coins tutorial.
- **AI hint:** controls overview.

### Level 2 — The Bend
- **Teaches:** mirror rotation. One mirror, beam must turn 90° into the target.
- **Maths:** angle of incidence = angle of reflection; solution yaw −45°.
- **Scramble:** mirror yaw offset up to ~27°. Q/E or Shift+wheel to rotate.

### Level 3 — Zigzag
- **Teaches:** chaining mirrors. Two mirrors, Z-shaped path.
- **Scramble:** both mirrors rotated; player learns order matters (fix mirror 1 first).

### Level 4 — Heavy Thinking
- **Teaches:** dragging physics crates + pressure plates.
- **Objective:** laser (straight) **and** plate loaded with a 1.5 kg crate.
- **Physics:** spring-carry drag, crate mass, plate mass readout in hints.

### Level 5 — Close the Circuit
- **Teaches:** clicking circuit nodes; wires light up between connected nodes.
- **Objective:** laser + 2 circuit nodes connected.

### Level 6 — Low Gravity
- **Teaches:** gravity zones. Anti-gravity volume lifts crates; heavy zone pins them.
- **Objective:** laser + plate, with a gravity zone beside the plate area.

### Level 7 — Moving Target
- **Teaches:** timing. A kinematic platform periodically crosses the beam.
- **Objective:** hold all objectives during a clear window (0.6s win-hold).

### Level 8 — Blocked
- **Teaches:** movable blockers. A red block sits on the beam line.
- **Solution:** drag the blocker to the back wall, then align mirrors.

### Level 9 — Double Bend
- **Teaches:** 2–3 mirror path with a longer route and tighter star times.
- **First real test** of everything from levels 2–3 under Time Attack pressure.

### Level 10 — Balance Point
- **Teaches:** combined objectives (laser + plate) as a mini-exam.
- **Reward gate:** finishing level 10 unlocks Lab Room 02 and movable mirrors
  appear from level 11.

## Star & coin economy

- 3 stars: finish under 35% of par time; 2 stars under 65%; else 1 star.
- Coins: `40 + level × 4` first clear, half on replay.
- Skins cost 150–1200 coins (6 skins). Rooms unlock every 10 levels.
- Adaptive difficulty can grant +1 star when the player is struggling
  (assist level ≥ 3), keeping motivation up without faking completion.

## AI systems in design terms

- **Hint AI:** no progress for 30s → staged hints (principle → which object →
  exact angle/direction), with in-world highlight.
- **Difficulty AI:** completion ratio + hints → difficulty 1–10 → hint delay
  30s→14s, rotation snap 0°→15°, star assist.
- **Generator AI:** seeded procedural levels using the same solution-first
  construction; difficulty scales with mirror count and feature mix.


## The 10 puzzle modes (10 levels each, stars saved per mode)

Main menu → **PUZZLE MODES**. Laser Mirrors opens the 50-level campaign
above; every other mode has its own 10-level ladder (level 1 unlocked,
finishing a level unlocks the next, 1-3 stars by time, coins per clear).

| # | Mode | Core mechanic | Difficulty curve (levels 1→10) |
|---|---|---|---|
| 1 | Laser Mirrors | Rotate/drag mirrors, reflection angle maths | 0→6 mirrors, crates/circuits/gravity/platforms join |
| 2 | Number Puzzle | Click the missing number, 3 rounds | Arithmetic → geometric → squares → Fibonacci-like |
| 3 | Cube Puzzle | Click cubes to cycle colours, match TARGET pattern | 2x2/3 colours → 3x3/5 colours |
| 4 | Alphabet Puzzle | Click scrambled letters in spelling order | NEON (4) → LABORATORY (10), wrong letter resets |
| 5 | Gravity Zones | Drag crate through gravity field onto plate | Heavy ↔ anti-gravity, heavier crates from level 6 |
| 6 | Circuit Connect | Click every node to light the wire chain | 2 → 7 nodes |
| 7 | Weight Balance | Stack crates so plate mass total is exact | Single crate → combined-mass stacking |
| 8 | Platform Timing | Ride the moving platform, deliver crate to plate | Faster platform, heavier crate from level 7 |
| 9 | Memory Pattern | Watch pads flash, repeat sequence (M = replay) | 4→8 pads, 2 rounds per level |
| 10 | Projectile Lab | Arrow keys aim angle/power, Space fires, arc preview | Target further/higher each level |

AI hints are mode-aware: Number reveals the sequence rule, Cube counts wrong
cubes, Alphabet gives the next letter, Memory replays/counts steps, and
Projectile suggests a computed angle/power. Physics modes keep the
solution-error object hints. Adaptive difficulty (hint timing, stars) applies
in every mode.
