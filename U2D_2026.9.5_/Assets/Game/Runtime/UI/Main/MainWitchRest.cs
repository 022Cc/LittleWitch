using LittleWitch.Game.Core;
using LittleWitch.Game.Manager.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace LittleWitch.Game.UI.Main
{
    // 原动画的 Body / Effects 曲线绑定 SpriteRenderer。它们只接收采样，画面由同一画布上的 Image 输出。
    [RequireComponent(typeof(Animator))]
    public sealed class MainWitchRest : MonoBehaviour
    {
        [SerializeField] SpriteRenderer body, effects;
        [SerializeField] Image portrait, sparks;
        [SerializeField] RectTransform shadow;

        static readonly int Rise = Animator.StringToHash("Base Layer.RestRise");
        static readonly int Loop = Animator.StringToHash("Base Layer.RestLoop");
        Animator animator;
        bool departing, recalled;
        double settledAt;

        void Awake() => animator = GetComponent<Animator>();

        void OnEnable()
        {
            departing = false;
            settledAt = -1;
        }

        // 主页在 Loading 前保持正常时速。只在切换姿势时 Play，避免菜单焦点或弹窗重置循环。
        internal float Present(bool rise)
        {
            if (rise != departing)
            {
                departing = rise;
                recalled = false;
                settledAt = -1;
                animator.Play(rise ? Rise : Loop, 0, 0);
                animator.Update(0);
            }

            portrait.sprite = body.sprite;
            sparks.sprite = effects.sprite;
            sparks.enabled = effects.sprite != null;
            var pose = animator.GetCurrentAnimatorStateInfo(0);
            float progress = pose.fullPathHash == Rise ? pose.normalizedTime : 0;
            if (rise && !recalled && progress * pose.length >= AudioService.HatTime)
            {
                recalled = true;
                CoreEntry.Audio?.Play(AudioCue.Hat);
            }
            // 帽檐开始离开木板后，才把接触阴影收至双脚下。
            float stand = Mathf.SmoothStep(0, 1, (progress - .55f) / .24f);
            shadow.anchoredPosition = new Vector2(Mathf.Lerp(-27, 0, stand), 2);
            shadow.sizeDelta = new Vector2(Mathf.Lerp(121, 67, stand), 15);

            if (progress < 1) return 0;
            // 即使上一帧很慢，仍先完整显示戴帽的末帧，再开始淡出。
            if (settledAt < 0) settledAt = Time.timeAsDouble;
            return Mathf.SmoothStep(0, 1, (float)(Time.timeAsDouble - settledAt - .12) / .25f);
        }
    }
}
