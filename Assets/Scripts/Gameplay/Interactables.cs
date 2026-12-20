using UnityEngine;

namespace NeonMindLab
{
    /// <summary>
    /// Base class for everything the player can grab/rotate. PlayerController
    /// raycasts for this component; PuzzleManager reads Solution* for hints.
    /// </summary>
    public class PuzzleObject : MonoBehaviour
    {
        public ObjectPlacement Placement;
        public bool IsBeingDragged;
        public Rigidbody Body;

        public virtual void Init(ObjectPlacement placement)
        {
            Placement = placement;
            Body = GetComponent<Rigidbody>();
        }

        /// <summary>0 = perfectly solved, larger = further from solution.</summary>
        public float SolutionError()
        {
            if (Placement == null) return 0f;
            float posError = Vector3.Distance(
                new Vector3(transform.position.x, 0f, transform.position.z),
                new Vector3(Placement.SolutionPosition.x, 0f, Placement.SolutionPosition.z));
            float yawError = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, Placement.SolutionYaw)) / 45f;
            return posError + yawError;
        }

        public void Highlight(bool on, Color accent)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (r.material.HasProperty("_EmissionColor"))
                {
                    r.material.EnableKeyword("_EMISSION");
                    r.material.SetColor("_EmissionColor", on ? accent * 1.6f : Color.black);
                }
            }
        }
    }

    /// <summary>Draggable physics crate: falls, rolls, bounces, has real mass.</summary>
    public class DraggableCrate : PuzzleObject
    {
        public override void Init(ObjectPlacement placement)
        {
            base.Init(placement);
            if (Body != null)
            {
                Body.mass = Mathf.Max(0.2f, placement.Mass);
                Body.drag = 0.4f;
                Body.angularDrag = 0.6f;
                Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                PhysicsManager.Instance?.Track(Body);
            }
        }
    }

    /// <summary>
    /// Rotatable mirror. The laser system reflects off the "MirrorFace"
    /// child collider; rotating the mirror changes the reflection angle.
    /// </summary>
    public class Mirror : PuzzleObject
    {
        public Transform Face;
    }

    public enum GravityZoneMode { Directional, Radial }

    /// <summary>Volume that bends gravity for rigidbodies inside it.</summary>
    public class GravityZone : PuzzleObject
    {
        public float Radius = 3.5f;
        public float Strength = -18f;                 // directional: extra m/s^2 along Direction
        public Vector3 Direction = Vector3.down;      // negative strength + down = anti-gravity lift
        public GravityZoneMode Mode = GravityZoneMode.Directional;

        public override void Init(ObjectPlacement placement)
        {
            base.Init(placement);
            Radius = placement.GravityRadius;
            Strength = placement.GravityStrength;
            PhysicsManager.Instance?.RegisterZone(this);
        }

        private void OnDestroy() => PhysicsManager.Instance?.UnregisterZone(this);
    }

    /// <summary>
    /// Kinematic platform ping-ponging along an axis. Uses Rigidbody.MovePosition
    /// in FixedUpdate so carried crates/mirrors ride smoothly without jitter.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class MovingPlatform : PuzzleObject
    {
        private Vector3 _start;
        private Vector3 _axis;
        private float _distance;
        private float _speed;
        private float _phase;

        public override void Init(ObjectPlacement placement)
        {
            base.Init(placement);
            _start = transform.position;
            _axis = placement.MoveAxis.normalized;
            _distance = placement.MoveDistance;
            _speed = placement.MoveSpeed;
            _phase = Random.Range(0f, Mathf.PI * 2f);
            Body.isKinematic = true;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void FixedUpdate()
        {
            float t = Mathf.Sin(Time.time * _speed + _phase) * 0.5f + 0.5f; // 0..1
            Vector3 target = _start + _axis * (_distance * (t - 0.5f) * 2f);
            Body.MovePosition(target);
        }
    }

    /// <summary>
    /// Pressure plate: satisfied when enough crate mass rests on it.
    /// Mass matters, so a light crate may need a heavy partner (balance maths).
    /// </summary>
    public class WeightPlate : PuzzleObject
    {
        public float RequiredMass = 2f;
        public float CurrentMass { get; private set; }
        public bool IsSatisfied => CurrentMass >= RequiredMass - 0.01f;

        private Renderer _renderer;
        private void Awake() => _renderer = GetComponentInChildren<Renderer>();

        private void OnTriggerStay(Collider other)
        {
            // Recomputed in FixedUpdate via overlap; trigger keeps it awake.
        }

        private void FixedUpdate()
        {
            CurrentMass = 0f;
            Collider[] hits = Physics.OverlapBox(
                transform.position + Vector3.up * 0.6f,
                new Vector3(0.7f, 0.6f, 0.7f), Quaternion.identity);
            foreach (Collider hit in hits)
            {
                DraggableCrate crate = hit.GetComponentInParent<DraggableCrate>();
                if (crate != null && crate.Body != null) CurrentMass += crate.Body.mass;
            }
            if (_renderer != null)
                _renderer.material = NeonMaterials.Get(
                    IsSatisfied ? NeonMaterials.Success : BrainPalette.Yellow,
                    IsSatisfied ? 1.8f : 0.4f);
        }
    }

    /// <summary>
    /// Circuit node: click (or drag a crate onto it) to toggle connected.
    /// Connected nodes draw a glowing line to the next node in the chain.
    /// </summary>
    public class CircuitNode : PuzzleObject
    {
        public bool Connected { get; private set; }
        public CircuitNode Next;
        private LineRenderer _wire;
        private Renderer _renderer;

        private void Awake()
        {
            _renderer = GetComponentInChildren<Renderer>();
            _wire = gameObject.AddComponent<LineRenderer>();
            _wire.widthMultiplier = 0.05f;
            _wire.positionCount = 2;
            _wire.material = NeonMaterials.Get(NeonMaterials.Success, 2f);
            _wire.enabled = false;
        }

        public void Toggle()
        {
            Connected = !Connected;
            Refresh();
            if (SoundManager.Instance != null) SoundManager.Instance.PlayAt(transform.position, Connected);
        }

        public void SetConnected(bool value) { Connected = value; Refresh(); }

        private void Refresh()
        {
            if (_renderer != null)
                _renderer.material = NeonMaterials.Get(
                    Connected ? NeonMaterials.Success : BrainPalette.Orange,
                    Connected ? 2f : 0.3f);
            _wire.enabled = Connected && Next != null;
        }

        private void LateUpdate()
        {
            if (_wire.enabled && Next != null)
            {
                _wire.SetPosition(0, transform.position + Vector3.up * 0.4f);
                _wire.SetPosition(1, Next.transform.position + Vector3.up * 0.4f);
            }
        }
    }

    /// <summary>Laser receiver. Energised while the beam hits it.</summary>
    public class LaserTarget : MonoBehaviour
    {
        public bool IsEnergised { get; private set; }
        private float _lastHitTime = -10f;
        private Renderer _renderer;

        private void Awake() => _renderer = GetComponentInChildren<Renderer>();

        public void OnLaserHit()
        {
            _lastHitTime = Time.time;
            if (!IsEnergised && SoundManager.Instance != null)
                SoundManager.Instance.PlayAt(transform.position, true);
        }

        private void Update()
        {
            IsEnergised = Time.time - _lastHitTime < 0.15f;
            if (_renderer != null)
                _renderer.material = NeonMaterials.Get(
                    IsEnergised ? NeonMaterials.Success : NeonMaterials.Danger,
                    IsEnergised ? 2.5f : 0.8f);
        }
    }

    /// <summary>Static blocker that absorbs the laser (must be moved/avoided).</summary>
    public class Blocker : PuzzleObject { }
}
