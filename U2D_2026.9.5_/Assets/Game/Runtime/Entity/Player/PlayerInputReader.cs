using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.LowLevel;

namespace LittleWitch.Game.Entity.Player
{
    internal enum PromptDevice { KeyboardMouse, Gamepad, PlayStation }

    // Project-wide actions are enabled by Unity. Each scene owns only its subscriptions.
    internal sealed class PlayerInputReader : IDisposable
    {
        private readonly InputActionMap map;
        private readonly InputAction left, right, up, down, jump, attack, dodge, guard, cast, cycle, restart, hints, debug;
        private readonly Dictionary<InputControl, long> directions = new();
        private long eventOrder;
        private int directionBeforeEvent;
        private Gamepad activePad;

        public int Move { get; private set; }
        int moveFrame = -1;
        internal bool WantsMove => Move != 0 || moveFrame == UnityEngine.Time.frameCount;
        public bool JumpPressed => jump.WasPressedThisFrame();
        public bool JumpHeld => jump.IsPressed();
        public bool JumpReleased => jump.WasReleasedThisFrame();
        public bool AttackPressed => attack.WasPressedThisFrame();
        public bool AttackHeld => attack.IsPressed();
        public bool DodgePressed => dodge.WasPressedThisFrame();
        public bool GuardHeld => guard.IsPressed();
        public bool UpPressed => up.WasPressedThisFrame();
        public bool DownPressed => down.WasPressedThisFrame();
        // 乘梯保留摇杆 0.6 阈值与按住走入的习惯。松开前的短按仍可送至下个物理步。
        internal bool RideUp => up.ReadValue<float>() > .6f || (UpPressed && !up.IsPressed());
        public bool Down => down.IsPressed() || down.WasPressedThisFrame();
        public int LookY => (up.IsPressed() ? 1 : 0) - (down.IsPressed() ? 1 : 0);
        public bool CastPressed => cast.WasPressedThisFrame();
        public bool CastHeld => cast.IsPressed();
        public bool CyclePressed => cycle.WasPressedThisFrame();
        public bool RestartPressed => restart.WasPerformedThisFrame();
        public bool HintsPressed => hints.WasPressedThisFrame();
        public bool DebugPressed => debug.WasPressedThisFrame();
        public PromptDevice Device => activePad == null ? PromptDevice.KeyboardMouse :
            activePad is DualShockGamepad ? PromptDevice.PlayStation : PromptDevice.Gamepad;

        // 保留手柄面键的旧绑定。主线提示优先显示扳机，避免把下砸当成独立按键。
        public string CastHint => HintsFor(Device).Cast;
        public string CycleHint => HintsFor(Device).Cycle;
        public string SlamHint => HintsFor(Device).Slam;
        public string AttackHint => HintsFor(Device).Attack;

        internal static (string Cast, string Cycle, string Slam, string Attack) HintsFor(PromptDevice device) => device switch
        {
            PromptDevice.PlayStation => ("R2", "L2", "↓ + □", "□"),
            PromptDevice.Gamepad => ("RT", "LT", "↓ + X", "X"),
            _ => ("E", "Q", "↓ + J", "J")
        };

        public PlayerInputReader()
        {
            map = InputSystem.actions.FindActionMap("Witch", true);
            left = map["Left"];
            right = map["Right"];
            up = map["Up"];
            down = map["Down"];
            jump = map["Jump"];
            attack = map["Attack"];
            dodge = map["Dodge"];
            guard = map["Guard"];
            cast = map["Cast"];
            cycle = map["CycleSpell"];
            restart = map["Restart"];
            hints = map["Hints"];
            debug = map["Debug"];
            activePad = Gamepad.current;
            InputSystem.onEvent += BeginEvent;
            InputSystem.onDeviceChange += DeviceChanged;
            map.actionTriggered += ActionChanged;
            foreach (var action in new[] { left, right })
                foreach (var control in action.controls)
                    if (control is InputControl<float> axis)
                        SetDirection(control, action == left, axis.ReadValue());
        }

        public void Dispose()
        {
            InputSystem.onEvent -= BeginEvent;
            InputSystem.onDeviceChange -= DeviceChanged;
            map.actionTriggered -= ActionChanged;
        }

        // Separate events can share a timestamp. Opposite presses in one packet are a tie.
        private void BeginEvent(InputEventPtr inputEvent, InputDevice device)
        {
            directionBeforeEvent = Move;
            eventOrder++;
        }

        private void ActionChanged(InputAction.CallbackContext context)
        {
            if (context.action == left || context.action == right)
            {
                if (context.performed)
                    SetDirection(context.control, context.action == left, context.ReadValue<float>());
                return;
            }

            if (context.performed || (context.started && context.action == restart))
                activePad = context.control.device as Gamepad;
        }

        private void SetDirection(InputControl control, bool isLeft, float value)
        {
            // Stick halves already have the Input System axis dead zone. Use separate
            // engage/release thresholds to prevent jitter from stealing a held direction.
            if (value >= 0.35f)
            {
                if (directions.ContainsKey(control))
                    return;
                directions.Add(control, isLeft ? -(eventOrder + 1) : eventOrder + 1);
                // 同一渲染帧内按下又松开也能触发起身，沿用摇杆去抖阈值。
                moveFrame = UnityEngine.Time.frameCount;
                activePad = control.device as Gamepad;
            }
            else if (value > 0.25f || !directions.Remove(control))
                return;

            ResolveDirection();
        }

        private void ResolveDirection()
        {
            long newestLeft = 0, newestRight = 0;
            foreach (long order in directions.Values)
            {
                newestLeft = Math.Max(newestLeft, -order);
                newestRight = Math.Max(newestRight, order);
            }
            Move = newestLeft == newestRight
                ? (newestLeft == 0 ? 0 : directionBeforeEvent)
                : newestLeft > newestRight ? -1 : 1;
        }

        private void DeviceChanged(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected ||
                change == InputDeviceChange.Disabled || change == InputDeviceChange.SoftReset ||
                change == InputDeviceChange.HardReset)
            {
                foreach (var control in device.allControls)
                    directions.Remove(control);
                ResolveDirection();
                if (device == activePad && change != InputDeviceChange.SoftReset && change != InputDeviceChange.HardReset)
                    activePad = null;
            }
            else if (device is Gamepad pad && (change == InputDeviceChange.Added ||
                     change == InputDeviceChange.Reconnected || change == InputDeviceChange.Enabled))
                activePad = pad;
        }
    }
}
