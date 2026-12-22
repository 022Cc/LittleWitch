using UnityEngine;
using LittleWitch.Game.Model;
using static LittleWitch.Game.Model.ModelWorld;
using static SpellPractice.ForestRooms;
using static SpellPractice.ForestOverlay;
using System;

namespace SpellPractice
{
    internal sealed class ForestBranches
    {
        readonly ForestRooms rooms;
        readonly ForestHud hud;
        readonly SpellPracticePlayer player;
        readonly Rigidbody2D body;
        readonly GameObject rewardDoor, cityReward;
        readonly Transform rewardSwitch, eastGuard;
        int Room => rooms.Room;
        bool guide => hud.Guide;
        readonly ModelWorld world;
        bool DoorClosed => !world.Has(Flag.C06Door);
        bool RewardAvailable => !world.Has(Flag.C06Reward);
        public Transform RewardTarget => DoorClosed ? rewardSwitch : null;

        public ForestBranches(ForestRooms rooms, ForestHud hud, SpellPracticePlayer player,
            GameObject rewardDoor, GameObject cityReward, Transform rewardSwitch, Transform eastGuard, ModelWorld world)
        {
            this.rooms = rooms;
            this.world = world;
            this.hud = hud;
            this.player = player;
            body = player.GetComponent<Rigidbody2D>();
            this.rewardDoor = rewardDoor;
            this.cityReward = cityReward;
            this.rewardSwitch = rewardSwitch;
            this.eastGuard = eastGuard;
        }

        public void ApplyProgress()
        {
            ShowDoor(!DoorClosed);
            cityReward.SetActive(RewardAvailable);
        }

        public void SetRewardDoor(bool open)
        {
            world.Set(Flag.C06Door, open);
            ShowDoor(open);
        }

        void ShowDoor(bool open)
        {
            rewardDoor.SetActive(!open);
            rewardSwitch.GetComponent<SpriteRenderer>().color = open ? Accent : Gold;
        }

        public void UpdateBranches(Vector2 p)
        {
            if (Room == 22 && !DoorClosed && RewardAvailable &&
                Mathf.Abs(p.x - 121.54f) < .57f && Mathf.Abs(p.y - 31.86f) < .93f)
            {
                world.Set(Flag.C06Reward);
                cityReward.SetActive(false);
                hud.Tell("已拿到奖励    从右边的薄平台回 C04", 2.4f);
            }
        }

        public void BranchView(Vector2 p, float half, ref float x, ref float y)
        {
            // Keep the unfinished ends off screen, but leave room to see the landing behind the player.
            float edge = Mathf.Min(half, 5.6f);
            if (Room == 23) x = Mathf.Clamp(x, 146f + edge, 166f - edge);
            if (Room == 27) x = Mathf.Max(x, 181.8f + edge);
            if (Room == 21)
            {
                if (rooms.Desert == null) x = Mathf.Max(x, 113.4f + edge);
                if (p.y > 24.62f) y = 25.57f;
                else if (p.x > 117 && p.x < 125)
                {
                    x = Mathf.MoveTowards(p.x, 120.94f, Mathf.Max(0, half - 1.25f));
                    y = 24.55f;
                }
            }
            if (Room == 22 && p.x <= 130.3f && DoorClosed)
                x = Mathf.MoveTowards(p.x, 126.65f, Mathf.Max(0, half - 1.3f));
            if (Room == 22) x = Mathf.Clamp(x, 119.6f + edge, 135.65f - edge);
            if (Room == 24 && eastGuard.gameObject.activeSelf && player.Facing > 0 && p.x < 170)
                x = p.x + 1.95f;
            if ((Room == 20 && p.x < 135) || (Room == 23 && p.x > 158) ||
                (Room == 22 && p.x > 131) || (Room == 27 && p.x > 188))
                y = p.y + (body.velocity.y < -.1f ? .48f : -.58f);
        }

        public string BranchHint(Vector2 p)
        {
            switch (Room)
            {
                case 20: return p.y > 24.6f ? "下方可以拿奖励    沿薄平台跳回上面" : "往左跳过缺口去沙漠    从缺口下去拿奖励";
                case 21:
                    if (p.x < 115.4f) return rooms.Desert != null ? "向左进沙漠，在 D01 存档" : "已到 D01 沙漠入口    试玩到这里，往右回城";
                    return p.y > 24.6f ? "往右跳上两块薄平台    再试一次" : "在黄色标记附近起跳    跳到最高时冲刺";
                case 22:
                    if (DoorClosed) return "站到黄色标记处    用队友远射左上方的开关";
                    return RewardAvailable ? "门已打开    往左拿奖励" : "向右跳上薄平台    回到 C04";
                case 23:
                    if (p.y > 29.2f) return "右边去 C13 需要二段跳    向左跳回魔王屋门前";
                    return "救出四位魔女才能进魔王屋    沿右上方薄平台回 C03";
                case 24: return eastGuard.gameObject.activeSelf ? "向右射击小怪    也能走上面的薄平台" : "向右上去岩石圈入口";
                case 25:
                    if (p.x > 196.5f && rooms.Rock == null) return "已到 R01 岩石圈入口    试玩到这里，往左回城";
                    if (p.x > 189.7f) return "向右去岩石圈    上方去 C18 需要二段跳";
                    return "直走去岩石圈    站在蓝色平台中间按下去 C11";
                case 26: return "向下到 C11    向上回 C09";
                case 27:
                    if (p.x < 185.7f) return "左边去 C13 需要二段跳    向右跳回平台";
                    if (p.y < 30.1f) return "站在蓝色平台上按 W 返回 C09    向右下看升降机";
                    return "去熔岩裂谷的升降机要从 L05 启动    向左上返回";
                default: return "";
            }
        }

        static readonly Vector2[] RewardWayBack = {
            new(131.31f,30.8f), new(132.17f,29.74f), new(133.82f,28.68f), new(132.61f,27.62f),
            new(133.86f,26.56f), new(132.75f,25.5f), new(135.04f,24.44f)
        };
        static readonly Vector2[] DoorWayBack = {
            new(157.58f,27.62f), new(158.60f,26.56f), new(159.92f,25.50f), new(158.79f,24.44f),
            new(159.88f,23.38f), new(158.84f,22.32f), new(157.44f,21.26f)
        };

        public void BranchLabels(Action<float, float, string, Color> label)
        {
            switch (Room)
            {
                case 20:
                    label(131.2f, 23.05f, "← C05  沙漠", Accent);
                    if (!guide) label(133.24f, 25.1f, "↓ C06  奖励", Gold);
                    break;
                case 21:
                    label(114.63f, 22.87f, "← D01  沙漠", Accent);
                    if (guide) label(120.94f, 22f, "冲刺  4.68 H", Gold);
                    break;
                case 22:
                    if (RewardAvailable) label(121.52f, 30.28f, "奖励", Gold);
                    if (guide && DoorClosed) label(127.3f, 29.07f, "远射  4.52 H", Gold);
                    break;
                case 23:
                    label(153.85f, 27.01f, "↓ M01  魔王屋", Gold);
                    label(164.62f, 30.14f, "二段跳  C13 →", Gold);
                    break;
                case 24:
                    if (guide && eastGuard.gameObject.activeSelf) label(170.2f, 12.34f, "远射  4.5 H", Gold);
                    break;
                case 25:
                    label(187.05f, 11.06f, "↓ C10  去 C11", Accent);
                    label(191.28f, 9.95f, "↑ C18  二段跳", Gold);
                    label(197.18f, 11.22f, "R01  岩石圈 →", Accent);
                    break;
                case 27:
                    label(ForestCityLift.TownCarX, 28.15f, "↑ 回 C09", Accent);
                    label(183.12f, 30.14f, "← C13  二段跳", Gold);
                    label(195.17f, 31f, "↓ L05  未启动", Gold);
                    break;
            }
            if (!guide) return;
            var p = rooms.MapPosition;
            Vector2[] steps = Room == 20 || Room == 22 ? RewardWayBack :
                Room == 23 || (Room == 19 && p.y > 20) ? DoorWayBack : null;
            if (steps == null) return;
            for (int i = 0; i < steps.Length; i++)
                label(steps[i].x, steps[i].y - .32f, (i + 1).ToString(), Accent);
        }
    }
}
