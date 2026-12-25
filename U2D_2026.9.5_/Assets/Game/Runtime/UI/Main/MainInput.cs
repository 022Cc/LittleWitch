using LittleWitch.Game.Entity.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;

namespace LittleWitch.Game.UI.Main
{
    // 仅采样边沿。摇杆回中后才能再次移动，避免连续确认或焦点漂移。
    internal sealed class MainInput
    {
        Vector2 lastMouse = Mouse.current?.position.ReadValue() ?? default;
        readonly InputAction restart = InputSystem.actions?.FindAction("Witch/Restart");
        Gamepad startPad;
        double startTime;
        public PromptDevice Device { get; private set; }
        public int Move { get; private set; }
        public int Adjust { get; private set; }
        public bool Confirm { get; private set; }
        public bool Back { get; private set; }
        public bool Pause { get; private set; }
        public bool Click { get; private set; }
        public bool Drag { get; private set; }
        public bool Pointing { get; private set; }
        public Vector2 Cursor => lastMouse;

        public void Read(bool space, bool allowStart)
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            var mouse = Mouse.current;
            Move = Adjust = 0;
            Confirm = Back = Pause = false;
            if (pad != null)
            {
                if (pad.startButton.wasPressedThisFrame && allowStart)
                {
                    startPad = pad;
                    startTime = Time.unscaledTimeAsDouble;
                }
                // 优先采用动作表的实际长按结果，避免恰好跨过阈值时同时重生和暂停。
                if (!allowStart || startPad != pad || restart?.WasPerformedThisFrame() == true) startPad = null;
                if (pad.startButton.wasReleasedThisFrame && startPad == pad)
                {
                    Pause = Time.unscaledTimeAsDouble - startTime < .65;
                    startPad = null;
                }
                if (pad.dpad.up.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame) Move = -1;
                if (pad.dpad.down.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame) Move = 1;
                if (pad.dpad.left.wasPressedThisFrame || pad.leftStick.left.wasPressedThisFrame) Adjust = -1;
                if (pad.dpad.right.wasPressedThisFrame || pad.leftStick.right.wasPressedThisFrame) Adjust = 1;
                Confirm = pad.buttonSouth.wasPressedThisFrame;
                Back = pad.buttonEast.wasPressedThisFrame;
                if (Pause || Confirm || Back || Move != 0 || Adjust != 0)
                    Device = pad is DualShockGamepad ? PromptDevice.PlayStation : PromptDevice.Gamepad;
            }
            else startPad = null;

            if (kb != null)
            {
                if (kb.anyKey.wasPressedThisFrame) Device = PromptDevice.KeyboardMouse;
                Pause |= kb.escapeKey.wasPressedThisFrame;
                Confirm |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame ||
                    space && kb.spaceKey.wasPressedThisFrame;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Move = -1;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Move = 1;
                if (kb.tabKey.wasPressedThisFrame) Move = kb.shiftKey.isPressed ? -1 : 1;
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Adjust = -1;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Adjust = 1;
            }
            Click = mouse?.leftButton.wasPressedThisFrame == true;
            Drag = mouse?.leftButton.isPressed == true;
            var cursor = mouse?.position.ReadValue() ?? lastMouse;
            Pointing = Click || cursor != lastMouse;
            if (Pointing) Device = PromptDevice.KeyboardMouse;
            lastMouse = cursor;
        }
    }
}
