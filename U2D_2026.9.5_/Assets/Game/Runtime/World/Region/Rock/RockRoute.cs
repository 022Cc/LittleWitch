using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.World.Checkpoint;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld;

namespace LittleWitch.Game.World.Region.Rock
{
    // The scene keeps the original seven rooms first, then the east chain loop.
    internal sealed class RockRoute
    {
        public const int First = 28, Well = 30, Bottom = 31;
        public static readonly Vector2 Save = new(202.3f,12.78f);
        public static readonly Vector2 Skill = new(236.3f,25.8f);
        public static readonly Vector2 Prize = new(220.5f,24.8f);
        public static readonly (string id, string name, Vector2 start, Vector2 label)[] Rooms = {
            ("R01","休息点",Save,new(200.45f,6.86f)),
            ("R02","通往竖井",new(217.6f,12.78f),new(223.8f,7.35f)),
            ("R03","蹬墙竖井",new(233.2f,12.78f),new(235.56f,5.04f)),
            ("R20","学蹬墙跳",new(241.45f,24.75f),new(237,28.15f)),
            ("R19","可选奖励",new(223.5f,25.8f),new(220.5f,28.1f)),
            ("R18","回营地近路",new(211.3f,18.7f),new(203.5f,18.2f)),
            ("R17","下层通道",new(218,19.75f),new(217.5f,15.2f)),
            ("R04","右侧通道",new(246.2f,12.78f),new(252.8f,9.25f)),
            ("R05","右侧岔路",new(261.8f,12.78f),new(268,14.68f)),
            ("R06","右侧竖井",new(275,11.72f),new(281.6f,13.48f)),
            ("R07","可选奖励",new(285.1f,.55f),new(290,-3.3f)),
            ("R08","通往东链",new(272.4f,.55f),new(267.5f,-3.88f)),
            ("R09","可选奖励",new(263.95f,7.53f),new(266.6f,4.78f)),
            ("R10","东侧锁链",new(248.72f,-.50f),new(253,-5.68f)),
            ("R13","竖井上层",new(238.7f,1.55f),new(239.3f,-6.64f)),
            ("R14","通往水道",new(229.9f,-3.5f),new(222.2f,-7.62f)),
            ("R15","水道入口",new(205.6f,5.17f),new(205.7f,-7.03f)),
            ("R16","回城吊梯",new(230.5f,1.55f),new(222.75f,3.64f))
        };

        readonly CheckpointController checkpoint;
        readonly PlayerController player;
        readonly HUDController hud;
        readonly GameObject ability, reward, cover;
        readonly BoxCollider2D[] walls;
        readonly ModelPlayer abilities;
        readonly ModelWorld world;
        public bool Unlocked => abilities.WallJump;
        public bool Collected => world.Has(Flag.R19Reward);
        public GameObject Cover => cover;
        public BoxCollider2D[] Walls => walls;
        public RockEast East { get; }
        public Transform Target => Unlocked ? East?.Target : null;

        public RockRoute(CheckpointController checkpoint, PlayerController player, HUDController hud,
            GameObject ability, GameObject reward, GameObject cover, BoxCollider2D[] walls, RockEast east,
            ModelPlayer abilities, ModelWorld world)
        {
            this.checkpoint = checkpoint;
            this.abilities = abilities;
            this.world = world;
            this.player = player;
            this.hud = hud;
            this.ability = ability;
            this.reward = reward;
            this.cover = cover;
            this.walls = walls;
            East = east?.Built == true ? east : null;
            ApplyProgress();
        }

        public void ApplyProgress()
        {
            ShowWallJump(Unlocked);
            reward.SetActive(!Collected);
            East?.ApplyProgress(world);
            East?.ShowChain();
        }

        internal event System.Action ChainChanged;

        internal void ReleaseEast()
        {
            if (East == null || East.Open) return;
            world.Set(Flag.C03EastChain);
            East.ShowChain();
            ChainChanged?.Invoke();
        }

        public void LearnWallJump()
        {
            abilities.LearnWallJump();
            ShowWallJump(true);
        }

        void ShowWallJump(bool learned)
        {
            player.SetClimbWalls(learned ? walls : null);
            ability.SetActive(!learned);
            cover.SetActive(!learned);
        }

        public void Tick(int room, Vector2 p)
        {
            if (room == First && Mathf.Abs(p.x-Save.x)<.82f && p.y > 11.25f && checkpoint.Position != Save)
            {
                checkpoint.Set("R01", "Rest", Save, true);
                hud.Tell("已在 R01 存档    向右去竖井");
            }
            if (!Unlocked && room == Bottom && Mathf.Abs(p.x-Skill.x)<.60f && p.y > 24.5f)
            {
                LearnWallJump();
                checkpoint.Set("R20", "Skill", Skill, true);
                hud.Tell("学会抓墙和蹬墙跳    左右两面黄墙交替跳",2.3f);
            }
            if (room == Bottom+1 && !Collected && Mathf.Abs(p.x-Prize.x)<.62f && Mathf.Abs(p.y-Prize.y)<1.25f)
            {
                world.Set(Flag.R19Reward);
                reward.SetActive(false);
                hud.Tell("已拿到奖励    左边回 R18");
            }
            if (East?.TakeItem(room,p) == true)
                hud.Tell(room == RockEast.RightPrize ? "已拿到奖励    向左返回" : "已拿到奖励    下方回 R05");
        }

        public string Hint(int room, Vector2 p, bool pad)
        {
            string jump = pad ? "A" : "空格";
            if (player.OnWall) return $"按{jump}蹬离墙面    转向对面墙，贴住再跳";
            if (room >= RockEast.Passage) return East.Hint(room,p,pad,Unlocked);
            if (room == First && p.y > 13.25f) return "向上交替蹬墙回到营地";
            if (room == First && p.y < 10 && East != null)
                return p.x < 209 ? "上方去水道入口    下方是营地" : East.Open ? "沿吊梯上去可直达 R16" : "在 R10 松开东链后，吊梯才会放下";
            if (room == First && p.y < 9.5f) return "上面去 R15，右边去 R16    两处都还没搭建";
            switch (room)
            {
                case First:
                    if (East?.Open == true) return "往左经过 C09、C08，回 C03 查看水牢门";
                    return Unlocked ? "左边回枯水城    下方近路已打开" : "蓝色十字存档    向右去 R02";
                case 29: return "跳起接冲刺过缺口    掉下去也能从薄平台回来";
                case Well:
                    if (East != null && Unlocked && p.y < 15)
                        return p.y < 10 ? "继续蹬墙上 R13，往右去东链" : "上方经 R13 直达东链    右边经 R04 绕到另一侧";
                    if (p.y < 10f) return "上面通往 R13    试玩到这里，向下返回";
                    if (!Unlocked) return p.y < 15 ? "从两面黄墙之间落下，去井底学蹬墙跳" : "往右下走    下面是 R20";
                    return p.y > 15 ? "往左蹬墙回上层    右下去井底" : "左边回营地    上方和右侧通道待建";
                case Bottom:
                    if (!Unlocked) return "碰黄色方块，学抓墙和蹬墙跳";
                    return $"按住方向贴黄墙，按{jump}起跳    左边拿奖励，右边回竖井";
                case 32: return Unlocked ? "左边去 R18    右边蹬墙回 R20" : "右边要蹬墙跳    从左边回 R18，沿上层向右走";
                case 33: return Unlocked ? "从左边黄墙蹬回营地    右边去 R17" : "向右回 R17    从下方去 R19 拿奖励";
                default: return "左去 R18    沿右边的薄平台回到 R02";
            }
        }
    }
}
