using System;
using LittleWitch.Game.Entity.Boss.MushroomBoss;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Rock;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game.World
{
    // 正式地图由 WorldArea 持有。旧版短地图的 WorldController 沿用原字段名，保留序列化和生成工具兼容性。
    public abstract class WorldAreaData : MonoBehaviour
    {
        [SerializeField] internal GameObject pickup;
        [SerializeField] internal Transform[] enemies;
        [SerializeField] internal Rect[] bounds;
        // The queen's attacks, hit boxes and camera use the arena floor as (0,0).
        // The original eight-room scene keeps its original world coordinates.
        [SerializeField] internal Vector2 worldShift;
        [SerializeField] internal Rigidbody2D lift;
        [SerializeField] internal GameObject reward, hatch, waitingQueen;
        [SerializeField] internal MushroomBossBattle battle;
        [Header("F14 – C03")]
        [SerializeField] internal Rigidbody2D queenCar, pathCar;
        [SerializeField] GameObject folded, bridge, shortcut;
        [SerializeField] internal GameObject invitation;
        [SerializeField] Transform bridgeSwitch, shortcutSwitch;
        [SerializeField] internal Transform guard;
        internal (GameObject folded, GameObject bridge, GameObject shortcut, Transform bridgeSwitch, Transform shortcutSwitch)
            ForestGates => (folded, bridge, shortcut, bridgeSwitch, shortcutSwitch);
        [SerializeField] internal GameObject westChain, eastChain;
        [SerializeField] internal Transform prisonDoor;
        [SerializeField] internal Sprite blockSprite;
        [Header("C04 – C11")]
        [SerializeField] internal Rigidbody2D townCar;
        [SerializeField] internal GameObject rewardDoor, cityReward;
        [SerializeField] internal Transform rewardSwitch, eastGuard;
        [Header("Rock")]
        [SerializeField] GameObject rockSkill, rockReward, rockCover;
        [SerializeField] BoxCollider2D[] rockWalls;
        [SerializeField] RockEast rockEast;
        internal (GameObject skill, GameObject reward, GameObject cover, BoxCollider2D[] walls, RockEast east)
            RockObjects => (rockSkill, rockReward, rockCover, rockWalls, rockEast);
        [Header("F04 裂地或 D01 – D21 本区引用")]
        [SerializeField] internal DesertRoute desert;

        internal static WorldAreaData InScene(Scene scene)
        {
            WorldAreaData found = null;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var data in root.GetComponentsInChildren<WorldAreaData>(true))
            {
                if (found) throw new InvalidOperationException($"区域入口重复：{scene.path}");
                found = data;
            }
            return found ? found : throw new InvalidOperationException($"缺少区域入口：{scene.path}");
        }
    }
}
