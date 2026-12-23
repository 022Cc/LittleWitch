using UnityEngine.InputSystem;

namespace LittleWitch.Game.Manager.Input
{
    public readonly struct ButtonFrame
    {
        public readonly bool Pressed, Held, Released;

        internal ButtonFrame(InputAction action)
        {
            Pressed = action.WasPressedThisFrame();
            Held = action.IsPressed();
            Released = action.WasReleasedThisFrame();
        }
    }

    public static class InputActions
    {
        // 只读项目已有的 Witch 表，不启停动作，也不消费输入。
        public static bool TryRead(string name, out ButtonFrame frame)
        {
            frame = default;
            if (string.IsNullOrWhiteSpace(name)) return false;
            var asset = InputSystem.actions;
            if (asset == null) return false;
            var action = asset.FindActionMap("Witch")?.FindAction(name);
            if (action == null || !action.enabled) return false;
            frame = new ButtonFrame(action);
            return true;
        }
    }
}
