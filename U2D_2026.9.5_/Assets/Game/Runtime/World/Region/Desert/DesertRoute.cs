using LittleWitch.Game.Core;
using LittleWitch.Game.Manager.Audio;
using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.World.Checkpoint;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld;
using static LittleWitch.Game.UI.UIOverlay;

namespace LittleWitch.Game.World.Region.Desert
{
    [System.Serializable]
    internal sealed class DesertRoute : ISlamSurface
    {
        public const int First = 46, Passage = 47, Fork = 48, Bridge = 49, Approach = 50, Well = 51, Bottom = 52;
        public static readonly Vector2 Save = new(110.92f,24.44f), Skill = new(27.57f,54.8f);
        public static readonly (string id,string name,Vector2 start,Vector2 label)[] Rooms = {
            ("D01","休息点",Save,new(112.1f,28.6f)),
            ("D02","入口通道",new(100.2f,30.8f),new(89.7f,34.78f)),
            ("D03","岔路",new(74.1f,30.8f),new(66.05f,31.24f)),
            ("D04","森林近路",new(54.21f,39.05f),new(49.3f,41.65f)),
            ("D05","通往井口",new(40.45f,39.05f),new(24.94f,33.2f)),
            ("D08","井口",new(27.95f,46.4f),new(30.9f,48.71f)),
            ("D21","学下砸",new(25.74f,54.8f),new(24.93f,56.8f))
        };

        [SerializeField] GameObject lid, latch, ladder, aim, skill, returnSteps, exitCover, supportMark;
        [SerializeField] BoxCollider2D bridgeFloor, support, bottomPlate, sidePlate;
        [SerializeField] GameObject[] bridgeMarks;
        // World 持有玩法状态。两侧序列化数据只在对应区域驻留时借用。
        DesertRoute forestSide, desertSide;
        ModelPlayer abilities;
        ModelWorld world;
        HUDController hud;
        CheckpointController checkpoint;

        public bool Built => lid != null;
        internal bool HasBridge => bridgeFloor && bridgeMarks?.Length == 5;
        internal bool Complete => latch && ladder && aim && skill && returnSteps && exitCover && supportMark &&
            support && bottomPlate && sidePlate;
        public bool Learned => abilities.Slam;
        public bool WellOpen => world.Has(Flag.D08Ladder);
        public bool Shortcut => world.Has(Flag.D04Shortcut);
        public bool BottomOpen => world.Has(Flag.D21Bottom);
        public bool SideOpen => world.Has(Flag.D21Side);
        public Transform Target => WellOpen || desertSide == null ? null : desertSide.latch.transform;

        public void Bind(ModelPlayer player, ModelWorld progress, HUDController messages, CheckpointController point)
        {
            abilities = player;
            world = progress;
            hud = messages;
            checkpoint = point;
            ApplyProgress();
        }

        internal void Attach(bool isDesert, DesertRoute data)
        {
            if (isDesert) desertSide = data;
            else forestSide = data;
            ApplyProgress();
        }

        public void ApplyProgress()
        {
            if (forestSide != null)
            {
                forestSide.bridgeFloor.gameObject.SetActive(!Shortcut);
                foreach (var mark in forestSide.bridgeMarks) mark.SetActive(!Shortcut);
            }
            var d = desertSide;
            if (d == null) return;
            d.lid.SetActive(!WellOpen);
            d.latch.SetActive(!WellOpen);
            d.aim.SetActive(!WellOpen);
            d.ladder.SetActive(WellOpen);
            d.skill.SetActive(!Learned);
            d.supportMark.SetActive(!Shortcut);
            d.exitCover.SetActive(!Shortcut);
            d.returnSteps.SetActive(Shortcut);
            d.bottomPlate.gameObject.SetActive(!BottomOpen);
            d.sidePlate.gameObject.SetActive(!SideOpen);
        }

        public void OpenWell()
        {
            world.Set(Flag.D08Ladder);
            ApplyProgress();
            hud.Tell("井盖已打开    从梯子右侧落到 D21",1.8f);
        }

        public void Tick(int room, Vector2 p)
        {
            if (room != Bottom || Learned || !WellOpen || Mathf.Abs(p.x-Skill.x) > .6f ||
                Mathf.Abs(p.y-Skill.y) > 1.2f) return;
            abilities.LearnSlam();
            CoreEntry.Audio?.Play(AudioCue.Ability);
            ApplyProgress();
            checkpoint.Set("D21","Slam",Skill,true);
            hud.Tell("学会空中下砸    跳到裂纹上方，按住下再普攻",2.1f);
        }

        public bool IsCrackedFloor(Collider2D surface) =>
            surface && (surface == desertSide?.bottomPlate || surface == desertSide?.sidePlate ||
                (!Shortcut && (surface == forestSide?.bridgeFloor || surface == desertSide?.support)));

        internal bool IsStep(Transform t, out Flag flag)
        {
            flag = t.parent && t.parent.gameObject == ladder ? Flag.D08Ladder : Flag.D04Shortcut;
            return t.parent && (t.parent.gameObject == ladder || t.parent.gameObject == returnSteps);
        }

        public bool IsGate(GameObject go) => go == lid || go == exitCover ||
            go == bottomPlate?.gameObject || go == sidePlate?.gameObject;

        internal System.Func<Vector2, bool> SlamEnemies;

        public bool ResolveSlam(Vector2 point, Collider2D surface)
        {
            if (!Learned) return false;
            bool hit = SlamEnemies?.Invoke(point) == true;
            if (!IsCrackedFloor(surface)) return hit;
            if (surface == desertSide?.support || surface == forestSide?.bridgeFloor)
            {
                if (forestSide == null || desertSide == null)
                {
                    hud.Tell("近路另一侧尚未就绪，请稍后再试");
                    return false;
                }
                world.Set(Flag.D04Shortcut);
                hud.Tell(surface == desertSide.support ? "近路已打开    沿右边的梯子跳回 F04" : "近路已打开    从两块草台之间落下，往右去 D04");
            }
            else
            {
                bool lower = surface == desertSide?.bottomPlate;
                world.Set(lower ? Flag.D21Bottom : Flag.D21Side);
                hud.Tell(lower ? "井底已砸开    下方是 D24 入口" : "右侧已砸开    向右是 D15 入口");
            }
            ApplyProgress();
            return true;
        }

        public string Hint(int room, Vector2 p, bool pad)
        {
            string slam = pad ? "跳起后按 ↓ + X" : "跳起后按 S + J";
            switch (room)
            {
                case 4: return Shortcut ? "往左上跳回森林    右下方通往 D04" : slam+" 砸开脚下裂地，通往沙漠";
                case First: return p.y > 25 ? "向左去 D02    沿右侧薄平台跳回休息点" :
                    "左下去古井    蓝色十字存档    右边回枯水城";
                case Passage: return "往左去 D03    低处也能跳回两侧";
                case Fork: return p.y < 34 ? "向左下进沙漠    回程沿薄平台向右上跳" : "左边是森林近路    右上返回 D02";
                case Bridge: return Shortcut ? "向上跳回 F04    向左去井口    向右回城" :
                    Learned ? slam+" 砸碎橙色支撑板，打开森林近路" : "上面是 F04 桥下    先往左去古井学下砸";
                case Approach: return p.x < 24 ? "左侧的塔还未搭建    右边下井" : "沿缺口左侧落下去 D08    沿右侧薄平台回来";
                case Well:
                    if (!WellOpen) return pad ? "站在黄线上，向左点按 RT 射击锁扣" : "站在黄线上，向左点按 E 射击锁扣";
                    return "梯子右侧下井    沿左侧横档跳回来，再从右上返回 D05";
                case Bottom:
                    if (!Learned) return "向右碰金色方块，学会下砸";
                    if (p.y > 55.2f) return "出口暂时封住    从左边薄平台跳回上层";
                    if (p.x < 26.5f) return "沿左侧梯子向上跳回 D08    再往右回到 D05";
                    if (BottomOpen && SideOpen)
                        return "两处薄板都已砸开    往左回井口，回 D04 能开森林近路";
                    return slam+" 砸穿橙色薄板    左边的梯子回井口";
                default: return "";
            }
        }

        public void Labels(int room, System.Action<float,float,string,Color> label)
        {
            switch (room)
            {
                case First:
                    label(Save.x,22.88f,"存档",Accent);
                    label(105.18f,25.26f,"↓ D02",Gold);
                    break;
                case Fork: label(61.92f,37.42f,"↓ D09 待建",Gold); break;
                case Bridge: label(Shortcut ? 50.22f : 49.45f,37.24f,Shortcut?"↑ F04":"下砸开近路",Gold); break;
                case Approach:
                    label(31.71f,36.46f,"↓ D08 井口",Gold);
                    label(15.83f,36.52f,"D06 待建",Gold);
                    break;
                case Well:
                    if (!WellOpen) label(22.38f,44.12f,"远射锁扣",Gold);
                    else label(25.15f,45.1f,"↓ D21",Accent);
                    label(32.35f,43.98f,"↑ D05",Accent);
                    break;
                case Bottom:
                    if (!Learned) label(Skill.x,53.25f,"空中下砸",Gold);
                    else label(25.15f,53.34f,"↑ D08",Accent);
                    label(30.5f,56.85f,"D24 待建",Gold);
                    label(38.55f,56.05f,"D15 待建",Gold);
                    break;
            }
        }
    }
}
