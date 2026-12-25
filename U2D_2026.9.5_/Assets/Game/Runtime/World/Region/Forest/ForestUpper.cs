using LittleWitch.Game.Data.Model;
using LittleWitch.Game.Entity.Boss.MushroomBoss;
using LittleWitch.Game.Entity.Enemy;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.World.Checkpoint;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.Data.Model.ModelWorld;
using static LittleWitch.Game.World.Room.RoomTracker;

namespace LittleWitch.Game.World.Region.Forest
{
    internal sealed class ForestUpper
    {
        readonly RoomTracker rooms;
        readonly PlayerController player;
        readonly Rigidbody2D body, lift;
        readonly GameObject reward, hatch, waitingQueen;
        readonly MushroomBossBattle battle;
        readonly SpriteRenderer idleQueen;
        readonly CheckpointController checkpoint;
        readonly EnemyGroup enemies;
        readonly HUDController hud;
        readonly ModelWorld world;

        public ForestUpper(RoomTracker rooms, PlayerController player, Rigidbody2D lift,
            GameObject reward, GameObject hatch, GameObject waitingQueen, MushroomBossBattle battle,
            CheckpointController checkpoint, EnemyGroup enemies, HUDController hud, ModelWorld world)
        {
            this.rooms = rooms;
            this.player = player;
            body = player.GetComponent<Rigidbody2D>();
            this.lift = lift;
            this.reward = reward;
            this.hatch = hatch;
            this.waitingQueen = waitingQueen;
            this.battle = battle;
            if (waitingQueen && battle && battle.queen && battle.queen.enabled)
                idleQueen = waitingQueen.GetComponent<SpriteRenderer>();
            this.checkpoint = checkpoint;
            this.enemies = enemies;
            this.hud = hud;
            this.world = world;
            ApplyProgress();
        }

        int Room => rooms.Room;
        public bool Cleared => world.Has(Flag.F13Queen);
        public bool Riding => lift && player.Lift.Car == lift;
        public bool InBattle => battle && battle.gameObject.activeSelf;
        public bool Lost => battle.ForestLost;
        public bool Won => battle.ForestWon;
        public bool DefeatDelay()
        {
            defeatTime += Time.unscaledDeltaTime;
            return defeatTime >= 1.1f;
        }

        public const float LiftX = 85.125f, UpperY = 4.02f, LowerY = 8.24f;
        public const float QueenFloor = 10.22f;
        // 旧版单场景仍用矩形占位，桥面和升降机都停在原来的高度。
        internal float StageFloor => battle && battle.UsesBlockView ? 9.34f : QueenFloor;
        const float RideDuration = 1.12f;
        public static readonly Vector2 Rest = new(110.13f, 2.9f);
        public static readonly Vector2[] UpperStarts = {
            new(LiftX,UpperY), new(100.4f,-2.34f), new(106.65f,-6.73f), Rest, new(105.75f,QueenFloor)
        };
        bool atTop, leavePlatform;
        bool Rested => world.Has(Flag.F12Rested);
        bool Collected => world.Has(Flag.F11Reward);
        float defeatTime;

        public void ApplyProgress()
        {
            reward.SetActive(!Collected);
            hatch.SetActive(!Cleared);
        }

        void SetLiftLevel(bool upper)
        {
            atTop = upper;
            lift.position = rooms.Point(LiftX, (upper ? UpperY : LowerY) + .10f);
            // The continuous F08 floor already supports the player. A second
            // solid edge at the same height can catch the player's feet.
            lift.GetComponent<BoxCollider2D>().enabled = upper;
        }

        public void ResetUpper(Vector2 p)
        {
            if (Riding) player.Lift.Cancel();
            EndBattle();
            SetLiftLevel(p.y <= UpperY);
            leavePlatform = Mathf.Abs(p.x - LiftX) < 1.5f;
            waitingQueen.SetActive(!Cleared);
        }

        public Vector2 StartAt(int room)
        {
            if (room >= 12)
            {
                world.Set(Flag.F12Rested);
                checkpoint.Set("F12", "Rest", Rest);
            }
            else checkpoint.Trial(room, UpperStarts[room - 9]);
            var start = UpperStarts[room - 9];
            if (room == 13) start.y = StageFloor;
            return start;
        }

        public void ClearBoss()
        {
            EndBattle();
            world.Set(Flag.F12Rested);
            world.Set(Flag.F13Queen);
            hatch.SetActive(false);
            waitingQueen.SetActive(false);
        }

        public void Victory()
        {
            ClearBoss();
            hud.Tell("击败蘑菇 Boss    从中间的开口下去", 1.3f);
        }

        void StartBattle()
        {
            defeatTime = 0;
            waitingQueen.SetActive(false);
            player.Configure(battle, null, null);
            battle.BeginForestBattle();
        }

        void EndBattle()
        {
            if (!InBattle) return;
            battle.gameObject.SetActive(false);
            player.Configure((MushroomBossBattle)null, null, null);
            player.BindMelee(enemies.Targets);
        }

        // The rider is centred during travel so she cannot clip through the shaft.
        // Step off the car before it can run in the opposite direction.
        public void StepLift(Vector2 p)
        {
            if (!Riding)
            {
                float dx = Mathf.Abs(p.x - LiftX);
                if (dx > 1.47f) leavePlatform = false;
                if (dx > .86f || leavePlatform || player.Dodging ||
                    Mathf.Abs(body.velocity.y) > .08f ||
                    Mathf.Abs(p.y - (atTop ? UpperY : LowerY)) > .06f) return;
                player.StartLift(lift, rooms.Point(LiftX, atTop ? UpperY : LowerY),
                    rooms.Point(LiftX, atTop ? LowerY : UpperY), .10f * H, RideDuration, solidAtEnd: !atTop);
            }
            if (!player.Lift.Step(Time.fixedDeltaTime)) return;
            leavePlatform = true;
            atTop = !atTop;
        }

        public bool UpdateUpper(Vector2 p)
        {
            if (Riding) return true;
            // A missed boarding or a fall down the open shaft calls the car back.
            if (atTop && p.y > LowerY - .1f && Mathf.Abs(p.x - LiftX) < 3.5f)
            {
                leavePlatform = false;
                SetLiftLevel(false);
            }
            if (Room == 11 && !Collected && Mathf.Abs(p.x - 102.67f) < .66f && Mathf.Abs(p.y + 8.65f) < .85f)
            {
                world.Set(Flag.F11Reward);
                reward.SetActive(false);
                hud.Tell("已拿到奖励    向右落回 F10", 2.1f);
            }
            if (Room == 13 && !Cleared && idleQueen)
            {
                var idle = battle.dance.idle;
                idleQueen.sprite = idle.Sample(Time.time % idle.duration).body;
            }
            if (Room == 13 && !Cleared && p.y > StageFloor - .06f && Mathf.Abs(body.velocity.y) < .08f)
            {
                checkpoint.Set("F12", "Rest", Rest);
                world.Set(Flag.F12Rested);
                StartBattle();
                return true;
            }
            return false;
        }

        public string Shortcuts() => Room == 1 ? "1–8 选房间    9 回断桥    0 去 F09    P 存档点    B 蘑菇 Boss" :
            (Collected ? "奖励已拿到     " : "") + "PgUp / PgDn 换房间    0 去 F09    P 存档点    B 蘑菇 Boss";

        public string UpperHint()
        {
            var p = rooms.MapPosition;
            if (Riding) return atTop ? "正在下降到 F08" : "正在上升到 F09";
            switch (Room)
            {
                case 8:
                    if (p.x >= 81.5f) return "站到蓝色平台中央上楼    离开再踏上可返回";
                    if (p.x > 75 && p.y < 9.5f) return "向右跳接冲刺    没过去就走下面";
                    return "上面跳过小怪    下面用 J 或冲刺";
                case 9:
                    if (p.y < -1.9f && p.x >= 90.9f) return "向右去 F10    回程从左侧缺口落下";
                    if (p.y < -1.24f && p.x < 85.7f) return "左上去 F19 需要二段跳    先向右跳接冲刺";
                    if (p.y < -1.24f) return "从草台右边起跳    到最高点向右冲刺";
                    if (p.x < 88.6f && p.y < .5f) return "往左跳上高处，再向右跳接冲刺";
                    if (p.y < 1.1f) return "从木板左边起跳    到最高点向左冲刺";
                    if (p.x > 94) return "转身向左跳上短木板";
                    return "往右跳上草台    回 F08 时站到升降机中央";
                case 10: return "向上去 F11 拿奖励    向右下去 F12 存档";
                case 11:
                    if (Collected) return "从右边的缺口落回 F10";
                    if (p.x > 109.4f && p.y < -7.7f) return "从黄色标记向左跳，到最高点按左 Shift";
                    return "先跳上右侧高台，再向左跳接冲刺";
                case 12: return Rested ? "跳过左边的矮台，落下挑战蘑菇 Boss" : "到月亮巫阵下休息";
                case 13: return Cleared ? "从中间下去到 F14 入口" : "即将进入蘑菇 Boss 战";
                default: return "";
            }
        }
    }
}
