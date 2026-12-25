using LittleWitch.Game.Entity.Interaction;
using LittleWitch.Game.Entity.Player;
using UnityEngine;
using UnityEngine.UI;

namespace LittleWitch.Game.UI.Ability
{
    public sealed class AbilityView : MonoBehaviour
    {
        [SerializeField] RawImage backdrop;
        [SerializeField] Shader nightBlur;
        [SerializeField] CanvasGroup emblem, copy, confirm;
        [SerializeField] RectTransform orbit, keycap;
        [SerializeField] Image icon;
        [SerializeField] Text title, prefix, key, instruction, description, confirmText;
        [SerializeField] CanvasGroup stars;
        [SerializeField] Color hoverColor = Color.white;

        static readonly Rect Crop = new(.79f * (1 - 1 / 1.3f), .03f * (1 - 1 / 1.3f), 1 / 1.3f, 1 / 1.3f);
        AbilityNoticeConfig config;
        PromptDevice device;
        Color confirmColor;
        RectTransform words;
        Vector2 restingPosition;
        RenderTexture background;

        internal bool Ready => backdrop && nightBlur && emblem && copy && confirm && orbit && keycap &&
            icon && title && title.font && prefix && key && instruction && description && confirmText &&
            confirmText.font && stars;

        internal void Bind(AbilityNoticeConfig data, PromptDevice current)
        {
            config = data;
            icon.sprite = data.icon;
            icon.enabled = data.icon;
            title.text = InteractionView.SpaceAction(data.abilityName);
            instruction.text = data.instruction;
            description.text = data.description;
            prefix.text = data.keyPrefix;
            SetDevice(current);
            confirmColor = confirmText.color;
            words = (RectTransform)copy.transform;
            restingPosition = words.anchoredPosition;
            Animate(0, 1, current, false);
        }

        void SetDevice(PromptDevice current)
        {
            device = current;
            key.text = config.Key(current);
            bool showKey = !string.IsNullOrEmpty(key.text);
            prefix.gameObject.SetActive(showKey && !string.IsNullOrEmpty(prefix.text));
            keycap.gameObject.SetActive(showKey);
            instruction.gameObject.SetActive(!string.IsNullOrEmpty(instruction.text));
        }

        internal bool Hit(Vector2 cursor) =>
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)confirm.transform, cursor);

        internal void Capture()
        {
            int w = Screen.width, h = Screen.height;
            if (!nightBlur || !nightBlur.isSupported || w < 1 || h < 1) return;
            var blur = new Material(nightBlur);
            var previous = RenderTexture.active;
            var full = RenderTexture.GetTemporary(w, h);
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(full);
                blur.SetVector("_Crop", new Vector4(Crop.x, Crop.y, Crop.width, Crop.height));
                background = RenderTexture.GetTemporary(Mathf.Max(1, w / 3), Mathf.Max(1, h / 3));
                background.filterMode = FilterMode.Bilinear;
                Graphics.Blit(full, background, blur);
                backdrop.texture = background;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(full);
                Destroy(blur);
            }
        }

        void OnDestroy()
        {
            if (background) RenderTexture.ReleaseTemporary(background);
        }

        internal void Animate(float age, float opacity, PromptDevice current, bool hover)
        {
            if (current != device) SetDevice(current);
            // 在原位虚化后再推近，防止角色重影。
            float zoom = Mathf.SmoothStep(0,1,(age-.2f)/.48f) * Mathf.SmoothStep(0,1,(opacity-.4f)/.6f);
            backdrop.color = background
                ? new Color(1,1,1,Mathf.SmoothStep(0,1,age/.2f) * Mathf.Clamp01(opacity/.4f))
                : new Color(.05f,.07f,.16f,.82f * Mathf.SmoothStep(0,1,age/.38f) * opacity);
            backdrop.uvRect = new Rect(Crop.x*zoom, Crop.y*zoom,
                Mathf.Lerp(1,Crop.width,zoom), Mathf.Lerp(1,Crop.height,zoom));

            emblem.alpha = opacity * Mathf.SmoothStep(0,1,age/.42f);
            emblem.transform.localScale = Vector3.one * (1 - .2f * Mathf.Pow(1 - Mathf.Clamp01(age/.64f), 3));
            orbit.localRotation = Quaternion.Euler(0,0,-age * 3.6f);
            float rise = Mathf.SmoothStep(0,1,(age-.23f)/.46f);
            copy.alpha = opacity * rise;
            words.anchoredPosition = restingPosition + Vector2.down * (12 * (1 - rise));
            confirm.alpha = opacity * Mathf.SmoothStep(0,1,(age-.56f)/.42f);
            confirmText.color = hover ? hoverColor : confirmColor;
            stars.alpha = .8f + .2f * Mathf.Cos(age*3);
        }
    }
}
