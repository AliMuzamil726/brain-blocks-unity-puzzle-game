using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeonMindLab
{
    /// <summary>
    /// Builds the 50 campaign levels deterministically and generates endless
    /// procedural levels after that.
    ///
    /// Method ("solution first, then scramble"): an axis-aligned laser path is
    /// laid out, mirrors are placed exactly on its corners with the yaw that
    /// reflects the beam along the next segment (45°/-45° turns), then each
    /// mirror's start yaw/position is scrambled. A solution therefore always
    /// exists, and AIAssistant can compare live transforms to the solution.
    ///
    /// Mirror maths: face normal n = (sin yaw, 0, cos yaw).
    /// Beam +X hitting yaw +45° reflects to -Z; yaw -45° reflects to +Z.
    /// Beam +Z hitting yaw -45° reflects to +X; yaw +45° reflects to -X.
    /// Beam -Z hitting yaw +45° reflects to +X; yaw -45° reflects to -X.
    /// (Verified by simulating R = I - 2(I.N)N for every mirror count 0-6.)
    /// </summary>
    public static class LevelGenerator
    {
        public const int CampaignLevelCount = 50;

        private static readonly string[] Titles =
        {
            "First Light", "The Bend", "Zigzag", "Heavy Thinking", "Close the Circuit",
            "Low Gravity", "Moving Target", "Blocked", "Double Bend", "Balance Point",
            "Neon Corridor", "Mirror Maze I", "Lift Shaft", "Timing Window", "Circuit Breaker",
            "Weight of Light", "Crossfire", "Anti-Grav Alley", "Platform Nine", "The Long Way",
            "Refraction", "Mirror Maze II", "Heavy Lift", "Laser Grid", "Full Circuit",
            "Gravity Well", "Sliding Doors", "Twin Plates", "Corner Pocket", "Overclock",
            "Prism Path", "Mirror Maze III", "Zero-G Storage", "Beat the Clock", "Live Wires",
            "Mass Effect", "Ricochet", "The Vault", "Elevator Music", "Final Circuit",
            "Photon Dance", "Mirror Maze IV", "Event Horizon", "Time Dilation", "Grand Alignment",
            "Quantum Leap", "The Gauntlet", "Mirror Maze V", "Core Meltdown", "Neon Mind Master"
        };

        public static LevelDefinition GetLevel(int index)
        {
            if (index <= CampaignLevelCount) return BuildCampaign(index);
            return BuildProcedural(index, index * 7919);
        }

        /// <summary>AI level generator: endless solvable puzzles from any seed.</summary>
        public static LevelDefinition GenerateRandom(int seed)
        {
            return BuildProcedural(CampaignLevelCount + 1 + Mathf.Abs(seed % 1000), seed);
        }


        /// <summary>
        /// One level (1..10) of any of the 10 puzzle modes. Laser mode maps to
        /// the 50-level campaign; tile modes (Number/Cube/Alphabet/Memory/
        /// Projectile) are built by ModePuzzleController; physics modes reuse
        /// the existing crates/plates/circuits/gravity/platform objects with
        /// the laser objective switched off.
        /// </summary>
        public static LevelDefinition GetModeLevel(PuzzleModeType mode, int modeLevel)
        {
            modeLevel = Mathf.Clamp(modeLevel, 1, ModeCatalog.LevelsPerMode);
            if (mode == PuzzleModeType.LaserMirrors) return BuildCampaign(modeLevel);

            var rng = new System.Random(5000 + (int)mode * 1000 + modeLevel * 137);
            var level = BaseLevel(1000 + (int)mode * 100 + modeLevel,
                ModeCatalog.DisplayName(mode) + " - Level " + modeLevel, rng);
            level.Mode = mode;
            level.ModeLevel = modeLevel;
            level.RequireLaser = false;
            level.Brief = ModeCatalog.Description(mode);
            level.CoinReward = 40 + modeLevel * 6;
            level.TimeLimitSeconds = 120f + modeLevel * 15f;
            level.ThreeStarSeconds = level.TimeLimitSeconds * 0.4f;
            level.TwoStarSeconds = level.TimeLimitSeconds * 0.7f;

            switch (mode)
            {
                case PuzzleModeType.Number:
                    level.Hint = "Look at the difference between numbers. "
                               + "Arithmetic adds the same step, geometric multiplies, squares grow by odd numbers.";
                    break;
                case PuzzleModeType.Cube:
                    level.Hint = "Click a cube to cycle its colour. Match every cube to the small reference pattern on the right.";
                    break;
                case PuzzleModeType.Alphabet:
                    level.Hint = "The word is a lab/science word. Click letters in spelling order; a wrong letter resets your progress.";
                    break;
                case PuzzleModeType.Memory:
                    level.Hint = "Watch the pads flash, then click them in the same order. Press M to watch the pattern again.";
                    break;
                case PuzzleModeType.Projectile:
                    level.Hint = "Up/Down arrows change angle, Left/Right change power. "
                               + "The dotted line predicts the arc: p(t) = p0 + v*t + 0.5*g*t^2. Space fires.";
                    break;
                case PuzzleModeType.Gravity:
                    AddGravityZone(level, rng, antiGravity: modeLevel % 2 == 0);
                    AddCrateAndPlate(level, rng, heavy: modeLevel >= 6);
                    level.Hint = "Drag the crate through (or around) the gravity zone onto the pressure plate. "
                               + "Anti-gravity lifts, heavy gravity slams down.";
                    break;
                case PuzzleModeType.Circuit:
                    AddCircuits(level, 2 + modeLevel / 2, rng);
                    level.Hint = "Click every circuit node. The wire lights up when a node is connected to the next one.";
                    break;
                case PuzzleModeType.WeightBalance:
                    AddCrateAndPlate(level, rng, heavy: modeLevel >= 4);
                    level.Hint = "The plate needs an exact total mass. Read the hint (H) for current vs required kg; "
                               + "stack crates so their masses add up.";
                    break;
                case PuzzleModeType.PlatformTiming:
                    AddPlatform(level, rng);
                    AddCrateAndPlate(level, rng, heavy: modeLevel >= 7);
                    level.Hint = "Drop the crate on the moving platform, let it ride across, then drag it onto the plate. "
                               + "Release at the right moment - momentum carries it.";
                    break;
            }
            return level;
        }

        private static LevelDefinition BuildCampaign(int i)
        {
            var rng = new System.Random(1000 + i * 137);
            var level = BaseLevel(i, Titles[i - 1], rng);

            // Feature unlock curve across the campaign.
            int mirrors = i == 1 ? 0 : Mathf.Clamp(1 + (i - 2) / 6, 1, 6);
            if (i == 2) mirrors = 1;
            bool crates = i >= 4 && i % 3 == 1 || i == 4;
            bool circuits = i >= 5 && i % 4 == 1 || i == 5;
            bool gravity = i >= 6 && i % 5 == 1 || i == 6;
            bool platform = i >= 7 && i % 6 == 1 || i == 7;
            bool blocker = i >= 8 && i % 4 == 0;

            LayoutLaserPath(level, mirrors, rng, scramble: 25f + i);
            if (crates) AddCrateAndPlate(level, rng, heavy: i >= 16);
            if (circuits) AddCircuits(level, 2 + (i / 15), rng);
            if (gravity) AddGravityZone(level, rng, antiGravity: i % 10 == 6);
            if (platform) AddPlatform(level, rng);
            if (blocker) AddBlocker(level, rng);

            level.Brief = BriefFor(level);
            level.Hint = HintFor(level);
            level.TimeLimitSeconds = 120f + mirrors * 45f + level.Objects.Count * 10f;
            level.ThreeStarSeconds = level.TimeLimitSeconds * 0.35f;
            level.TwoStarSeconds = level.TimeLimitSeconds * 0.65f;
            level.CoinReward = 40 + i * 4;
            return level;
        }

        private static LevelDefinition BuildProcedural(int index, int seed)
        {
            var rng = new System.Random(seed);
            var level = BaseLevel(index, "Procedural Lab " + (index - CampaignLevelCount), rng);
            level.Seed = seed; // exact seed, so resume rebuilds the same level
            int mirrors = rng.Next(2, 7);
            LayoutLaserPath(level, mirrors, rng, scramble: 60f);
            if (rng.NextDouble() < 0.6) AddCrateAndPlate(level, rng, heavy: rng.NextDouble() < 0.5);
            if (rng.NextDouble() < 0.5) AddCircuits(level, rng.Next(2, 5), rng);
            if (rng.NextDouble() < 0.4) AddGravityZone(level, rng, antiGravity: rng.NextDouble() < 0.5);
            if (rng.NextDouble() < 0.35) AddPlatform(level, rng);
            if (rng.NextDouble() < 0.35) AddBlocker(level, rng);
            level.Brief = BriefFor(level);
            level.Hint = HintFor(level);
            level.TimeLimitSeconds = 150f + mirrors * 45f;
            level.ThreeStarSeconds = level.TimeLimitSeconds * 0.35f;
            level.TwoStarSeconds = level.TimeLimitSeconds * 0.65f;
            level.CoinReward = 120;
            return level;
        }

        private static LevelDefinition BaseLevel(int index, string title, System.Random rng)
        {
            return new LevelDefinition
            {
                Index = index,
                Title = title,
                Seed = rng.Next(),
                RoomWidth = 16f,
                RoomDepth = 12f,
                EmitterPosition = new Vector3(-7f, 1.2f, 0f),
                EmitterDirection = Vector3.right,
                TargetPosition = new Vector3(7f, 1.2f, 0f),
                RequireLaser = true
            };
        }

        /// <summary>
        /// Lays an axis-aligned path: +X, turn, run in Z, turn, +X, ...
        /// Each corner gets a mirror with the exact solution yaw.
        /// </summary>
        private static void LayoutLaserPath(LevelDefinition level, int mirrorCount, System.Random rng, float scramble)
        {
            if (mirrorCount == 0)
            {
                level.TargetPosition = new Vector3(7f, 1.2f, 0f);
                return;
            }

            float x = -4.5f;
            float z = 0f;
            Vector3 dir = Vector3.right;
            float xStep = 9f / Mathf.Max(1, (mirrorCount + 1) / 2);

            for (int m = 0; m < mirrorCount; m++)
            {
                bool last = m == mirrorCount - 1;
                Vector3 corner;
                Vector3 nextDir;
                float solutionYaw;

                if (dir == Vector3.right)
                {
                    // Turn toward +Z or -Z (alternate, stay inside the room).
                    float targetZ = (m % 4 == 0) ? 3.2f : -3.2f;
                    if (Mathf.Abs(z - targetZ) < 1f) targetZ = -targetZ;
                    corner = new Vector3(x, 1.2f, z);
                    nextDir = targetZ > z ? Vector3.forward : Vector3.back;
                    solutionYaw = nextDir == Vector3.forward ? -45f : 45f;
                    z = targetZ;
                }
                else
                {
                    corner = new Vector3(x, 1.2f, z);
                    nextDir = Vector3.right;
                    solutionYaw = dir == Vector3.forward ? -45f : 45f;
                    x += xStep;
                }

                bool movable = level.Index >= 11 && m % 2 == 1;
                Vector3 startPos = corner;
                if (movable)
                    startPos += new Vector3((float)(rng.NextDouble() * 2 - 1) * 1.2f, 0f,
                                            (float)(rng.NextDouble() * 2 - 1) * 1.2f);
                float startYaw = solutionYaw + (float)(rng.NextDouble() * 2 - 1) * scramble;
                if (Mathf.Abs(Mathf.DeltaAngle(startYaw, solutionYaw)) < 12f) startYaw += 30f;

                level.Objects.Add(new ObjectPlacement
                {
                    Id = "mirror_" + m,
                    Kind = PuzzleObjectKind.Mirror,
                    Position = new Vector3(startPos.x, 0f, startPos.z),
                    Yaw = startYaw,
                    SolutionPosition = new Vector3(corner.x, 0f, corner.z),
                    SolutionYaw = solutionYaw,
                    Movable = movable,
                    Rotatable = true
                });

                dir = nextDir;
                if (last)
                {
                    // Target sits at the end of the final segment.
                    Vector3 end = corner + dir * 3.4f;
                    end.x = Mathf.Clamp(end.x, -7f, 7f);
                    end.z = Mathf.Clamp(end.z, -4.6f, 4.6f);
                    // If final segment runs in X, put the target on the far wall.
                    if (dir == Vector3.right) end.x = 7f;
                    level.TargetPosition = new Vector3(end.x, 1.2f, end.z);
                }
            }
        }

        private static void AddCrateAndPlate(LevelDefinition level, System.Random rng, bool heavy)
        {
            float plateX = (float)(rng.NextDouble() * 6 - 1);
            float plateZ = rng.NextDouble() < 0.5 ? -4.4f : 4.4f;
            level.Objects.Add(new ObjectPlacement
            {
                Id = "plate_0", Kind = PuzzleObjectKind.WeightPlate,
                Position = new Vector3(plateX, 0f, plateZ),
                SolutionPosition = new Vector3(plateX, 0f, plateZ),
                Movable = false, Rotatable = false, Mass = heavy ? 3f : 1.5f
            });
            level.Objects.Add(new ObjectPlacement
            {
                Id = "crate_0", Kind = PuzzleObjectKind.Crate,
                Position = new Vector3(plateX - 3.5f, 0.6f, plateZ),
                SolutionPosition = new Vector3(plateX, 0.6f, plateZ),
                Mass = heavy ? 3f : 1.5f, Movable = true, Rotatable = false
            });
            if (heavy)
            {
                // Second lighter crate: plate needs combined mass (balance maths).
                level.Objects.Add(new ObjectPlacement
                {
                    Id = "crate_1", Kind = PuzzleObjectKind.Crate,
                    Position = new Vector3(plateX + 3.5f, 0.6f, plateZ),
                    SolutionPosition = new Vector3(plateX, 1.6f, plateZ),
                    Mass = 1.5f, Movable = true, Rotatable = false
                });
                // Required mass = both crates together.
                foreach (ObjectPlacement o in level.Objects)
                    if (o.Kind == PuzzleObjectKind.WeightPlate) o.Mass = 4.5f;
            }
            level.RequiredCratesOnPlates = 1;
        }

        private static void AddCircuits(LevelDefinition level, int count, System.Random rng)
        {
            for (int c = 0; c < count; c++)
            {
                float x = -6f + c * (12f / Mathf.Max(1, count - 1 == 0 ? 1 : count - 1));
                float z = (c % 2 == 0) ? 5f : -5f;
                level.Objects.Add(new ObjectPlacement
                {
                    Id = "circuit_" + c, Kind = PuzzleObjectKind.CircuitNode,
                    Position = new Vector3(x, 0f, z),
                    SolutionPosition = new Vector3(x, 0f, z),
                    Movable = false, Rotatable = false
                });
            }
            level.RequiredCircuits = count;
        }

        private static void AddGravityZone(LevelDefinition level, System.Random rng, bool antiGravity)
        {
            float x = (float)(rng.NextDouble() * 6 - 3);
            level.Objects.Add(new ObjectPlacement
            {
                Id = "gravity_0", Kind = PuzzleObjectKind.GravityZone,
                Position = new Vector3(x, 0f, antiGravity ? 4.4f : -4.4f),
                SolutionPosition = new Vector3(x, 0f, antiGravity ? 4.4f : -4.4f),
                Movable = false, Rotatable = false,
                GravityStrength = antiGravity ? -16f : 14f, // negative along down = lift
                GravityRadius = 3.2f
            });
        }

        private static void AddPlatform(LevelDefinition level, System.Random rng)
        {
            level.Objects.Add(new ObjectPlacement
            {
                Id = "platform_0", Kind = PuzzleObjectKind.MovingPlatform,
                Position = new Vector3(0f, 0.4f, 0f),
                SolutionPosition = new Vector3(0f, 0.4f, 0f),
                Movable = false, Rotatable = false,
                MoveAxis = Vector3.forward, MoveDistance = 3.2f, MoveSpeed = 0.7f + level.Index * 0.01f
            });
        }

        private static void AddBlocker(LevelDefinition level, System.Random rng)
        {
            // Starts ON the beam line (z=0), solution is dragged out of the way.
            float x = (float)(rng.NextDouble() * 4 - 2);
            level.Objects.Add(new ObjectPlacement
            {
                Id = "blocker_0", Kind = PuzzleObjectKind.Blocker,
                Position = new Vector3(x, 0.75f, 0f),
                SolutionPosition = new Vector3(x, 0.75f, 3.8f),
                Mass = 2f, Movable = true, Rotatable = false
            });
        }

        private static string BriefFor(LevelDefinition level)
        {
            var parts = new List<string> { "Guide the laser into the target." };
            if (level.RequiredCratesOnPlates > 0) parts.Add("Load the pressure plate with enough mass.");
            if (level.RequiredCircuits > 0) parts.Add("Click every circuit node to connect the circuit.");
            foreach (ObjectPlacement o in level.Objects)
            {
                if (o.Kind == PuzzleObjectKind.GravityZone) { parts.Add("Mind the gravity zone."); break; }
            }
            foreach (ObjectPlacement o in level.Objects)
            {
                if (o.Kind == PuzzleObjectKind.Blocker) { parts.Add("Something is blocking the beam - drag it away."); break; }
            }
            return string.Join(" ", parts);
        }

        private static string HintFor(LevelDefinition level)
        {
            foreach (ObjectPlacement o in level.Objects)
                if (o.Kind == PuzzleObjectKind.Mirror)
                    return "Angle of incidence = angle of reflection. A mirror at 45 degrees turns the beam by 90 degrees. Select a mirror and rotate with Q/E or the mouse wheel.";
            return "Drag objects with the left mouse button. WASD moves the camera, right-drag orbits.";
        }
    }
}
