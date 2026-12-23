using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Data.Save;
using LittleWitch.Game.Entity.Boss.MushroomBoss;
using LittleWitch.Game.Entity.Enemy;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.Manager.Camera;
using LittleWitch.Game.Manager.Resource;
using LittleWitch.Game.UI;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.UI.Map;
using LittleWitch.Game.World.Checkpoint;
using LittleWitch.Game.World.Region.City;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Forest;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using LittleWitch.Game.World.Streaming;
using UnityEngine;
using StreamingController = LittleWitch.Game.World.Streaming.StreamingController;
using UnityEngine.SceneManagement;
using static LittleWitch.Game.Data.Model.ModelWorld;
using UnityEngine.InputSystem;
using static LittleWitch.Game.World.Room.RoomTracker;

namespace LittleWitch.Game.World
{
    [RequireComponent(typeof(PlayerController))]
    public sealed class WorldController : WorldAreaData
    {
        [SerializeField] Camera sceneCamera;
        [SerializeField] internal string[] roomIds;
        internal StreamingRegions Regions { get; private set; }
        internal string DebugRoomId(int room) => rooms.Id(room);

        internal void ReadRegions()
        {
            var config = ConfigScene.Read();
            var layout = new RoomLayout(Resources.Load<TextAsset>("WorldRooms").text, roomIds);
            Regions = new StreamingRegions(layout, bounds, gameObject.scene.path, config.regions, config.locks);
        }

        WorldAreas areas;
        WorldDebug debug;
        CheckpointRespawn respawn;
        StreamingController streaming;

        readonly UIOverlay overlay = new();
        CoreSession session;
        CheckpointController checkpoint;
        PlayerController player;
        Rigidbody2D body;
        RoomTracker rooms;
        HUDController hud;
        CameraManager cameraManager;
        MapController map;
        MapView mapView;
        bool companionsBlocked;
        bool started;
        internal CityController City => areas?.City;
        internal MushroomBossBattle DebugBattle => areas?.Forest ? areas.Forest.battle : null;
        internal LittleWitch.Game.Entity.Companion.CompanionParty DebugParty => areas?.Party;
        internal void HideInvitation()
        {
            if (areas?.Forest && areas.Forest.invitation) areas.Forest.invitation.SetActive(false);
        }

        internal void DebugPractice() => debug?.DebugPractice();

        internal bool Owns(Scene scene) => scene == gameObject.scene || streaming?.Owns(scene) == true;
        internal int DebugRoomCount => rooms?.Count ?? 0;

        internal void DebugRoom(int room) => debug?.DebugRoom(room);
        internal void DebugLearnSkills() => debug?.DebugLearnSkills();

        public bool HasDash => session?.Player.Dash == true;
        public bool HasWallJump => session?.Player.WallJump == true;
        internal DesertRoute Desert => areas?.Desert;
        public bool Finished { get; private set; }
        public bool Saved => session?.World.Has(Flag.F02Saved) == true;
        public int Room => rooms?.Room ?? 0;
        internal bool Riding => areas?.Upper?.Riding == true || City?.Lift.Riding == true;
        internal bool InBattle => areas?.Forest && areas.Forest.battle && areas.Forest.battle.gameObject.activeSelf;
        internal float FallLimit => Room >= DesertRoute.First ? rooms.Point(0,62).y : worldShift.y - 2.65f;
        internal bool ReadingMap => map?.ReadingMap == true;
        internal bool GameplayBlocked => respawn?.Waiting == true || session?.GameplayBlocked == true;

        internal static readonly Vector2[] Starts = {
            new(3.2f,10.9f),new(26,10.4f),new(53.3f,10.4f),new(44.57f,27.1f),
            new(36.7f,26.1f),new(15.8f,26.1f),new(24.5f,16.6f),new(63.6f,10.4f),new(53.3f,10.4f)
        };

        void Start()
        {
            // 旧短地图仍将区域字段序列化在玩家身上。
            if (!started && pickup) Enter(null, null);
        }

        internal Camera SceneCamera => sceneCamera;
        internal StreamingController Streaming => streaming;

        internal void Enter(WorldArea spawn, ResourceService service)
        {
            if (started) throw new System.InvalidOperationException("World 已启动");
            bool split = spawn != null;
            session = CoreEntry.Current.Session;
            player = GetComponent<PlayerController>();
            body = GetComponent<Rigidbody2D>();
            rooms = new RoomTracker(worldShift, bounds, split || townCar, player, session.World, Regions?.Layout);
            checkpoint = new CheckpointController(session.Checkpoint, session.Vitals);
            if (session.Checkpoint.Id == null)
            {
                int first = split ? Regions.Indices[spawn.gameObject.scene.path][0] + 1 : 1;
                if (first != 1)
                {
                    // 直开区域只设置试玩落点，不读写存档。
                    session.Player.LearnDash();
                    session.Player.RecruitCompanion();
                    session.World.Set(Flag.F13Queen);
                    session.World.Set(Flag.F14Bridge);
                    checkpoint.Set(rooms.Id(first), "Trial", first switch
                    {
                        17 => CityController.CityStarts[3],
                        RockRoute.First => RockRoute.Save,
                        DesertRoute.First => DesertRoute.Save,
                        _ => bounds[first - 1].center
                    });
                }
                else checkpoint.Set("F01", "Spawn", Starts[0]);
            }
            if (split && Regions.Paths[Regions.Index(session.Checkpoint.RoomId)] != spawn.gameObject.scene.path)
                throw new System.InvalidOperationException($"区域不含检查点：{session.Checkpoint.Id}");
            if (split)
            {
                // 出生区先解析实例落点，避免在玩家 Awake 时使用临时坐标。
                checkpoint.Attach(spawn.gameObject.scene, rooms);
                checkpoint.Align(rooms);
                transform.position = rooms.Feet(checkpoint.Position.x, checkpoint.Position.y);
                sceneCamera.gameObject.SetActive(true);
                gameObject.SetActive(true);
            }
            player.BindMelee(null);
            hud = new HUDController(overlay, rooms, sceneCamera, player);
            areas = new WorldAreas(this, rooms, player, session, checkpoint, hud, split);
            if (split)
            {
                streaming = new StreamingController(service, this, rooms, hud);
                rooms.Ready = streaming.Ready;
            }
            player.BindWorld(session.Vitals, session.Player, Desert);
            cameraManager = new CameraManager(sceneCamera, player, rooms.WorldEdges());
            if (split || townCar)
            {
                var terrain = new MapTerrainSource(rooms, areas, bounds);
                map = new MapController(rooms, bounds, terrain, areas, hud, session.Player);
                mapView = new MapView(map, overlay);
            }
            areas.Connect(map?.Terrain);
            respawn = new CheckpointRespawn(streaming, body, player, rooms, areas, cameraManager, () => Finished = false);
            debug = new WorldDebug(session, rooms, areas, checkpoint, respawn, hud, map);
            if (split) streaming.Attach(spawn);
            else areas.Bind(this);
            if (session.Checkpoint.Id == "F06.Dash" && areas.Forest) SetDashPoint();
            respawn.ResetPosition(RespawnPoint);
            if (player.Health == 0) session.Vitals.Restore();
            if (rooms.Contains(session.Checkpoint.RoomId)) respawn.MovePlayer(checkpoint.Position);
            rooms.UpdateRoom();
            cameraManager.Tick(snap:true);
            started = true;
            if (split) CheckReady();
        }

        internal void Attach(WorldArea source)
        {
            areas.Attach(source);
            if (started) checkpoint.Attach(source.gameObject.scene, rooms);
        }

        internal void Detach(WorldArea source)
        {
            checkpoint.Detach(source.gameObject.scene);
            areas.Detach(source);
        }

        internal void CloseWorld()
        {
            started = false;
            respawn?.Cancel();
            map?.CloseMap();
            areas?.Party?.Cancel();
            streaming?.Stop();
            streaming = null;
            gameObject.SetActive(false);
        }

        // 加载页暂停物理，直接检查已装配的会话、落点与碰撞体，不等首次 FixedUpdate。
        internal void CheckReady()
        {
            if (!started || !isActiveAndEnabled || session != CoreEntry.Current.Session ||
                !player || !player.isActiveAndEnabled || player.Input == null || player.DebugVitals != session.Vitals)
                throw new System.InvalidOperationException("玩家尚未绑定");
            if (!sceneCamera || !sceneCamera.isActiveAndEnabled || sceneCamera.gameObject.scene != gameObject.scene ||
                !sceneCamera.TryGetComponent<AudioListener>(out var listener) || !listener.isActiveAndEnabled)
                throw new System.InvalidOperationException("地图相机或监听器未就绪");
            if (Room == 0 || rooms.Id(Room) != session.Checkpoint.RoomId ||
                !body || !body.simulated || !TryGetComponent<BoxCollider2D>(out var box) ||
                !box.enabled || box.isTrigger || box.attachedRigidbody != body)
                throw new System.InvalidOperationException($"检查点或角色碰撞体无效：{session.Checkpoint.Id}");
            Physics2D.SyncTransforms();
            // 忽略脚底接触容差，拒绝把角色放进实体地形内部。
            var hitBounds = box.bounds;
            foreach (var hit in Physics2D.OverlapBoxAll(hitBounds.center, hitBounds.size * .94f, 0))
                if (!hit.isTrigger && hit.attachedRigidbody != body && !Physics2D.GetIgnoreCollision(box, hit))
                    throw new System.InvalidOperationException($"出生点与地形重叠：{hit.name}");
        }

        // 旧版短地图可能不含本局复活点。只在本场景回退，不覆盖长地图的落点。
        Vector2 RespawnPoint => rooms.Contains(session.Checkpoint.RoomId) ? checkpoint.Position : Starts[0];

        void SetDashPoint() => checkpoint.Set("F06", "Dash",
            new Vector2((areas.Forest.pickup.transform.position.x - areas.Forest.worldShift.x) / H, 18.7f));

        public void ReturnToCheckpoint()
        {
            if (respawn.AwaitArea(Regions?.Index(session.Checkpoint.RoomId) + 1 ?? 1, ReturnToCheckpoint)) return;
            if (streaming != null) checkpoint.Align(rooms);
            respawn.Place(RespawnPoint);
            hud.Respawn();
        }

        bool UpperControls()
        {
            if (debug.ReadRoomKeys()) return true;
            if (!InBattle) return false;
            if (player.Input.RestartPressed || (areas.Upper.Lost && areas.Upper.DefeatDelay())) ReturnToCheckpoint();
            else if (areas.Upper.Won)
            {
                areas.Upper.Victory();
                City?.Lift.OpenHatch();
            }
            return true;
        }

        void FixedUpdate()
        {
            if (!started || !player || InBattle || respawn?.Waiting == true) return;
            var p = rooms.MapPosition;
            if (City != null && City.Lift.StepCityLift(p)) return;
            areas.Upper?.StepLift(p);
        }

        void Update()
        {
            if (!started) return;
            if (session.GameplayBlocked) return;
            streaming?.Tick(areas.Party.Busy || Riding || player.Slamming || ReadingMap || InBattle);
            if (respawn.Poll()) return;
            // 城市吊梯已在登梯时取消队友，旧森林升降机在此处理。
            bool blocked = GameplayBlocked || ReadingMap || areas.Upper?.Riding == true;
            if (blocked && !companionsBlocked) areas?.Party?.Cancel();
            companionsBlocked = blocked;
            if (GameplayBlocked) return;
            if (map != null && map.MapControls()) return;
            if ((areas.Upper != null || streaming != null) && UpperControls()) return;
            hud.ReadShortcuts();
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                for (int i = 0; i < Starts.Length; i++)
                    if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) debug.SelectStart(i);
                if (kb.escapeKey.wasPressedThisFrame && !Application.isEditor) Application.Quit();
            }
            rooms.UpdateRoom();
            Vector2 p = rooms.MapPosition;
            if (streaming != null ? checkpoint.EnterSite(rooms, rooms.PlayerFeet) : checkpoint.EnterLegacyRest(rooms, p.x))
                hud.Tell($"已在 {session.Checkpoint.RoomId} 存档");
            if (Room == 6 && !HasDash && Mathf.Abs(player.Position.x - areas.Forest.pickup.transform.position.x) < 0.8f * H && p.y < 19.1f && p.y > 16.2f)
            {
                session.Player.LearnDash();
                areas.Forest.pickup.SetActive(false);
                SetDashPoint();
                hud.Tell("获得冲刺    按左 Shift 向前冲", 2.1f);
            }
            if (Riding) return;
            if (areas.Upper != null && areas.Upper.UpdateUpper(p))
            {
                City?.CancelCompanions();
                return;
            }
            if (Room >= DesertRoute.First)
            {
                areas.Party.Tick(session.Player);
                if (Room <= DesertRoute.Bottom) Desert.Tick(Room,p);
                return;
            }
            if (session.World.Has(Flag.F13Queen))
            {
                if (City == null && Room == 13 && p.y > 11.18f) Finished = true;
                City?.UpdateCity(p);
                areas.Rock?.Tick(Room,p);
            }
            // 过关后由 UpdateCity 内部驱动。过关前只更新已解锁的队友，不提前触发城市剧情。
            else City?.TickCompanions();
            if (areas.Upper == null && Room == 8 && p.y < 4.18f && p.x >= 83f && p.x < 89.7f && !Finished)
            {
                Finished = true;
                hud.Tell("已到 F09 入口    按 1 重新开始", 4f);
            }
            if (areas.Enemies.HitPlayer(player, hud)) ReturnToCheckpoint();
        }

        void LateUpdate()
        {
            if (!started || GameplayBlocked || map?.IsOpen == true) return;
            if (!SaveGame.AutoSave(session, out var error))
            {
                Debug.LogWarning(error);
                hud.Tell(error);
            }
            cameraManager.Tick();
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
