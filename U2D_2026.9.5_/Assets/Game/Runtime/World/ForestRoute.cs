using UnityEngine;
using LittleWitch.Game;
using LittleWitch.Game.Save;
using static LittleWitch.Game.Model.ModelWorld;
using UnityEngine.InputSystem;
using static SpellPractice.ForestRooms;

namespace SpellPractice
{
    [RequireComponent(typeof(SpellPracticePlayer))]
    public sealed class ForestRoute : MonoBehaviour
    {
        [SerializeField] Camera sceneCamera;
        [SerializeField] GameObject pickup;
        [SerializeField] Transform[] enemies;
        [SerializeField] Rect[] bounds;
        // The queen's attacks, hit boxes and camera use the arena floor as (0,0).
        // The original eight-room scene keeps its original world coordinates.
        [SerializeField] Vector2 worldShift;
        [SerializeField] Rigidbody2D lift;
        [SerializeField] GameObject reward, hatch, waitingQueen;
        [SerializeField] MushroomQueenBattle battle;
        [Header("F14 – C03")]
        [SerializeField] Rigidbody2D queenCar, pathCar;
        [SerializeField] GameObject folded, bridge, shortcut, invitation;
        [SerializeField] Transform bridgeSwitch, shortcutSwitch, guard;
        [SerializeField] GameObject westChain, eastChain;
        [SerializeField] Transform prisonDoor;
        [SerializeField] Sprite blockSprite;
        [Header("C04 – C11")]
        [SerializeField] Rigidbody2D townCar;
        [SerializeField] GameObject rewardDoor, cityReward;
        [SerializeField] Transform rewardSwitch, eastGuard;
        [Header("Rock")]
        [SerializeField] GameObject rockSkill, rockReward, rockCover;
        [SerializeField] BoxCollider2D[] rockWalls;
        [SerializeField] RockEast rockEast;
        [Header("D01 – D21")]
        [SerializeField] DesertRoute desert;

        readonly ForestOverlay overlay = new();
        CoreSession session;
        ForestCheckpoint checkpoint;
        SpellPracticePlayer player;
        Rigidbody2D body;
        ForestRooms rooms;
        ForestHud hud;
        ForestEnemies mobs;
        ForestCamera follow;
        ForestUpper upper;
        ForestCity city;
        ForestShot shooting;
        ForestMap map;
        ForestMapView mapView;
        bool companionsBlocked;
        internal ForestCity City => city;
        internal int DebugRoomCount => bounds.Length;

        internal void DebugRoom(int room)
        {
            if (session == null || room < 1 || room > DebugRoomCount) return;
            map?.CloseMap();
            SelectRoom(room);
        }

        internal void DebugLearnSkills()
        {
            if (!Application.isEditor || session == null) return;
            SaveGame.MarkDebug();
            session.Player.LearnDash();
            session.Player.LearnSlam();
            pickup.SetActive(false);
            if (rooms.Rock != null) rooms.Rock.LearnWallJump();
            else session.Player.LearnWallJump();
            Desert?.ApplyProgress();
        }

        public bool HasDash => session?.Player.Dash == true;
        public bool HasWallJump => rooms?.Rock?.Unlocked == true;
        internal DesertRoute Desert => rooms?.Desert;
        public bool Finished { get; private set; }
        public bool Saved => session?.World.Has(Flag.F02Saved) == true;
        public int Room => rooms?.Room ?? 0;
        internal bool Riding => upper?.Riding == true || city?.Lift.Riding == true;
        internal bool InBattle => battle && battle.gameObject.activeSelf;
        internal float FallLimit => Room >= DesertRoute.First ? rooms.Point(0,62).y : worldShift.y - 2.65f;
        internal bool ReadingMap => map?.ReadingMap == true;
        internal bool GameplayBlocked => session?.GameplayBlocked == true;

        internal static readonly Vector2[] Starts = {
            new(3.2f,10.9f),new(26,10.4f),new(53.3f,10.4f),new(44.57f,27.1f),
            new(36.7f,26.1f),new(15.8f,26.1f),new(24.5f,16.6f),new(63.6f,10.4f),new(53.3f,10.4f)
        };

        void Start()
        {
            // GameEntry 在 AfterSceneLoad 装配完毕，主线只在这里获取一次会话。
            session = GameEntry.Current.Session;
            player = GetComponent<SpellPracticePlayer>();
            player.BindVitals(session.Vitals);
            body = GetComponent<Rigidbody2D>();
            rooms = new ForestRooms(worldShift, bounds, townCar != null, player, session.World);
            checkpoint = new ForestCheckpoint(session.Checkpoint, session.Vitals);
            hud = new ForestHud(overlay, rooms, sceneCamera, player);
            if (rockSkill) rooms.Rock = new RockRoute(checkpoint, player, hud, rockSkill, rockReward,
                rockCover, rockWalls, rockEast, session.Player, session.World);
            if (desert?.Built == true)
            {
                rooms.Desert = desert;
                desert.Bind(session.Player,session.World,hud,checkpoint);
            }
            mobs = new ForestEnemies(enemies, guard, eastGuard);
            player.BindMelee(mobs.Targets);
            bool returning = rooms.Contains(session.Checkpoint.RoomId);
            if (session.Checkpoint.Id == null) checkpoint.Set("F01", "Spawn", Starts[0]);
            else if (returning && session.Checkpoint.Id == "F06.Dash") SetDashPoint();
            pickup.SetActive(!HasDash);
            if (lift)
                upper = new ForestUpper(rooms, player, lift, sceneCamera, reward, hatch, waitingQueen,
                    battle, checkpoint, mobs, hud, session.World);
            if (queenCar) InitCity();
            hud.Attach(upper, city, townCar != null);
            follow = new ForestCamera(rooms, sceneCamera, player, upper, city, townCar != null);
            ResetPosition(RespawnPoint);
            if (player.Health == 0) session.Vitals.Restore();
            if (returning) MovePlayer(checkpoint.Position);
            rooms.UpdateRoom();
            follow.Follow(true);
        }

        void InitCity()
        {
            ForestBranches branches = townCar ? new ForestBranches(rooms, hud, player, rewardDoor, cityReward, rewardSwitch, eastGuard, session.World) : null;
            shooting = new ForestShot(player, sceneCamera, hud, blockSprite, enemies, bridgeSwitch, bridge,
                folded, shortcutSwitch, shortcut, branches, rooms.Rock, () => city.ReleaseEast(), session.World, Desert, mobs);
            var lifts = new ForestCityLift(rooms, upper, player, shooting, queenCar, pathCar, townCar);
            city = new ForestCity(rooms, checkpoint, player, hud, branches, shooting, lifts, invitation,
                westChain, eastChain, prisonDoor, guard, session.World, session.Player);
            if (!townCar) return;
            var terrain = new ForestMapTerrain(rooms, bounds, body, lift, pathCar, queenCar, townCar,
                bridge, shortcut, folded, rewardDoor, hatch, prisonDoor);
            map = new ForestMap(rooms, bounds, terrain, shooting, upper, city, hud, session.Player);
            mapView = new ForestMapView(map, overlay);
        }

        void ResetProgress()
        {
            SaveGame.MarkDebug();
            session.Reset();
            rooms.Rock?.ApplyProgress();
            Desert?.ApplyProgress();
            city?.ApplyProgress();
            upper?.ApplyProgress();
        }

        void ResetPosition(Vector2 p)
        {
            upper?.ResetUpper(p);
            city?.ResetCityPosition(p);
        }

        // 旧版短地图可能不含本局复活点。只在本场景回退，不覆盖长地图的落点。
        Vector2 RespawnPoint => rooms.Contains(session.Checkpoint.RoomId) ? checkpoint.Position : Starts[0];

        void SetDashPoint() => checkpoint.Set("F06", "Dash",
            new Vector2((pickup.transform.position.x - worldShift.x) / H, 18.7f));

        void MovePlayer(Vector2 p)
        {
            body.position = rooms.Feet(p.x, p.y);
            body.transform.position = body.position;
        }

        void Place(Vector2 p)
        {
            ResetPosition(p);
            player.ResetPractice();
            MovePlayer(p);
            Finished = false;
            mobs.Respawn();
            rooms.UpdateRoom();
            follow.Follow(true);
        }

        public void ReturnToCheckpoint()
        {
            Place(RespawnPoint);
            hud.Respawn();
        }

        void SelectStart(int i)
        {
            // 1–8 start in the named room. 9 goes back to F03 after unlocking the dash.
            ResetProgress();
            if (i >= 6) session.Player.LearnDash();
            pickup.SetActive(!HasDash);
            if (i != 0) session.World.Set(Flag.F02Saved);
            checkpoint.Trial(i == 8 ? 3 : i + 1, Starts[i]);
            Place(checkpoint.Position);
            hud.Tell(i == 0 ? "从出生点重新开始" : "测试起点  /  " + (HasDash ? "已获得冲刺" : "未获得冲刺"), 1.1f);
        }

        void SelectRoom(int room, bool junction = false)
        {
            if (room < 9) { SelectStart(room - 1); return; }
            ResetProgress();
            session.Player.LearnDash();
            session.World.Set(Flag.F02Saved);
            pickup.SetActive(false);
            if (room <= 13)
            {
                Place(upper.StartAt(room));
                hud.Tell($"从 F{room:00} 开始    已获得冲刺", .9f);
                return;
            }
            upper.ClearBoss();
            if (room >= DesertRoute.First)
            {
                city.StartAt(21);
                var start = DesertRoute.Rooms[room-DesertRoute.First].start;
                if (room == DesertRoute.Bottom) Desert.OpenWell();
                checkpoint.Trial(room,start);
                Place(start);
                hud.Tell(RoomId(room) + "    已有冲刺和远射",1);
                return;
            }
            if (room >= RockRoute.First)
            {
                city.StartAt(25);
                bool learned = junction || room >= RockEast.Passage;
                var start = junction ? RockEast.Junction : RockRoute.Rooms[room-RockRoute.First].start;
                if (learned)
                {
                    rooms.Rock.LearnWallJump();
                    checkpoint.Set(RoomId(room), junction ? "Junction" : "Trial", start);
                }
                else checkpoint.Set("R01", "Rest", RockRoute.Save);
                Place(start);
                hud.Tell(RoomId(room) + (learned ? "    已有蹬墙跳和远射" : "    向井底找蹬墙跳"),1);
                return;
            }
            Place(city.StartAt(room));
            city.Lift.SelectShaft = room == 26;
            hud.Tell($"{RoomId(room)}    已有远射    点按 E 自动攻击，长按瞄准", 1.5f);
        }

        bool UpperControls()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                bool junction = rooms.Rock?.East != null && kb.tKey.wasPressedThisFrame;
                int select = Desert != null && kb.uKey.wasPressedThisFrame ? DesertRoute.First :
                    Desert != null && kb.iKey.wasPressedThisFrame ? DesertRoute.Well :
                    Desert != null && kb.oKey.wasPressedThisFrame ? DesertRoute.Bottom :
                    junction ? RockRoute.Well :
                    rooms.Rock?.East != null && kb.yKey.wasPressedThisFrame ? RockEast.Chain :
                    rooms.Rock != null && kb.kKey.wasPressedThisFrame ? RockRoute.First :
                    rooms.Rock != null && kb.lKey.wasPressedThisFrame ? RockRoute.Bottom :
                    city != null && kb.fKey.wasPressedThisFrame ? 14 :
                    city != null && kb.gKey.wasPressedThisFrame ? 16 :
                    city != null && kb.cKey.wasPressedThisFrame ? 19 :
                    map != null && kb.vKey.wasPressedThisFrame ? 20 :
                    map != null && kb.mKey.wasPressedThisFrame ? 23 :
                    map != null && kb.nKey.wasPressedThisFrame ? 24 :
                    kb.digit0Key.wasPressedThisFrame ? 9 :
                    kb.pKey.wasPressedThisFrame ? 12 : kb.bKey.wasPressedThisFrame ? 13 :
                    kb.pageDownKey.wasPressedThisFrame ? Mathf.Min(Room + 1, bounds.Length) :
                    kb.pageUpKey.wasPressedThisFrame ? Mathf.Max(Room - 1, 1) : 0;
                if (select > 0)
                {
                    SelectRoom(select,junction);
                    return true;
                }
            }
            if (!InBattle) return false;
            if (player.Input.RestartPressed || (upper.Lost && upper.DefeatDelay())) ReturnToCheckpoint();
            else if (upper.Won)
            {
                upper.Victory();
                city?.Lift.OpenHatch();
                follow.ResetVelocity();
            }
            return true;
        }

        void FixedUpdate()
        {
            if (upper == null || !player || InBattle) return;
            var p = rooms.MapPosition;
            if (city != null && city.Lift.StepCityLift(p)) return;
            upper.StepLift(p);
        }

        void Update()
        {
            // 城市吊梯已在登梯时取消队友，旧森林升降机在此处理。
            bool blocked = GameplayBlocked || ReadingMap || upper?.Riding == true;
            if (blocked && !companionsBlocked) city?.CancelCompanions();
            companionsBlocked = blocked;
            if (GameplayBlocked) return;
            if (map != null && map.MapControls()) return;
            if (upper != null && UpperControls()) return;
            hud.ReadShortcuts();
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                for (int i = 0; i < Starts.Length; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) SelectStart(i);
                if (kb.escapeKey.wasPressedThisFrame && !Application.isEditor) Application.Quit();
            }
            rooms.UpdateRoom();
            Vector2 p = rooms.MapPosition;
            if (Room == 2 && !Saved && p.x >= 27.65f && p.x <= 29.6f)
            {
                session.World.Set(Flag.F02Saved);
                checkpoint.Set("F02", "Rest", ForestCheckpoint.SecondRest, true);
                hud.Tell("已在 F02 存档");
            }
            if (Room == 6 && !HasDash && Mathf.Abs(player.Position.x - pickup.transform.position.x) < 0.8f * H && p.y < 19.1f && p.y > 16.2f)
            {
                session.Player.LearnDash();
                pickup.SetActive(false);
                SetDashPoint();
                hud.Tell("获得冲刺    按左 Shift 向前冲", 2.1f);
            }
            if (Riding) return;
            if (upper != null && upper.UpdateUpper(p))
            {
                city?.CancelCompanions();
                return;
            }
            if (upper != null && upper.Cleared)
            {
                if (city == null && Room == 13 && p.y > 11.18f) Finished = true;
                city?.UpdateCity(p);
                rooms.Rock?.Tick(Room,p);
                Desert?.Tick(Room,p);
            }
            // 过关后由 UpdateCity 内部驱动。过关前只更新已解锁的队友，不提前触发城市剧情。
            else city?.TickCompanions();
            if (upper == null && Room == 8 && p.y < 4.18f && p.x >= 83f && p.x < 89.7f && !Finished)
            {
                Finished = true;
                hud.Tell("已到 F09 入口    按 1 重新开始", 4f);
            }
            if (mobs.HitPlayer(player, hud)) ReturnToCheckpoint();
        }

        void LateUpdate()
        {
            if (GameplayBlocked || map?.IsOpen == true) return;
            if (!SaveGame.AutoSave(session, out var error))
            {
                Debug.LogWarning(error);
                hud.Tell(error);
            }
            if (!InBattle) follow.Follow(false);
        }

        void OnGUI()
        {
            bool open = map?.IsOpen == true;
            if (!player || (InBattle && !open) || Room == 0 || Event.current.type != EventType.Repaint) return;
            overlay.Prepare();
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            if (scale <= 0) return;
            float w = Screen.width / scale, h = Screen.height / scale;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            try
            {
                if (open) mapView.DrawMap(w, h);
                else hud.Draw(w, h, scale, HasDash, Finished);
            }
            finally { GUI.matrix = previous; }
        }

        void OnDisable() => map?.CloseMap();
        void OnDestroy() => overlay.Dispose();
    }
}
