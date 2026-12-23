using LittleWitch.Game.Data.Model;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld;

namespace LittleWitch.Game.World.Region.Rock
{
    // Scene references for the east chain and the two paths it opens.
    [System.Serializable]
    internal sealed class RockEast
    {
        public const int Passage = 35, Fork = 36, Shaft = 37, RightPrize = 38, Approach = 39,
            UpperPrize = 40, Chain = 41, AboveWell = 42, WaterPath = 43, North = 44, Ladder = 45;
        public static readonly Vector2 Junction = new(239.45f,12.78f);
        public static readonly Vector2 Switch = new(253,-1.65f);
        public static readonly Vector2 RightItem = new(294.35f,-.5f), UpperItem = new(263.1f,7.53f);

        [SerializeField] GameObject latch, hanging, released, ladderGate, waterGate, steps;
        [SerializeField] GameObject rightReward, upperReward;

        public bool Built => latch != null;
        ModelWorld world;
        public bool Open => world.Has(Flag.C03EastChain);
        public Transform Target => Open ? null : latch.transform;
        public bool RightAvailable => !world.Has(Flag.R07Reward);
        public bool UpperAvailable => !world.Has(Flag.R09Reward);
        public bool IsGate(GameObject obj) => obj == ladderGate || obj == waterGate;
        internal bool IsStep(Transform t) => steps && t.IsChildOf(steps.transform);

        public void ShowChain()
        {
            bool open = Open;
            latch.SetActive(!open);
            hanging.SetActive(!open);
            released.SetActive(open);
            ladderGate.SetActive(!open);
            waterGate.SetActive(!open);
            steps.SetActive(open);
        }

        internal void Unbind() => world = null;

        public void ApplyProgress(ModelWorld world)
        {
            this.world = world;
            rightReward.SetActive(RightAvailable);
            upperReward.SetActive(UpperAvailable);
        }

        public bool TakeItem(int room, Vector2 p)
        {
            if (room != RightPrize && room != UpperPrize) return false;
            bool right = room == RightPrize;
            var item = right ? rightReward : upperReward;
            Vector2 d = p - (right ? RightItem : UpperItem);
            if (!(right ? RightAvailable : UpperAvailable) || Mathf.Abs(d.x) > .62f || Mathf.Abs(d.y) > 1.25f) return false;
            world.Set(right ? Flag.R07Reward : Flag.R09Reward);
            item.SetActive(false);
            return true;
        }

        public string Hint(int room, Vector2 p, bool pad, bool learned)
        {
            switch (room)
            {
                case Passage: return "左边回 R03    翻过石台，向右去 R05";
                case Fork: return UpperAvailable ? "向上跳到 R09 拿奖励    右边是 R06 竖井" : "向左回 R04    向右去 R06 竖井";
                case Shaft:
                    if (!learned) return "这里需要蹬墙跳    往左回 R03，下井到 R20 学习";
                    if (p.y > 7) return "先跳上薄平台，再蹬墙向上    到半路向右换到第二段井";
                    if (p.y > 1) return "沿右边黄墙继续向上";
                    return RightAvailable ? "向左去东链    右边有奖励" : "往左跳过井口，去 R08";
                case RightPrize: return RightAvailable ? "跳过两处缺口，右边高台上有奖励" : "沿左边回到井口，直走去 R08";
                case Approach: return "跨过缺口要跳起接冲刺    失足后可以从两侧跳回来";
                case UpperPrize: return UpperAvailable ? "奖励在左边    从中间的缺口回 R05" : "从中间的缺口落回 R05";
                case Chain:
                    if (Open) return "东链已松开    向左穿过 R13，走下层吊梯回营地";
                    string key = pad ? "RT" : "E";
                    return p.x < 250 || p.x > 256 ? $"站上黄线，面朝锁扣点按 {key} 远射" :
                        $"长按 {key} 瞄准上方金色锁扣，松开发射";
                case AboveWell: return Open ? "左下走 R16 回营地    左上走 R14 去水道入口" :
                    "往右去 R10 松开东链    下方回到 R03";
                case WaterPath: return Open ? "向左去水道入口    向右回 R13" : "左侧门还没开    向右去 R10 松开东链";
                case North: return !Open && p.x > 206 && p.y < -2 ? "右边的门要在 R10 松开东链后才能通过" :
                    p.y < -1 ? "上方去 A10 需要开启北闸    下方回营地" :
                    "沿平台往上跳去水道入口    下面是 R01 营地";
                case Ladder: return Open ? "从吊梯左边落下回营地    右边的横档可以跳上来" : "吊梯还没放下    向右去 R10 松开东链";
                default: return "";
            }
        }
    }
}
