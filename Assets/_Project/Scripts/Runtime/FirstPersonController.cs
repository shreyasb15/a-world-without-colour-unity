using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace AWWC.Painting
{
    /// <summary>Simple first-person walker: WASD, mouse look, sprint, jump. Esc frees the cursor.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        public InputActionAsset actions;
        public Transform cameraPivot;

        [Header("Movement")]
        public float walkSpeed = 4.5f;
        public float sprintSpeed = 7.5f;
        [Tooltip("Set by upgrades. Multiplies walk and sprint speed.")]
        public float speedMultiplier = 1f;
        public float acceleration = 14f;
        public float jumpHeight = 1.1f;
        public float gravity = -22f;

        [Header("Look")]
        [Tooltip("Degrees per pixel of mouse movement.")]
        public float mouseSensitivity = 0.12f;
        [Tooltip("Degrees per second at full stick deflection.")]
        public float stickSensitivity = 160f;
        public float minPitch = -85f;
        public float maxPitch = 85f;

        /// <summary>True while the cursor is captured and the player is in control.</summary>
        public static bool CursorCaptured { get; private set; }

        CharacterController controller;
        InputAction move, look, jump, sprint, attack;
        Vector3 horizontalVelocity;
        float verticalVelocity;
        float pitch;

        public Vector3 Velocity => horizontalVelocity + Vector3.up * verticalVelocity;
        /// <summary>Look rotation applied this frame (yaw, pitch) in degrees, for view-model sway.</summary>
        public Vector2 LookDelta { get; private set; }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            var map = actions.FindActionMap("Player", true);
            move = map.FindAction("Move", true);
            look = map.FindAction("Look", true);
            jump = map.FindAction("Jump", true);
            sprint = map.FindAction("Sprint", true);
            attack = map.FindAction("Paint", true);
            if (cameraPivot != null) pitch = NormalisePitch(cameraPivot.localEulerAngles.x);
        }

        void OnEnable()
        {
            actions.FindActionMap("Player", true).Enable();
            SetCursorCaptured(true);
        }

        void OnDisable() => SetCursorCaptured(false);

        void Update()
        {
            var kb = Keyboard.current;
            // A menu (the shop) owns the cursor while it's open, and on the frame it closes.
            bool menuBusy = MenuOpen || MenuClosedFrame == Time.frameCount;
            if (!menuBusy)
            {
                if (kb != null && kb.escapeKey.wasPressedThisFrame) SetCursorCaptured(false);
                else if (!CursorCaptured && attack.WasPressedThisFrame() && !PointerOverUI()) SetCursorCaptured(true);
            }

            UpdateLook();
            UpdateMove();
        }

        void UpdateLook()
        {
            LookDelta = Vector2.zero;
            if (!CursorCaptured) return;

            Vector2 raw = look.ReadValue<Vector2>();
            bool isMouse = look.activeControl != null && look.activeControl.device is Pointer;
            Vector2 delta = isMouse ? raw * mouseSensitivity : raw * (stickSensitivity * Time.deltaTime);

            transform.Rotate(0f, delta.x, 0f, Space.Self);
            pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            LookDelta = delta;
        }

        void UpdateMove()
        {
            Vector2 input = CursorCaptured ? move.ReadValue<Vector2>() : Vector2.zero;
            float speed = (sprint.IsPressed() ? sprintSpeed : walkSpeed) * speedMultiplier;
            Vector3 target = (transform.right * input.x + transform.forward * input.y) * speed;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, target, acceleration * speed * Time.deltaTime);

            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -2f;
                if (CursorCaptured && jump.WasPressedThisFrame())
                    verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
            }
            verticalVelocity += gravity * Time.deltaTime;

            controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);
        }

        /// <summary>True while a menu such as the shop is open (it handles Esc itself).</summary>
        public static bool MenuOpen { get; set; }
        /// <summary>Frame a menu closed on, so the same key press doesn't also pause.</summary>
        public static int MenuClosedFrame { get; set; } = -1;
        /// <summary>Time the cursor was last captured; clicks right after don't paint.</summary>
        public static float CapturedAt { get; private set; } = -999f;

        public static void SetCursorCaptured(bool captured)
        {
            if (captured && !CursorCaptured) CapturedAt = Time.unscaledTime;
            CursorCaptured = captured;
            Cursor.lockState = captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !captured;
        }

        static float NormalisePitch(float x) => x > 180f ? x - 360f : x;

        // Clicking a button on the pause card shouldn't also resume the game.
        static bool PointerOverUI() => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// <summary>Camera pitch in degrees (positive looks down).</summary>
        public float Pitch => pitch;

        /// <summary>Moves the player instantly (e.g. when loading a save).</summary>
        public void Teleport(Vector3 position, float yaw, float newPitch)
        {
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = wasEnabled;
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0f;
            pitch = Mathf.Clamp(newPitch, minPitch, maxPitch);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
