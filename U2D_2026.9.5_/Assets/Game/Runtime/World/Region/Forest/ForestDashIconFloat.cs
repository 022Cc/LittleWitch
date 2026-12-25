using UnityEngine;

namespace LittleWitch.Game.World.Region.Forest
{
    // 只移动图标子节点，拾取判定和存档点仍使用父节点的位置。
    public sealed class ForestDashIconFloat : MonoBehaviour
    {
        const float Amplitude = 0.04f;
        const float Period = 2.4f;
        Vector3 origin;

        void Awake() => origin = transform.localPosition;

        void LateUpdate()
        {
            float offset = Amplitude * Mathf.Sin(Time.time * (2f * Mathf.PI / Period));
            transform.localPosition = origin + Vector3.up * offset;
        }
    }
}
