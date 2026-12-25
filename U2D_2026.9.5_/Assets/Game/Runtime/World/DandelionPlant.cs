using System;
using LittleWitch.Game.Entity.Player;
using UnityEngine;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Game.World
{
    [DisallowMultipleComponent]
    public sealed class DandelionPlant : MonoBehaviour
    {
        [Serializable]
        public struct Route
        {
            [Tooltip("相对母株底部的出发点，单位 H，向右和向上为正")] public Vector2 start;
            [Min(0), Tooltip("唤醒后延迟放出，秒")] public float delay;
            [Min(.72f), Tooltip("展开并飞到悬停点的时间，秒")] public float duration;
            [Tooltip("悬停伞面中心，相对母株底部，单位 H")] public Vector2 hover;
            [Min(0), Tooltip("踩上后的托升高度，单位 H")] public float lift;
            [Min(.2f), Tooltip("托升用时，秒")] public float liftTime;
        }

        [SerializeField] Animator animator;
        [SerializeField] DandelionSeed seed;
        [SerializeField, Min(0), Tooltip("玩家接近时唤醒，单位 H。0 表示直接播放")] float wakeRadius;
        [SerializeField, Tooltip("数组长度即飞种数量，时间均从同一次唤醒计算")] Route[] routes;
        static readonly int Bloom = Animator.StringToHash("Base Layer.Bloom");
        PlayerController player;
        float age, nextSearch;
        int last = -1;
        bool awake;
        bool[] sent;

        void Start()
        {
            animator.speed = 0;
            sent = new bool[routes.Length];
            Sample(0);
        }

        void FixedUpdate()
        {
            if (!awake)
            {
                if (wakeRadius > 0)
                {
                    if (!player && Time.time >= nextSearch)
                    {
                        player = FindFirstObjectByType<PlayerController>();
                        nextSearch = Time.time + .5f;
                    }
                    if (!player || Vector2.Distance(player.Position, transform.position) > wakeRadius * H) return;
                }
                awake = true;
            }
            age += Time.fixedDeltaTime;
            for (int i = 0; i < routes.Length; i++)
            {
                if (sent[i] || age + .0001f < routes[i].delay) continue;
                var instance = Instantiate(seed, transform, false);
                instance.name = "Seed" + (i + 1);
                instance.Launch(routes[i], i);
                sent[i] = true;
            }
            int f = Mathf.FloorToInt(age * 25 + .0001f);
            Sample(f < 145 ? f : Mathf.RoundToInt(13 - 13 * Mathf.Cos((f - 145) * Mathf.PI / 26)));
        }

        void Sample(int frame)
        {
            if (last == frame) return;
            last = frame;
            animator.Play(Bloom, 0, (frame + .25f) / 145);
            animator.Update(0);
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (routes == null) return;
            var matrix = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            foreach (var route in routes)
            {
                Vector3 a = route.start * H, b = route.hover * H, c = b + Vector3.up * (route.lift * H);
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(a, b);
                Gizmos.DrawWireSphere(a, .045f * H);
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(b, c);
                Gizmos.DrawWireCube(b, new Vector3(.9f, .045f, 0) * H);
                Gizmos.DrawWireCube(c, new Vector3(.9f, .045f, 0) * H);
            }
            Gizmos.matrix = matrix;
        }
#endif
    }
}
