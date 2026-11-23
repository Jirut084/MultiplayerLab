using UnityEngine;
using UnityEngine.InputSystem;
using DG333.Core;

namespace DG333.InputDrivers
{
    /// <summary>เลือกอุปกรณ์ที่ Driver นี้อ่านค่า</summary>
    public enum InputRoute
    {
        /// <summary>Keyboard + Mouse + Gamepad ตัวแรก (โหมด Online: เครื่องหนึ่งมีผู้เล่นคนเดียว)</summary>
        Any,
        /// <summary>Keyboard + Mouse เท่านั้น (โหมด Local: Player 1 alias)</summary>
        KeyboardMouse,
        /// <summary>Keyboard ฝั่งซ้าย (WASD + Space + Left Shift + J/F/LeftClick + K/RightClick)</summary>
        KeyboardLeft,
        /// <summary>Keyboard ฝั่งขวา (ลูกศร + Enter + Right Shift + Numpad 1/Comma + Numpad 2/Period)</summary>
        KeyboardRight,
        /// <summary>Gamepad ตามลำดับที่กำหนดเท่านั้น (โหมด Local: Player 2+)</summary>
        Gamepad
    }

    /// <summary>
    /// แปลง Hardware Input เป็น EntityInputPayload (รองรับ split-keyboard ซ้าย/ขวา และ Gamepad ตาม lab_01)
    /// ไม่มี Mirror — ใช้ได้ทั้ง Online (Route = Any) และ Local Multiplayer (แยกอุปกรณ์ตามผู้เล่น)
    /// การเดินและกล้องส่งผ่าน StarterAssetsInputs ในโหมด Decoupled
    /// </summary>
    public class LocalPlayerInputDriver : MonoBehaviour
    {
        private IControllable _controllable;
        private InputRoute _route = InputRoute.Any;
        private int _gamepadIndex;
        private uint _tickCounter;

        /// <summary>ผูก Entity โดยอ่านทุกอุปกรณ์ (Online)</summary>
        public void Bind(IControllable target)
        {
            Bind(target, InputRoute.Any, 0);
        }

        /// <summary>ผูก Entity พร้อมเลือกอุปกรณ์ (Local Multiplayer)</summary>
        public void Bind(IControllable target, InputRoute route, int gamepadIndex = 0)
        {
            _controllable = target;
            _route = route;
            _gamepadIndex = Mathf.Max(0, gamepadIndex);
        }

        /// <summary>ความเข้ากันได้กับ lab_01: BindControllable(target, playerId)</summary>
        public void BindControllable(IControllable target, int index)
        {
            InputRoute route = (index == 0) ? InputRoute.KeyboardLeft : InputRoute.KeyboardRight;
            Bind(target, route, index);
        }

        private void Update()
        {
            if (_controllable == null || !Application.isFocused) return;

            var payload = new EntityInputPayload { Tick = _tickCounter++ };

            switch (_route)
            {
                case InputRoute.Any:
                    PollLeftKeyboard(ref payload);
                    PollGamepad(Gamepad.current, ref payload);
                    break;

                case InputRoute.KeyboardMouse:
                case InputRoute.KeyboardLeft:
                    PollLeftKeyboard(ref payload);
                    // หากมี Gamepad ตั้งแต่ 2 ตัวขึ้นไป P1 สามารถใช้ Gamepad ตัวแรกได้ (ถ้ามีตัวเดียว สงวนให้ P2)
                    if (Gamepad.all.Count > 1)
                    {
                        PollGamepad(Gamepad.all[0], ref payload);
                    }
                    break;

                case InputRoute.KeyboardRight:
                    PollRightKeyboard(ref payload);
                    // P2 ใช้ Keyboard ฝั่งขวา หรือใช้ Gamepad ตัวแรก (ถ้ามี 1 ตัว) หรือตัวที่สอง (ถ้ามี 2 ตัวขึ้นไป)
                    int p2GamepadIndex = Gamepad.all.Count > 1 ? 1 : 0;
                    if (Gamepad.all.Count > p2GamepadIndex)
                    {
                        PollGamepad(Gamepad.all[p2GamepadIndex], ref payload);
                    }
                    break;

                case InputRoute.Gamepad:
                    if (Gamepad.all.Count > _gamepadIndex)
                    {
                        PollGamepad(Gamepad.all[_gamepadIndex], ref payload);
                    }
                    break;
            }

            _controllable.ProcessInput(in payload);
        }

        private static void PollLeftKeyboard(ref EntityInputPayload payload)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                payload.MoveDirection = Vector2.ClampMagnitude(new Vector2(
                    (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                    (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f)), 1f);

                payload.PrimaryAction |= keyboard.jKey.wasPressedThisFrame;
                payload.SecondaryAction |= keyboard.kKey.wasPressedThisFrame || keyboard.fKey.wasPressedThisFrame;
                payload.ThirdAction |= keyboard.lKey.wasPressedThisFrame;
                payload.SprintAction |= keyboard.leftShiftKey.isPressed;
                payload.JumpAction |= keyboard.spaceKey.isPressed;
            }

            var mouse = Mouse.current;
            if (mouse != null)
            {
                payload.PrimaryAction |= mouse.leftButton.wasPressedThisFrame;
                payload.ThirdAction |= mouse.rightButton.wasPressedThisFrame;
            }
        }

        private static void PollRightKeyboard(ref EntityInputPayload payload)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            payload.MoveDirection = Vector2.ClampMagnitude(new Vector2(
                (keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.leftArrowKey.isPressed ? 1f : 0f),
                (keyboard.upArrowKey.isPressed ? 1f : 0f) - (keyboard.downArrowKey.isPressed ? 1f : 0f)), 1f);

            payload.PrimaryAction |= keyboard.numpad1Key.wasPressedThisFrame || keyboard.commaKey.wasPressedThisFrame;
            payload.SecondaryAction |= keyboard.numpad2Key.wasPressedThisFrame;
            payload.ThirdAction |= keyboard.numpad3Key.wasPressedThisFrame || keyboard.periodKey.wasPressedThisFrame;
            payload.SprintAction |= keyboard.numpad0Key.isPressed || keyboard.rightShiftKey.isPressed;
            payload.JumpAction |= keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed;
        }

        private static void PollGamepad(Gamepad gamepad, ref EntityInputPayload payload)
        {
            if (gamepad == null) return;

            if (payload.MoveDirection == Vector2.zero)
            {
                payload.MoveDirection = gamepad.leftStick.ReadValue();
            }

            payload.PrimaryAction |= gamepad.buttonWest.wasPressedThisFrame || gamepad.rightTrigger.wasPressedThisFrame;
            payload.SecondaryAction |= gamepad.leftShoulder.wasPressedThisFrame;
            payload.ThirdAction |= gamepad.buttonNorth.wasPressedThisFrame || gamepad.rightShoulder.wasPressedThisFrame;
            payload.SprintAction |= gamepad.buttonEast.isPressed || gamepad.leftTrigger.isPressed;
            payload.JumpAction |= gamepad.buttonSouth.isPressed;
        }
    }
}
