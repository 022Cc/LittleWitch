using UnityEngine;

namespace LittleWitch.Game.Entity.Enemy
{
    // 原白盒靶位保留序号。新增怪物挂在对应房间下，跟随区域一起卸载。
    internal sealed class EnemySpawn : MonoBehaviour
    {
        [SerializeField] internal EnemyHedgehog prefab;
        EnemyHedgehog instance;

        internal static EnemySnail Snail(GameObject room, Vector2 feet)
        {
            var snail = room.GetComponentInChildren<EnemySnail>(true);
            if (!snail)
            {
                var asset = Resources.Load<GameObject>("Enemies/Snail");
                snail = Instantiate(asset, room.transform, false).GetComponent<EnemySnail>();
                snail.name = "Snail";
            }
            snail.transform.position = feet;
            return snail;
        }

        internal static EnemyFirefly Firefly(GameObject room)
        {
            var fly = room.GetComponentInChildren<EnemyFirefly>(true);
            if (fly) return fly;
            var asset = Resources.Load<GameObject>("Enemies/Firefly");
            fly = Instantiate(asset, room.transform, false).GetComponent<EnemyFirefly>();
            fly.name = "Firefly";
            return fly;
        }

        internal EnemyHedgehog Create()
        {
            if (instance) return instance;
            foreach (var sprite in GetComponentsInChildren<SpriteRenderer>()) sprite.enabled = false;
            instance = Instantiate(prefab, transform, false);
            var size = transform.lossyScale;
            instance.transform.localScale = new Vector3(1 / size.x, 1 / size.y, 1);
            return instance;
        }
    }
}
