using UnityEngine;
using LittleWitch.Game.Model;
using static LittleWitch.Game.Model.ModelWorld;
using static SpellPractice.ForestRooms;
using static SpellPractice.ForestOverlay;
using UnityEngine.InputSystem;
using LittleWitch.Game.Companions;
using LittleWitch.Game.Save;
using static SpellPractice.ForestCityLift;

namespace SpellPractice
{
    internal sealed class ForestCity
    {
        readonly ForestRooms rooms;
        readonly ForestCheckpoint checkpoint;
        readonly SpellPracticePlayer player;
        readonly ForestHud hud;
        readonly ForestBranches branches;
        readonly ForestShot shooting;
        readonly GameObject invitation, westChain, eastChain;
        readonly Transform prisonDoor, guard;
        public ForestCityLift Lift { get; }
        readonly ModelWorld world;
        readonly ModelPlayer abilities;
        public bool Party => abilities.RangedCompanion;
        public bool WestOpen => world.Has(Flag.C03WestChain);
        public bool EastOpen => world.Has(Flag.C03EastChain);
        public bool Looking => Time.time < lookUntil;
        int Room => rooms.Room;
        bool Branches => branches != null;
        CompanionsParty shot => shooting.Companion;
        bool practiceHidden, hadHeavy;
        internal void TickCompanions()
        {
            if (hadHeavy != abilities.HeavyCompanion)
            {
                hadHeavy = abilities.HeavyCompanion;
                shot.Practice(rooms, hadHeavy && !practiceHidden);
            }
            if (Party || hadHeavy) shot.Tick(abilities);
        }
        internal float CompanionCooldown(bool heavy) => shot.Cooldown(heavy);
        internal void CancelCompanions() => shot.Cancel();
        internal bool DebugNoCooldown
        {
            get => shot.NoCooldown;
            set
            {
                if (!Application.isEditor) return;
                if (value) SaveGame.MarkDebug();
                shot.NoCooldown = value;
            }
        }

        internal void DebugHeavyPractice()
        {
            if (!Application.isEditor) return;
            SaveGame.MarkDebug();
            abilities.RecruitHeavy();
            abilities.SelectHeavy(true);
            world.Set(Flag.F14PracticeRock, false);
            practiceHidden = false;
            shot.Reset(rooms, true);
            hud.Tell("F14 训练    往左靠近蓝色岩壁，双环重合时松开", 2.4f);
        }

        internal void HideHeavyPractice()
        {
            if (!Application.isEditor) return;
            practiceHidden = true;
            shot.Practice(rooms, false);
        }

        public ForestCity(ForestRooms rooms, ForestCheckpoint checkpoint, SpellPracticePlayer player,
            ForestHud hud, ForestBranches branches, ForestShot shooting, ForestCityLift lift,
            GameObject invitation, GameObject westChain, GameObject eastChain, Transform prisonDoor, Transform guard,
            ModelWorld world, ModelPlayer abilities)
        {
            this.rooms = rooms;
            this.world = world;
            this.abilities = abilities;
            this.checkpoint = checkpoint;
            this.player = player;
            this.hud = hud;
            this.branches = branches;
            this.shooting = shooting;
            Lift = lift;
            this.invitation = invitation;
            this.westChain = westChain;
            this.eastChain = eastChain;
            this.prisonDoor = prisonDoor;
            this.guard = guard;
            doorHome = prisonDoor.position;
            ApplyProgress();
        }

        public static readonly Vector2 TownSave = new(154.47f, 18.08f);
        public static readonly Vector2[] CityStarts = {
            new(108.13f,16), new(99.35f,16), new(65.62f,23.45f),
            new(122.63f,16), new(133.65f,18.08f), new(147.53f,18.08f),
            new(144.2f,21.26f), new(124.8f,24.44f), new(129.4f,31.86f), new(155.56f,28.68f),
            new(168.01f,14.90f), new(183.4f,12.78f), new(TownCarX, TownTop), new(189.2f,TownBottom)
        };

        float lookUntil;
        Vector3 doorHome;

        public void ApplyProgress()
        {
            lookUntil = 0;
            shooting.ApplyProgress();
            shot.Reset(rooms, abilities.HeavyCompanion && !practiceHidden);
            branches?.ApplyProgress();
            UpdateDoor();
        }

        public void ResetCityPosition(Vector2 p)
        {
            shot.Reset(rooms, abilities.HeavyCompanion && !practiceHidden);
            lookUntil = 0;
            Lift.Reset(p);
            invitation.SetActive(!Party);
        }

        public Vector2 StartAt(int room)
        {
            abilities.RecruitCompanion();
            shooting.SetBridge(room >= 17);
            var start = CityStarts[room - 14];
            if (room > 19)
            {
                world.Set(Flag.C03Saved);
                checkpoint.Set("C03", "Rest", TownSave);
            }
            else checkpoint.Trial(room, start);
            return start;
        }

        void UpdateDoor()
        {
            rooms.Rock?.East?.ShowChain();
            westChain.SetActive(!WestOpen);
            eastChain.SetActive(!EastOpen);
            prisonDoor.position = doorHome + Vector3.up * (WestOpen || EastOpen ? .46f * H : 0);
            prisonDoor.gameObject.SetActive(!WestOpen || !EastOpen);
        }

        public void ReleaseEast()
        {
            if (EastOpen) return;
            world.Set(Flag.C03EastChain);
            UpdateDoor();
            hud.Tell(WestOpen ? "两条锁链都已松开    走左边吊梯回水牢" : "东链已松开    左边吊梯已放下，水牢还差西链", 2.8f);
        }

        public void UpdateCity(Vector2 p)
        {
            if (!Party && Room == 14 && p.y > 15.8f)
            {
                abilities.RecruitCompanion();
                invitation.SetActive(false);
                checkpoint.Set("F14", "Companion", CityStarts[0]);
                hud.Tell("队友加入了    向右走到黄色标记，远射放桥", 2.8f);
            }
            TickCompanions();
            if (Branches && Room >= 20)
            {
                branches.UpdateBranches(p);
                Lift.Recall(p);
            }
            if (Room != 19) return;

            if (Mathf.Abs(p.x - TownSave.x) < .8f && Mathf.Abs(p.y - TownSave.y) < .85f)
            {
                if (!world.Has(Flag.C03Saved))
                {
                    lookUntil = Time.time + 2.7f;
                    hud.Tell("已在 C03 存档    两条锁链都松开后，水牢门才会打开", 2.6f);
                }
                world.Set(Flag.C03Saved);
                checkpoint.Set("C03", "Rest", TownSave, true);
            }
            var kb = Keyboard.current;
            bool testEast = rooms.Rock?.East == null && kb?.xKey.wasPressedThisFrame == true;
            if (kb == null || !(kb.zKey.wasPressedThisFrame || testEast)) return;
            if (WestOpen && EastOpen && p.x > 163.17f && p.y > 15.4f)
            {
                hud.Tell("先走回门左边，再复原锁链");
                return;
            }
            SaveGame.MarkDebug();
            if (kb.zKey.wasPressedThisFrame) world.Set(Flag.C03WestChain, !WestOpen);
            if (testEast) world.Set(Flag.C03EastChain, !EastOpen);
            UpdateDoor();
            lookUntil = Time.time + 2f;
            hud.Tell(WestOpen && EastOpen ? "两条锁链已松开    可以去右边的水牢入口" :
                WestOpen || EastOpen ? "门只升了一小截    还需要松开另一条锁链" : "水牢门已复原");
        }

        public void CityView(Vector2 p, float half, ref float x, ref float y)
        {
            if (Lift.Riding) { Lift.Follow(p, ref x, ref y); return; }
            if (Room < 14) return;
            if (Branches && Room >= 20) branches.BranchView(p, half, ref x, ref y);
            if (Room == 14 && p.x > 108.25f && p.x < 115.5f && p.y <= 16.2f)
            {
                float lead = Mathf.SmoothStep(0, Mathf.Min(3.95f, half - 1.3f), Mathf.InverseLerp(108.25f, 110.50f, p.x));
                if (player.Facing > 0 || shot.Aiming) x = Mathf.Max(x, Mathf.Min(114.55f, p.x + lead));
                // Keep the recovery ledges above the instruction bar when the bridge is up.
                y = Mathf.Lerp(p.y - .8f, 16.75f, Mathf.InverseLerp(108.60f, 110.35f, p.x) * Mathf.InverseLerp(15.28f, 15.96f, p.y));
            }
            if (Room == 15 && p.x < 89) y = p.y - .14f;
            if (Room == 16 && p.x > 61 && p.x < 69)
            {
                float shift = Mathf.SmoothStep(0, Mathf.Min(3.75f, half - 1.25f), Mathf.InverseLerp(68.8f, 64.7f, p.x));
                if (player.Facing < 0 || shot.Aiming || !shooting.ShortcutOpen)
                {
                    x = Mathf.Min(x, Mathf.Max(60.45f, p.x - shift));
                    y = p.y - .50f;
                }
            }
            if (Room == 18 && p.x < 135.5f && player.Facing > 0) x = p.x + 1.7f;
            if (Room == 19)
            {
                if (Time.time < lookUntil && Mathf.Abs(p.x - TownSave.x) < 2.9f && Mathf.Abs(p.y - TownSave.y) < .93f)
                {
                    x = Mathf.Min(158.74f, p.x + Mathf.Max(0, half - 1.15f));
                    y = 15.93f;
                }
                else if (p.x > 154.95f && p.x < 158.1f && p.y > 17.64f) y = p.y + .42f;
            }
        }

        public string CityShortcuts()
        {
            if (Room == 19 && rooms.Rock?.East != null)
                return $"Z 测试西链{(WestOpen ? "已松开" : "未松开")}    东链{(EastOpen ? "已松开" : "在 R10")}    PgUp / PgDn 选房";
            if (Room == 19) return $"测试锁链    Z 西链{(WestOpen ? "已松开" : "未松开")}    X 东链{(EastOpen ? "已松开" : "未松开")}    PgUp / PgDn 选房";
            if (Branches && player.Input.Device == PromptDevice.KeyboardMouse && (Room == 1 || Room >= 20))
                return $"C 水牢门前    V 西路    N 东路    M 魔王屋门前    PgUp / PgDn 换房间    {(Party ? shot.Status : "")}";
            if (abilities.HeavyCompanion && Party)
                return $"{player.Input.CycleHint} 切换    {player.Input.CastHint} 召唤{(abilities.HeavySelected ? "重拳" : "远射")}    {shot.Status}";
            if (Party && player.Input.Device != PromptDevice.KeyboardMouse)
                return $"RT 远射    长按 RT 用右摇杆瞄准    方向上乘升降机    {shot.Status}";
            if (Party) return $"F 去 F14    G 去 F16    C 去 C03    PgUp / PgDn 换房间      {shot.Status}";
            return "0 去 F09    P 去 F12    B 女王    F 远射    G 近路    C 水牢门前";
        }

        public string CityHint()
        {
            var hint = CityKeyboardHint();
            return player.Input.Device == PromptDevice.KeyboardMouse ? hint :
                hint.Replace(" E ", " RT ").Replace(" W ", "方向上");
        }

        string CityKeyboardHint()
        {
            var p = rooms.MapPosition;
            if (shot.Charging) return $"双环重合变金时松开    错过可等下一轮    离开 {shot.CancelDistance:0.##} H 取消";
            if (shot.Aiming) return $"鼠标或右摇杆瞄准    松开发射    离开队友 {shot.CancelDistance:0.##} H 取消";
            if (Application.isEditor && abilities.HeavySelected && Room == 14 && !practiceHidden && !world.Has(Flag.F14PracticeRock))
                return $"向左靠近蓝色岩壁    长按 {player.Input.CastHint} 蓄力    {player.Input.CycleHint} 切换远射";
            if (abilities.HeavySelected && (Room == 14 || Room == 16 || Room == 18))
                return $"点按 {player.Input.CastHint} 重拳    长按蓄力    {player.Input.CycleHint} 切换远射";
            switch (Room)
            {
                case 4: return "已回到桥下    往右穿过近路可回 F14";
                case 14:
                    if (p.y > 16.25f) return "往左跳上两块薄平台，回到桥边";
                    if (p.x < 109.3f) return "左边回桥下    向右放桥进城    站在升降机上按 W 返回 F13";
                    return shooting.BridgeOpen ? "吊桥已放下    往右去枯水城" : "站到黄色标记上，点按 E 射中空中的开关放桥";
                case 15: return "往左下去 F16    回程站到升降机中央";
                case 16: return !shooting.ShortcutOpen ? "站在黄色标记处向左射    从窗口下方回 F04" : "左边的门已打开    左回 F04，右回 F14";
                case 17: return "向右下走    上面通往 C17，需要二段跳";
                case 18: return guard.gameObject.activeSelf ? "长按 E 向右上瞄准，松开发射    也能走下面" : "向右进入 C03 水牢门前";
                case >= 20: return branches.BranchHint(p);
                case 19:
                    if (Branches)
                    {
                        if (p.y > 22.25f) return "沿薄平台交替往下走    下方是 C07 魔王屋入口";
                        if (p.y > 19.3f) return "往左去沙漠    往右下去魔王屋门前";
                        if (p.x > 163 && p.y < 15.35f) return "向右去岩石圈    下面是水牢";
                    }
                    if (p.y > 22.25f) return "下方通往 C07    试玩到此为止，沿薄平台跳回去";
                    if (p.x < 147.4f && p.y > 20) return "C04 去沙漠    试玩到此为止，向右上返回";
                    if (p.x > 164f) return p.y < 15.35f ? "C08 去岩石圈    试玩到此为止" : "已到 C12 水牢入口    试玩到此为止";
                    if (p.x < 154 && p.y < 19.2f) return "向右走到蓝色十字存档    上方高台需要二段跳";
                    return WestOpen && EastOpen ? "水牢已打开    沿地面向右走" : "左下去沙漠    右上去岩石圈    右边是水牢";
                default: return "";
            }
        }

        public void Labels(System.Action<float, float, string, Color> Label)
        {
            bool guide = hud.Guide;
            if (Room == 19)
            {
                Label(147.2f, 20.27f, "← C04  沙漠", Accent);
                Label(164.48f, 13.83f, "C08  岩石圈 →", Accent);
                Label(162.75f, 16.7f, WestOpen && EastOpen ? "C12  水牢 →" : "水牢门", Gold);
                if (!Branches || !guide) Label(159.5f, 25.92f, "↓ C07  魔王屋门前", Color.white);
            }
            if (Branches && Room >= 19) branches.BranchLabels(Label);
            if (!guide) return;
            if (Room == 14) { Label(110.6f, 14.18f, "远射  3.6 H", Gold); Label(114.0f, 17.75f, "1", Accent); Label(112.2f, 16.70f, "2", Accent); }
            if (Room == 16) Label(64.35f, 21.55f, "远射  6.0 H", Gold);
            if (Room == 18) Label(133.65f, 16.2f, "远射  4.8 H", Gold);
            if (Room == 17) Label(125.0f, 13.56f, "↑ C17  二段跳", Gold);
        }
    }
}
