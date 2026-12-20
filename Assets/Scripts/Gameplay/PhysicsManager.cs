using System.Collections.Generic;
using UnityEngine;

namespace NeonMindLab
{
    /// <summary>
    /// Central physics helper:
    ///  - Registry of gravity zones; applies extra force to rigidbodies inside.
    ///  - Projectile trajectory prediction (used for throw-arc previews).
    ///  - Weight/balance maths for plates (torque = mass * distance).
    ///  - Reflection helper shared by the laser system.
    /// Unity's own Rigidbody/Collider/Joint solver does the heavy lifting.
    /// </summary>
    public class PhysicsManager : MonoBehaviour
    {
        public static PhysicsManager Instance { get; private set; }

        private readonly List<GravityZone> _zones = new List<GravityZone>();
        private readonly List<Rigidbody> _tracked = new List<Rigidbody>();

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            // Realistic but slightly floaty lab gravity feels best for puzzles.
            Physics.gravity = new Vector3(0f, -14f, 0f);
            Physics.defaultSolverIterations = 8;
            Physics.defaultSolverVelocityIterations = 4;
        }

        public void RegisterZone(GravityZone zone) { if (!_zones.Contains(zone)) _zones.Add(zone); }
        public void UnregisterZone(GravityZone zone) => _zones.Remove(zone);
        public void Track(Rigidbody body) { if (body != null && !_tracked.Contains(body)) _tracked.Add(body); }
        public void Untrack(Rigidbody body) => _tracked.Remove(body);
        public void ClearLevel() { _zones.Clear(); _tracked.Clear(); }

        private void FixedUpdate()
        {
            for (int i = _tracked.Count - 1; i >= 0; i--)
            {
                Rigidbody body = _tracked[i];
                if (body == null) { _tracked.RemoveAt(i); continue; }
                if (body.isKinematic || body.IsSleeping()) continue;
                Vector3 extra = GravityAt(body.worldCenterOfMass);
                if (extra.sqrMagnitude > 0.0001f)
                    body.AddForce(extra * body.mass, ForceMode.Force);
            }
        }

        /// <summary>Total zone gravity (m/s^2) at a point, on top of Physics.gravity.</summary>
        public Vector3 GravityAt(Vector3 point)
        {
            Vector3 total = Vector3.zero;
            foreach (GravityZone zone in _zones)
            {
                if (zone == null) continue;
                Vector3 offset = point - zone.transform.position;
                float dist = offset.magnitude;
                if (dist > zone.Radius || dist < 0.001f) continue;
                // Smooth falloff so objects do not snap at the zone edge.
                float falloff = 1f - dist / zone.Radius;
                if (zone.Mode == GravityZoneMode.Directional)
                    total += zone.Direction.normalized * zone.Strength * falloff;
                else // Radial: pull toward (or push from) the centre.
                    total += -offset.normalized * zone.Strength * falloff;
            }
            return total;
        }

        /// <summary>
        /// Angle of incidence = angle of reflection:
        /// R = I - 2 (I . N) N   (Vector3.Reflect implements exactly this).
        /// </summary>
        public static Vector3 Reflect(Vector3 incident, Vector3 normal)
        {
            return Vector3.Reflect(incident.normalized, normal.normalized);
        }

        /// <summary>
        /// Predicts a projectile arc: p(t) = p0 + v0*t + 0.5*g*t^2.
        /// Stops early if the arc hits a collider. Returns sampled points
        /// suitable for a LineRenderer preview.
        /// </summary>
        public List<Vector3> PredictTrajectory(Vector3 origin, Vector3 velocity, int steps = 40, float stepTime = 0.08f)
        {
            var points = new List<Vector3>(steps);
            Vector3 pos = origin;
            Vector3 vel = velocity;
            points.Add(pos);
            for (int i = 1; i < steps; i++)
            {
                Vector3 accel = Physics.gravity + GravityAt(pos);
                Vector3 next = pos + vel * stepTime + 0.5f * accel * stepTime * stepTime;
                vel += accel * stepTime;
                if (Physics.Linecast(pos, next, out RaycastHit hit))
                {
                    points.Add(hit.point);
                    break;
                }
                pos = next;
                points.Add(pos);
            }
            return points;
        }

        /// <summary>
        /// Balance check for a see-saw / weight puzzle:
        /// net torque = sum(mass_i * signedDistance_i). Balanced when |torque| &lt; tolerance.
        /// </summary>
        public static float NetTorque(IEnumerable<(float mass, float signedDistance)> loads)
        {
            float torque = 0f;
            foreach ((float mass, float d) in loads) torque += mass * d;
            return torque;
        }

        public static bool IsBalanced(IEnumerable<(float mass, float signedDistance)> loads, float tolerance = 0.5f)
        {
            return Mathf.Abs(NetTorque(loads)) <= tolerance;
        }

        /// <summary>Launch velocity needed to reach a target in a given flight time.</summary>
        public static Vector3 VelocityToHit(Vector3 from, Vector3 to, float flightTime)
        {
            flightTime = Mathf.Max(0.05f, flightTime);
            Vector3 delta = to - from;
            return delta / flightTime - 0.5f * Physics.gravity * flightTime;
        }
    }
}
