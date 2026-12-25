using System.Collections.Generic;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Room;
using UnityEngine;
using UnityEngine.Events;

namespace LittleWitch.Game.Entity.Interaction
{
    [DisallowMultipleComponent, AddComponentMenu("Little Witch/Interaction Target")]
    public class InteractionTarget : MonoBehaviour
    {
        [Tooltip("用玩家脚底判定范围，建议使用独立的 Trigger。中心决定距离和所在房间。")]
        [SerializeField] Collider2D range;
        [Tooltip("锚点在镜头内时才显示顶部提示。留空时使用范围顶部。")]
        [SerializeField] Transform anchor;
        [SerializeField] string actionText = "互动";
        [SerializeField] InteractionKey key;
        [SerializeField] bool available = true;
        [SerializeField] UnityEvent onInteract = new();

        static readonly List<InteractionTarget> active = new();
        void Reset() => range = GetComponent<Collider2D>();
        protected virtual void OnEnable() => active.Add(this);
        protected virtual void OnDisable() => active.Remove(this);

        public void SetAvailable(bool value) => available = value;
        protected virtual bool CanInteract(PlayerController player) => true;
        internal void Execute() => onInteract.Invoke();

        // 只遍历已启用的目标。预加载区域在正式 Attach 前、Detach 后都不参与。
        internal static void Collect(InteractionController choices, WorldController world,
            RoomTracker rooms, PlayerController player)
        {
            foreach (var target in active)
            {
                if (!target || !target.available || !target.isActiveAndEnabled ||
                    !world.Owns(target.gameObject.scene) || string.IsNullOrWhiteSpace(target.actionText)) continue;
                var area = target.range;
                if (!area || !area.isActiveAndEnabled || !area.OverlapPoint(rooms.PlayerFeet)) continue;
                var bounds = area.bounds;
                int room = rooms.RoomAt(rooms.ToMap(bounds.center));
                if (room != rooms.Room || !target.CanInteract(player)) continue;
                Vector2 above = target.anchor ? (Vector2)target.anchor.position :
                    new Vector2(bounds.center.x, bounds.max.y);
                choices.Offer(new InteractionOption(target, room, bounds.center, above, target.actionText, target.key));
            }
        }
    }
}
