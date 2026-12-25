using System.Collections;
using LittleWitch.Game.Core;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.Manager.Audio;
using LittleWitch.Game.Manager.UI;
using LittleWitch.Game.UI.Main;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.Utilities;

namespace LittleWitch.Game.UI.Ability
{
    [RequireComponent(typeof(AbilityView))]
    public sealed class AbilityNotice : MonoBehaviour
    {
        UIManager owner;
        MainInput input;
        System.IDisposable buttonListener;
        AbilityView view;
        float openedAt, closingAt;
        bool captured, armed;
        PromptDevice device;
        float Age => Time.unscaledTime - openedAt;

        internal void Bind(AbilityNoticeConfig config, UIManager manager)
        {
            view = GetComponent<AbilityView>();
            input = new MainInput();
            device = FindFirstObjectByType<PlayerController>()?.Input?.Device ?? PromptDevice.KeyboardMouse;
            view.Bind(config, device);
            owner = manager;
            closingAt = -1;
            openedAt = Time.unscaledTime;
        }

        void OnEnable()
        {
            if (owner == null) return;
            armed = false;
            buttonListener = InputSystem.onAnyButtonPress.Call(button =>
            {
                if (button.device is Gamepad pad)
                    device = pad is DualShockGamepad ? PromptDevice.PlayStation : PromptDevice.Gamepad;
            });
            input.Read(true, false);
            if (!captured) StartCoroutine(CaptureScene());
        }

        IEnumerator CaptureScene()
        {
            // 此帧 HUD 已隐藏，Canvas 内容仍透明，现场不会截入弹窗自身。
            yield return new WaitForEndOfFrame();
            captured = true;
            view.Capture();
        }

        void Update()
        {
            if (owner == null) return;
            if (closingAt >= 0 && Age - closingAt >= .18f)
            {
                owner.Back();
                return;
            }
            if (closingAt < 0) ReadInput();
            float opacity = closingAt < 0 ? 1 : 1 - Mathf.SmoothStep(0, 1, (Age - closingAt) / .18f);
            view.Animate(Age, opacity, device, armed && view.Hit(input.Cursor));
        }

        void ReadInput()
        {
            input.Read(true, false);
            if (input.Pointing || Keyboard.current?.anyKey.wasPressedThisFrame == true)
                device = PromptDevice.KeyboardMouse;
            else if (input.Confirm || input.Move != 0 || input.Adjust != 0 || input.Back)
                device = input.Device;

            // 入场结束且拾取时按住的确认键松开后，才接收下一次按下。
            if (!armed)
            {
                var kb = Keyboard.current;
                armed = Age >= .65f && kb?.enterKey.isPressed != true && kb?.numpadEnterKey.isPressed != true
                    && kb?.spaceKey.isPressed != true && Gamepad.current?.buttonSouth.isPressed != true
                    && Mouse.current?.leftButton.isPressed != true;
                return;
            }
            if (input.Confirm || input.Click && view.Hit(input.Cursor))
            {
                closingAt = Age;
                CoreEntry.Audio?.Play(AudioCue.Confirm);
            }
        }

        void OnDisable()
        {
            buttonListener?.Dispose();
            owner?.Hidden(gameObject);
        }

        void OnDestroy() => owner?.Destroyed(gameObject);
    }
}
