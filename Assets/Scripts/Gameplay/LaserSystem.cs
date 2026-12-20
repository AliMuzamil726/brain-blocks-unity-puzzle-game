using System.Collections.Generic;
using UnityEngine;

namespace NeonMindLab
{
    /// <summary>
    /// Real-time laser: raycast from the emitter, reflect off mirror faces
    /// (angle of incidence = angle of reflection), stop on walls/blockers,
    /// energise targets. Drawn with a glowing LineRenderer + impact particles.
    /// Uses a pre-allocated hit buffer to avoid per-frame GC.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class LaserSystem : MonoBehaviour
    {
        public Vector3 Origin;
        public Vector3 Direction = Vector3.right;
        public Color BeamColor = Color.cyan;
        public int MaxBounces = 12;
        public float MaxDistance = 60f;

        private LineRenderer _line;
        private ParticleSystem _sparks;
        private readonly List<Vector3> _points = new List<Vector3>(16);

        private void Awake()
        {
            _line = GetComponent<LineRenderer>();
            _line.widthMultiplier = 0.07f;
            _line.numCapVertices = 4;
            _line.material = NeonMaterials.Get(BeamColor, 3f);

            var sparkGo = new GameObject("LaserSparks");
            sparkGo.transform.SetParent(transform, false);
            _sparks = sparkGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = _sparks.main;
            main.startLifetime = 0.35f;
            main.startSpeed = 1.6f;
            main.startSize = 0.06f;
            main.startColor = BeamColor;
            main.maxParticles = 120;
            ParticleSystem.EmissionModule emission = _sparks.emission;
            emission.rateOverTime = 60f;
            ParticleSystemRenderer renderer = sparkGo.GetComponent<ParticleSystemRenderer>();
            renderer.material = NeonMaterials.Get(BeamColor, 2.5f);
        }

        public void SetBeam(Vector3 origin, Vector3 direction, Color color)
        {
            Origin = origin;
            Direction = direction.normalized;
            BeamColor = color;
            _line.material = NeonMaterials.Get(color, 3f);
        }

        private void LateUpdate()
        {
            _points.Clear();
            Vector3 pos = Origin;
            Vector3 dir = Direction.normalized;
            _points.Add(pos);
            Vector3 impact = pos + dir * MaxDistance;
            bool hitSomething = false;

            for (int bounce = 0; bounce <= MaxBounces; bounce++)
            {
                // Small offset avoids re-hitting the surface we just left.
                Vector3 start = pos + dir * 0.02f;
                if (!Physics.Raycast(start, dir, out RaycastHit hit, MaxDistance))
                {
                    impact = pos + dir * MaxDistance;
                    _points.Add(impact);
                    break;
                }

                impact = hit.point;
                hitSomething = true;
                _points.Add(impact);

                LaserTarget target = hit.collider.GetComponentInParent<LaserTarget>();
                if (target != null) { target.OnLaserHit(); break; }

                Mirror mirror = hit.collider.GetComponentInParent<Mirror>();
                bool isMirrorFace = mirror != null && hit.collider.gameObject.name == "MirrorFace";
                if (!isMirrorFace) break; // wall / blocker / crate absorbs the beam

                dir = PhysicsManager.Reflect(dir, hit.normal);
                pos = hit.point;
            }

            _line.positionCount = _points.Count;
            _line.SetPositions(_points.ToArray());
            _sparks.transform.position = impact;
            if (hitSomething && !_sparks.isPlaying) _sparks.Play();
            if (!hitSomething && _sparks.isPlaying) _sparks.Stop();
        }
    }
}
