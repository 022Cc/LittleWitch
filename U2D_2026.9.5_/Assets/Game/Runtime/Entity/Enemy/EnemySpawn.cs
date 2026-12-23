using UnityEngine;

namespace LittleWitch.Game.Entity.Enemy
{
    // 仅给替换的白盒靶位挂此组件，保留原 Transform、登记下标和原有射击目标。
    internal sealed class EnemySpawn : MonoBehaviour
    {
        [SerializeField] internal EnemyHedgehog prefab;
        EnemyHedgehog instance;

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
