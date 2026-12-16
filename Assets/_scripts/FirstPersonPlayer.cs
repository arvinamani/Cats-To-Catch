using UnityEngine;
using UnityEngine.InputSystem;

namespace LostCatsPrototype
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonPlayer : MonoBehaviour
    {
        public GameManager gameManager;
        [Header("Movement")]
        public InputActionReference move;
        [Min(.1f)] public float walkSpeed = 4;
        [Min(.1f)] public float sprintSpeed = 7;
        public Key sprintKey = Key.LeftShift;
        [Min(0)] public float gravity = 20;

        [Header("Mouse look")]
        public Camera eyes;
        public InputActionReference look;
        [Range(.01f, 1)] public float sensitivity = .12f;
        [Range(30, 89)] public float pitchLimit = 85;
        public bool invertY;

        [Header("Actions")]
        public PlayerGrab grab;
        public Key foodKey = Key.F;
        public Key debugKey = Key.F1;

        public bool Looking { get; private set; }
        CharacterController body;
        float pitch, verticalSpeed;
        bool enableMove, enableLook;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            pitch = Mathf.DeltaAngle(0, eyes.transform.localEulerAngles.x);
        }

        void OnEnable()
        {
            enableMove = !move.action.enabled;
            enableLook = !look.action.enabled;
            if (enableMove) move.action.Enable();
            if (enableLook) look.action.Enable();
            SetLook(true);
        }

        void OnDisable()
        {
            if (enableMove) move.action.Disable();
            if (enableLook) look.action.Disable();
            SetLook(false);
            gameManager?.SetPaused(false);
        }

        void SetLook(bool active)
        {
            Looking = active;
            if (!active && grab) grab.Cancel();
            Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !active;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && Looking && !gameManager.Finished) Pause();
        }

        void Pause()
        {
            SetLook(false);
            gameManager.SetPaused(true);
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (gameManager.Finished)
            {
                if (Looking) SetLook(false);
                return;
            }
            // Unity can also release the pointer itself when leaving the Game view.
            bool escape = keys != null && keys.escapeKey.wasPressedThisFrame;
            bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (!Looking)
            {
                if (click || escape)
                {
                    gameManager.SetPaused(false);
                    SetLook(true);
                }
                return; // Consume the resume click.
            }
            if (escape || Cursor.lockState != CursorLockMode.Locked)
            {
                Pause();
                return;
            }

            Vector2 delta = look.action.ReadValue<Vector2>() * sensitivity;
            transform.Rotate(0, delta.x, 0);
            pitch = Mathf.Clamp(pitch + (invertY ? delta.y : -delta.y), -pitchLimit, pitchLimit);
            eyes.transform.localRotation = Quaternion.Euler(pitch, 0, 0);

            Vector2 input = Vector2.ClampMagnitude(move.action.ReadValue<Vector2>(), 1);
            float speed = keys != null && keys[sprintKey].isPressed ? sprintSpeed : walkSpeed;
            Vector3 velocity = (transform.right * input.x + transform.forward * input.y) * speed;
            verticalSpeed = body.isGrounded ? -2 : verticalSpeed - gravity * Time.deltaTime;
            velocity.y = verticalSpeed;
            body.Move(velocity * Time.deltaTime);

            if (click) grab.Begin();
            if (keys == null) return;
            if (keys[foodKey].wasPressedThisFrame) gameManager.PlaceFood();
            if (keys[debugKey].wasPressedThisFrame) gameManager.ToggleDebug();
        }
    }
}
