using UnityEngine;
using LittleWitch.Game.Model;
using static LittleWitch.Game.Model.ModelWorld;
using static SpellPractice.ForestRooms;

namespace SpellPractice
{
    internal sealed class ForestUpper
    {
        readonly ForestRooms rooms;
        readonly SpellPracticePlayer player;
        readonly Rigidbody2D body, lift;
        readonly GameObject reward, hatch, waitingQueen;
        readonly MushroomQueenBattle battle;
        readonly Camera sceneCamera;
        readonly ForestCheckpoint checkpoint;
        readonly ForestEnemies enemies;
        readonly ForestHud hud;
        readonly ModelWorld world;

        public ForestUpper(ForestRooms rooms, SpellPracticePlayer player, Rigidbody2D lift, Camera camera,
            GameObject reward, GameObject hatch, GameObject waitingQueen, MushroomQueenBattle battle,
            ForestCheckpoint checkpoint, ForestEnemies enemies, ForestHud hud, ModelWorld world)
        {
            this.rooms = rooms;
            this.player = player;
            body = player.GetComponent<Rigidbody2D>();
            this.lift = lift;
            sceneCamera = camera;
            this.reward = reward;
            this.hatch = hatch;
            this.waitingQueen = waitingQueen;
            this.battle = battle;
            this.checkpoint = checkpoint;
            this.enemies = enemies;
            this.hud = hud;
            this.world = world;
            ApplyProgress();
        }

        int Room => rooms.Room;
        public bool Cleared => world.Has(Flag.F13Queen);
        public bool Riding => riding;
        public bool InBattle => battle && battle.gameObject.activeSelf;
        public bool Lost => battle.ForestLost;
        public bool Won => battle.ForestWon;
        public bool DefeatDelay()
        {
            defeatTime += Time.unscaledDeltaTime;
            return defeatTime >= 1.1f;
        }

        public const float LiftX = 85.125f, UpperY = 4.02f, LowerY = 8.24f;
        const float RideDuration = 1.12f;
        public static readonly Vector2 Rest = new(110.13f, 2.9f);
        public static readonly Vector2[] UpperStarts = {
            new(LiftX,UpperY), new(100.4f,-2.34f), new(106.65f,-6.73f), Rest, new(105.75f,9.34f)
        };
        bool riding, atTop, leavePlatform;
        bool Rested => world.Has(Flag.F12Rested);
        bool Collected => world.Has(Flag.F11Reward);
        float rideTime, rideFrom, defeatTime;
        float climbX;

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
            EndBattle();
            SetLiftLevel(p.y <= UpperY);
            leavePlatform = Mathf.Abs(p.x - LiftX) < 1.5f;
            riding = false;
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
            return UpperStarts[room - 9];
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
            hud.Tell("击败蘑菇女王    从中间的开口下去", 1.3f);
        }

        void StartBattle()
        {
            defeatTime = 0;
            waitingQueen.SetActive(false);
            player.Configure(battle, null, null);
            sceneCamera.orthographicSize = 4.5f;
            sceneCamera.transform.position = new Vector3(0, 2.75f, -15);
            battle.BeginForestBattle();
        }

        void EndBattle()
        {
            if (!InBattle) return;
            battle.gameObject.SetActive(false);
            player.Configure((MushroomQueenBattle)null, null, null);
            player.BindMelee(enemies.Targets);
            sceneCamera.rect = new Rect(0, 0, 1, 1);
            sceneCamera.ResetAspect();
            sceneCamera.orthographicSize = 4.3f;
        }

        // The rider is centred during travel so she cannot clip through the shaft.
        // Step off the car before it can run in the opposite direction.
        public void StepLift(Vector2 p)
        {
            if (!riding)
            {
                float dx = Mathf.Abs(p.x - LiftX);
                if (dx > 1.47f) leavePlatform = false;
                if (dx > .86f || leavePlatform || player.Dodging ||
                    Mathf.Abs(body.velocity.y) > .08f ||
                    Mathf.Abs(p.y - (atTop ? UpperY : LowerY)) > .06f) return;
                riding = true;
                rideTime = 0;
                rideFrom = atTop ? UpperY : LowerY;
                climbX = p.x;
                player.StopForLift();
            }
            rideTime += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(rideTime / RideDuration);
            float y = Mathf.SmoothStep(rideFrom, atTop ? LowerY : UpperY, t);
            lift.MovePosition(rooms.Point(LiftX, y + .10f));
            body.position = rooms.Feet(Mathf.SmoothStep(climbX, LiftX, t * 3), y);
            body.velocity = Vector2.zero;
            if (t < 1) return;
            riding = false;
            leavePlatform = true;
            SetLiftLevel(!atTop);
        }

        public bool UpdateUpper(Vector2 p)
        {
            if (riding) return true;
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
            if (Room == 12 && Mathf.Abs(p.x - Rest.x) < .76f && Mathf.Abs(p.y - Rest.y) < .95f)
            {
                if (!Rested || player.Health < player.MaxHealth) hud.Tell("已在 F12 存档，体力回满");
                world.Set(Flag.F12Rested);
                checkpoint.Set("F12", "Rest", Rest, true);
            }
            if (Room == 13 && !Cleared && p.y > 9.28f && Mathf.Abs(body.velocity.y) < .08f)
            {
                checkpoint.Set("F12", "Rest", Rest);
                world.Set(Flag.F12Rested);
                StartBattle();
                return true;
            }
            return false;
        }

        public float UpperLead(Vector2 p, float lead, bool onLift)
        {
            if (onLift) return 0;
            if (Room == 8 && player.Facing > 0 && p.x < 81) return lead + GapLead(p.x, 70, 73, 77);
            if (Room == 9 && player.Facing < 0 && p.y < 1.5f && p.y > -1.75f)
                return lead - GapLead(96 - p.x, 1, 3, 8);
            if (Room == 11 && !Collected)
            {
                // Frame both ledges before the player turns left on the takeoff mark.
                float view = Mathf.Clamp(106.85f - p.x, -3.15f, lead);
                return Mathf.Lerp(lead, view, Mathf.InverseLerp(-6.76f, -7.7f, p.y));
            }
            return lead;
        }
        public float UpperCameraY(Vector2 p, bool onLift)
        {
            if (onLift) return p.y - .81f;
            if (Room == 13) return Cleared ? p.y - .8f : Mathf.Min(8.90f, p.y - .1f);
            if ((Room == 10 && p.x > 110) || (Room == 12 && p.x > 111))
                return p.y + (body.velocity.y < -.1f ? .52f : -.25f);
            if (Room == 12 && p.x < 107) return p.y + .55f;
            return p.y - 1f;
        }

        public string Shortcuts() => Room == 1 ? "1–8 选房间    9 回断桥    0 去 F09    P 存档点    B 女王" :
            (Collected ? "奖励已拿到     " : "") + "PgUp / PgDn 换房间    0 去 F09    P 存档点    B 女王";

        public string UpperHint()
        {
            var p = rooms.MapPosition;
            if (riding) return atTop ? "正在下降到 F08" : "正在上升到 F09";
            switch (Room)
            {
                case 8:
                    if (p.x >= 81.5f) return "站到蓝色平台中央上楼    离开再踏上可返回";
                    if (p.x > 75 && p.y < 9.5f) return "向右跳接冲刺    没过去就走下面";
                    return "上面跳过小怪    下面用 J 或冲刺";
                case 9:
                    if (p.y < -1.9f && p.x < 89) return "左上通往 F19，需要二段跳    先向右走";
                    if (p.y < -1.9f) return "向右去 F10    回程从缺口落下";
                    if (p.x < 89 && p.y < .5f) return "沿左侧薄平台跳到上层";
                    if (p.y < 1.1f) return "向左跳到最高点，再按左 Shift";
                    if (p.x > 94) return "转身向左跳上薄平台";
                    return "向右走    回 F08 时站到升降机中央";
                case 10: return "向上去 F11 拿奖励    向右下去 F12 存档";
                case 11:
                    if (Collected) return "从右边的缺口落回 F10";
                    if (p.x > 109.4f && p.y < -7.7f) return "从黄色标记向左跳，到最高点按左 Shift";
                    return "先跳上右侧高台，再向左跳接冲刺";
                case 12: return Rested ? "跳过左边的矮台，落下挑战蘑菇女王" : "向左经过蓝色十字存档";
                case 13: return Cleared ? "从中间下去到 F14 入口" : "即将进入女王战";
                default: return "";
            }
        }
    }
}
