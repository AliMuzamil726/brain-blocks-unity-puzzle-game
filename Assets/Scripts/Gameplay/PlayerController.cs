using UnityEngine;
using UnityEngine.EventSystems;

namespace NeonMindLab
{
    /// <summary>
    /// Windows PC controls:
    ///  - Left mouse: drag movable objects (physics crates are carried with a
    ///    spring joint so they keep weight/momentum), click circuit nodes.
    ///  - Q / E or mouse wheel over a selected mirror: rotate it.
    ///  - Right mouse drag: orbit camera. Mouse wheel: zoom. WASD: pan.
    ///  - R: reset level. H: AI hint. Esc: pause.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public Camera Cam;
        public float OrbitSpeed = 140f;
        public float PanSpeed = 9f;
        public float ZoomSpeed = 14f;
        public float MinDistance = 6f;
        public float MaxDistance = 30f;

        private Vector3 _focus = new Vector3(0f, 0.8f, 0f);
        private float _yaw = 0f;
        private float _pitch = 42f;
        private float _distance = 17f;

        private PuzzleObject _selected;
        private PuzzleObject _dragged;
        private Plane _dragPlane;
        private Vector3 _dragOffset;
        private SpringJoint _carryJoint;
        private Rigidbody _carryAnchor;

        private void Awake()
        {
            if (Cam == null) Cam = Camera.main;
            var anchorGo = new GameObject("CarryAnchor");
            _carryAnchor = anchorGo.AddComponent<Rigidbody>();
            _carryAnchor.isKinematic = true;
            _carryAnchor.useGravity = false;
        }

        private void Update()
        {
            if (UIManager.Instance != null && UIManager.Instance.State != GameState.Playing)
            {
                ReleaseDrag();
                return;
            }
            HandleKeyboard();
            HandleMouse();
            UpdateCamera();
        }

        private void HandleKeyboard()
        {
            float dt = Time.deltaTime;
            Vector3 forward = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
            Vector3 move = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) move += forward;
            if (Input.GetKey(KeyCode.S)) move -= forward;
            if (Input.GetKey(KeyCode.D)) move += right;
            if (Input.GetKey(KeyCode.A)) move -= right;
            _focus += move.normalized * PanSpeed * dt;
            _focus.x = Mathf.Clamp(_focus.x, -9f, 9f);
            _focus.z = Mathf.Clamp(_focus.z, -7f, 7f);

            // R / H / Esc and the other professional shortcuts are handled
            // centrally by UIManager (restart clears resume-save, Esc opens
            // the pause menu, etc.) so they also work while paused.

            // Rotate selected mirror with Q/E (snapping from adaptive difficulty).
            if (_selected != null && _selected.Placement != null && _selected.Placement.Rotatable)
            {
                float rotate = 0f;
                if (Input.GetKey(KeyCode.Q)) rotate += 55f * dt;
                if (Input.GetKey(KeyCode.E)) rotate -= 55f * dt;
                if (Mathf.Abs(rotate) > 0f) RotateSelected(rotate);
            }
        }

        private void HandleMouse()
        {
            float sensitivity = SaveSystem.Instance != null ? SaveSystem.Instance.Data.MouseSensitivity : 1f;

            // Orbit with right mouse.
            if (Input.GetMouseButton(1))
            {
                _yaw += Input.GetAxis("Mouse X") * OrbitSpeed * sensitivity * Time.deltaTime;
                _pitch -= Input.GetAxis("Mouse Y") * OrbitSpeed * sensitivity * Time.deltaTime;
                _pitch = Mathf.Clamp(_pitch, 12f, 78f);
            }

            // Zoom, unless the wheel is rotating a selected mirror.
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(wheel) > 0.001f)
            {
                if (_selected != null && _selected.Placement != null && _selected.Placement.Rotatable
                    && Input.GetKey(KeyCode.LeftShift))
                    RotateSelected(wheel * 120f);
                else
                    _distance = Mathf.Clamp(_distance - wheel * ZoomSpeed, MinDistance, MaxDistance);
            }

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (Input.GetMouseButtonDown(0) && !overUi) BeginDrag();
            if (_dragged != null && Input.GetMouseButton(0)) ContinueDrag();
            if (Input.GetMouseButtonUp(0)) ReleaseDrag();
        }

        private void BeginDrag()
        {
            // Tune on every gameplay click (object, circuit node or empty floor).
            SoundManager.Instance?.PlayGameplayClick();
            Ray ray = Cam.ScreenPointToRay(Input.mousePosition);
            if (!Physics.Raycast(ray, out RaycastHit hit, 100f)) { _selected = null; return; }

            PuzzleObject obj = hit.collider.GetComponentInParent<PuzzleObject>();
            if (obj == null) { _selected = null; return; }
            _selected = obj;

            if (obj is CircuitNode node)
            {
                node.Toggle();
                AIAssistant.Instance?.NotifyPlayerAction();
                return;
            }

            if (obj.Placement == null || !obj.Placement.Movable) return;
            _dragged = obj;
            obj.IsBeingDragged = true;
            _dragPlane = new Plane(Vector3.up, new Vector3(0f, Mathf.Max(0.6f, obj.transform.position.y), 0f));
            if (_dragPlane.Raycast(ray, out float enter))
                _dragOffset = obj.transform.position - ray.GetPoint(enter);

            if (obj.Body != null && !obj.Body.isKinematic)
            {
                // Spring-carry: keeps real weight, swing and collisions.
                _carryAnchor.position = obj.Body.worldCenterOfMass;
                _carryJoint = obj.gameObject.AddComponent<SpringJoint>();
                _carryJoint.connectedBody = _carryAnchor;
                _carryJoint.spring = 90f;
                _carryJoint.damper = 12f;
                _carryJoint.maxDistance = 0.05f;
                _carryJoint.autoConfigureConnectedAnchor = false;
                _carryJoint.anchor = Vector3.zero;
                _carryJoint.connectedAnchor = Vector3.zero;
                obj.Body.WakeUp();
            }
        }

        private void ContinueDrag()
        {
            Ray ray = Cam.ScreenPointToRay(Input.mousePosition);
            if (!_dragPlane.Raycast(ray, out float enter)) return;
            Vector3 target = ray.GetPoint(enter) + _dragOffset;
            target.x = Mathf.Clamp(target.x, -7.4f, 7.4f);
            target.z = Mathf.Clamp(target.z, -5.4f, 5.4f);

            if (_carryJoint != null)
            {
                target.y = Mathf.Max(target.y, 1.1f); // lift while carrying
                _carryAnchor.MovePosition(target);
            }
            else
            {
                // Kinematic objects (mirrors) slide on the floor plane.
                target.y = _dragged.transform.position.y;
                _dragged.transform.position = Vector3.Lerp(
                    _dragged.transform.position, target, 1f - Mathf.Exp(-18f * Time.deltaTime));
            }
            AIAssistant.Instance?.NotifyPlayerAction();
        }

        private void ReleaseDrag()
        {
            if (_carryJoint != null) Destroy(_carryJoint);
            _carryJoint = null;
            if (_dragged != null)
            {
                _dragged.IsBeingDragged = false;
                SoundManager.Instance?.PlayDrop();
                AIAssistant.Instance?.NotifyPlayerAction();
            }
            _dragged = null;
        }

        private void RotateSelected(float degrees)
        {
            float yaw = _selected.transform.eulerAngles.y + degrees;
            float snap = AIAssistant.Instance != null ? AIAssistant.Instance.RotationSnapDegrees : 0f;
            if (snap > 0f && !Input.GetKey(KeyCode.Q) && !Input.GetKey(KeyCode.E))
                yaw = Mathf.Round(yaw / snap) * snap;
            _selected.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            AIAssistant.Instance?.NotifyPlayerAction();
        }

        private void UpdateCamera()
        {
            if (Cam == null) return;
            Quaternion rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 offset = rotation * new Vector3(0f, 0f, -_distance);
            Vector3 desired = _focus + offset;
            Cam.transform.position = Vector3.Lerp(
                Cam.transform.position, desired, 1f - Mathf.Exp(-10f * Time.deltaTime));
            Cam.transform.LookAt(_focus);
        }

        /// <summary>Menu backdrop framing.</summary>
        public void FrameMenu()
        {
            _focus = new Vector3(0f, 0.8f, 0f);
            _yaw = 25f; _pitch = 38f; _distance = 19f;
        }
    }
}
