using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Laboratory.Core;

namespace Laboratory.InputDrivers
{
    /// <summary>
    /// Converts split-keyboard input, mouse pointer aiming, and optional gamepad input into an EntityInputPayload.
    /// </summary>
    public class LocalPlayerInputDriver : MonoBehaviour
    {
        [Header("Target Entity")]
        [Tooltip("Entity receiving input commands. If null, will search on this GameObject.")]
        [SerializeField] private MonoBehaviour targetControllable;

        [Header("Player Identification")]
        [Tooltip("0 = Player 1 (WASD + Mouse/JKL), 1 = Player 2 (Arrows + Numpad/,./), 1+ = Gamepads 1..3")]
        [SerializeField] private int playerIndex = 0;

        private IControllable _controllable;
        private uint _tickCounter;
        private Camera _cachedCamera;

        private void Awake()
        {
            if (targetControllable != null && targetControllable is IControllable c)
            {
                _controllable = c;
            }
            else
            {
                _controllable = GetComponent<IControllable>();
            }
        }

        private void Update()
        {
            if (_controllable == null) return;

            EntityInputPayload payload = GatherInputPayload();
            _controllable.ProcessInput(in payload);
        }

        private EntityInputPayload GatherInputPayload()
        {
            var payload = new EntityInputPayload
            {
                Tick = _tickCounter++
            };

            if (playerIndex == 0)
            {
                PollKeyboardAndMouse(ref payload);
            }
            else if (playerIndex > 0)
            {
                if (playerIndex == 1) PollRightKeyboard(ref payload);
                PollGamepad(playerIndex - 1, ref payload);
            }

            return payload;
        }

        private void PollKeyboardAndMouse(ref EntityInputPayload payload)
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            if (keyboard != null)
            {
                payload.MoveDirection = Vector2.ClampMagnitude(new Vector2(
                    (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                    (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f)), 1f);

                payload.PrimaryAction = keyboard.jKey.wasPressedThisFrame;
                payload.SecondaryAction = keyboard.kKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame;
                payload.ThirdAction = keyboard.lKey.wasPressedThisFrame || keyboard.rKey.wasPressedThisFrame;
                payload.SprintAction = keyboard.leftShiftKey.isPressed;
                payload.JumpAction = keyboard.spaceKey.isPressed;
                payload.DashAction = keyboard.qKey.wasPressedThisFrame || keyboard.leftCtrlKey.wasPressedThisFrame;
            }

            if (mouse != null && !IsPointerOverUI())
            {
                bool leftClick = mouse.leftButton.wasPressedThisFrame;
                bool middleClick = mouse.middleButton.wasPressedThisFrame;
                bool rightClick = mouse.rightButton.wasPressedThisFrame;

                payload.PrimaryAction |= leftClick;
                payload.SecondaryAction |= middleClick;
                payload.ThirdAction |= rightClick;

                if (leftClick || middleClick || rightClick)
                {
                    if (TryGetMouseGroundPoint(mouse.position.ReadValue(), out Vector3 hitWorldPos))
                    {
                        payload.AimWorldPosition = hitWorldPos;
                        Vector3 dir = hitWorldPos - transform.position;
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.01f)
                        {
                            dir.Normalize();
                            payload.AimDirection = new Vector2(dir.x, dir.z);
                            payload.UseAimRotation = true;
                        }
                    }
                }
            }
        }

        private void PollRightKeyboard(ref EntityInputPayload payload)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            payload.MoveDirection = Vector2.ClampMagnitude(new Vector2(
                (keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.leftArrowKey.isPressed ? 1f : 0f),
                (keyboard.upArrowKey.isPressed ? 1f : 0f) - (keyboard.downArrowKey.isPressed ? 1f : 0f)), 1f);

            payload.PrimaryAction = keyboard.numpad1Key.wasPressedThisFrame
                || keyboard.digit1Key.wasPressedThisFrame
                || keyboard.commaKey.wasPressedThisFrame;

            payload.SecondaryAction = keyboard.numpad2Key.wasPressedThisFrame
                || keyboard.digit2Key.wasPressedThisFrame
                || keyboard.periodKey.wasPressedThisFrame;

            payload.ThirdAction = keyboard.numpad3Key.wasPressedThisFrame
                || keyboard.digit3Key.wasPressedThisFrame
                || keyboard.slashKey.wasPressedThisFrame;

            payload.SprintAction = keyboard.numpad0Key.isPressed
                || keyboard.digit0Key.isPressed
                || keyboard.rightShiftKey.isPressed;

            payload.JumpAction = keyboard.enterKey.isPressed
                || keyboard.numpadEnterKey.isPressed;

            payload.DashAction = keyboard.rightCtrlKey.wasPressedThisFrame
                || keyboard.numpad4Key.wasPressedThisFrame
                || keyboard.digit4Key.wasPressedThisFrame
                || keyboard.rightAltKey.wasPressedThisFrame;
        }

        private void PollGamepad(int gamepadIndex, ref EntityInputPayload payload)
        {
            if (Gamepad.all.Count <= gamepadIndex) return;

            var gamepad = Gamepad.all[gamepadIndex];
            if (gamepad == null) return;

            Vector2 stick = gamepad.leftStick.ReadValue();
            if (payload.MoveDirection == Vector2.zero && stick.sqrMagnitude > 0.02f)
            {
                payload.MoveDirection = Vector2.ClampMagnitude(stick, 1f);
            }

            Vector2 rightStick = gamepad.rightStick.ReadValue();
            if (rightStick.sqrMagnitude > 0.1f)
            {
                payload.AimDirection = rightStick.normalized;
            }

            payload.PrimaryAction |= gamepad.buttonWest.wasPressedThisFrame || gamepad.rightTrigger.wasPressedThisFrame;
            payload.SecondaryAction |= gamepad.leftShoulder.wasPressedThisFrame;
            payload.ThirdAction |= gamepad.buttonNorth.wasPressedThisFrame || gamepad.rightShoulder.wasPressedThisFrame;
            payload.SprintAction |= gamepad.buttonEast.isPressed || gamepad.leftTrigger.isPressed;
            payload.JumpAction |= gamepad.buttonSouth.isPressed;
            payload.DashAction |= gamepad.leftStickButton.wasPressedThisFrame || gamepad.dpad.down.wasPressedThisFrame;
        }

        private bool TryGetMouseGroundPoint(Vector2 screenPos, out Vector3 worldPoint)
        {
            if (_cachedCamera == null) _cachedCamera = Camera.main;
            if (_cachedCamera == null)
            {
                worldPoint = default;
                return false;
            }

            Ray ray = _cachedCamera.ScreenPointToRay(screenPos);
            Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
            if (groundPlane.Raycast(ray, out float enter))
            {
                worldPoint = ray.GetPoint(enter);
                return true;
            }

            worldPoint = default;
            return false;
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        /// <summary>
        /// Binds a controllable target entity and player index at runtime (e.g. from LocalGameManager).
        /// </summary>
        public void BindControllable(IControllable target, int index)
        {
            _controllable = target;
            playerIndex = index;
        }
    }
}
