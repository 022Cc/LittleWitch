using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Save;
using LittleWitch.Game.UI.HUD;
using LittleWitch.Game.UI.Map;
using LittleWitch.Game.World.Checkpoint;
using LittleWitch.Game.World.Region.Desert;
using LittleWitch.Game.World.Region.Rock;
using LittleWitch.Game.World.Room;
using UnityEngine;
using UnityEngine.InputSystem;
using static LittleWitch.Game.Data.Model.ModelWorld;
using static LittleWitch.Game.World.WorldController;

namespace LittleWitch.Game.World
{
    internal sealed class WorldDebug
    {
        readonly CoreSession session;
        readonly RoomTracker rooms;
        readonly WorldAreas areas;
        readonly CheckpointController checkpoint;
        readonly CheckpointRespawn respawn;
        readonly HUDController hud;
        readonly MapController map;

        internal WorldDebug(CoreSession session, RoomTracker rooms, WorldAreas areas, CheckpointController checkpoint,
            CheckpointRespawn respawn, HUDController hud, MapController map)
        {
            this.session = session;
            this.rooms = rooms;
            this.areas = areas;
            this.checkpoint = checkpoint;
            this.respawn = respawn;
            this.hud = hud;
            this.map = map;
        }

        internal void DebugPractice()
        {
            if (!Application.isEditor || respawn.Waiting) return;
            if (respawn.AwaitArea(14, DebugPractice)) return;
            DebugRoom(14);
            areas.City.DebugHeavyPractice();
        }

        internal void DebugRoom(int room)
        {
            if (respawn.Waiting || room < 1 || room > rooms.Count) return;
            map?.CloseMap();
            SelectRoom(room);
        }

        internal void DebugLearnSkills()
        {
            if (!Application.isEditor) return;
            SaveGame.MarkDebug();
            session.Player.LearnDash();
            session.Player.LearnSlam();
            if (areas.Forest) areas.Forest.pickup.SetActive(false);
            if (areas.Rock != null) areas.Rock.LearnWallJump();
            else session.Player.LearnWallJump();
            areas.Desert?.ApplyProgress();
        }

        void ResetProgress()
        {
            SaveGame.MarkDebug();
            session.Reset();
            areas.Rock?.ApplyProgress();
            areas.Desert?.ApplyProgress();
            areas.City?.ApplyProgress();
            areas.Upper?.ApplyProgress();
        }

        internal void SelectStart(int i)
        {
            if (respawn.AwaitArea(1, () => SelectStart(i))) return;
            // 1–8 start in the named room. 9 goes back to F03 after unlocking the dash.
            ResetProgress();
            if (i >= 6) session.Player.LearnDash();
            areas.Forest.pickup.SetActive(!session.Player.Dash);
            if (i != 0) session.World.Set(Flag.F02Saved);
            checkpoint.Trial(i == 8 ? 3 : i + 1, Starts[i]);
            respawn.Place(checkpoint.Position);
            hud.Tell(i == 0 ? "从出生点重新开始" : "测试起点  /  " + (session.Player.Dash ? "已获得冲刺" : "未获得冲刺"), 1.1f);
        }

        void SelectRoom(int room, bool junction = false)
        {
            if (respawn.AwaitArea(room, () => SelectRoom(room, junction))) return;
            if (room < 9) { SelectStart(room - 1); return; }
            ResetProgress();
            session.Player.LearnDash();
            session.World.Set(Flag.F02Saved);
            if (areas.Forest) areas.Forest.pickup.SetActive(false);
            if (room <= 13)
            {
                respawn.Place(areas.Upper.StartAt(room));
                hud.Tell($"从 F{room:00} 开始    已获得冲刺", .9f);
                return;
            }
            areas.Upper?.ClearBoss();
            session.World.Set(Flag.F12Rested);
            session.World.Set(Flag.F13Queen);
            if (room > DesertRoute.Bottom)
            {
                checkpoint.Set(rooms.Id(room), "Trial", rooms.Bounds(room - 1).center);
                respawn.Place(checkpoint.Position);
                return;
            }
            if (room >= DesertRoute.First)
            {
                session.World.Set(Flag.C03Saved);
                session.World.Set(Flag.F14Bridge);
                session.Player.RecruitCompanion();
                areas.City?.StartAt(21);
                var start = DesertRoute.Rooms[room-DesertRoute.First].start;
                if (room == DesertRoute.Bottom) areas.Desert.OpenWell();
                checkpoint.Trial(room,start);
                respawn.Place(start);
                hud.Tell(rooms.Id(room) + "    已有冲刺和远射",1);
                return;
            }
            if (room >= RockRoute.First)
            {
                areas.City.StartAt(25);
                bool learned = junction || room >= RockEast.Passage;
                var start = junction ? RockEast.Junction : RockRoute.Rooms[room-RockRoute.First].start;
                if (learned)
                {
                    areas.Rock.LearnWallJump();
                    checkpoint.Set(rooms.Id(room), junction ? "Junction" : "Trial", start);
                }
                else checkpoint.Set("R01", "Rest", RockRoute.Save);
                respawn.Place(start);
                hud.Tell(rooms.Id(room) + (learned ? "    已有蹬墙跳和远射" : "    向井底找蹬墙跳"),1);
                return;
            }
            respawn.Place(areas.City.StartAt(room));
            areas.City.Lift.SelectShaft = room == 26;
            hud.Tell($"{rooms.Id(room)}    已有远射    点按 E 自动攻击，长按瞄准", 1.5f);
        }

        internal bool ReadRoomKeys()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                bool junction = (rooms.Count >= RockEast.Ladder) && kb.tKey.wasPressedThisFrame;
                int select = areas.Desert != null && kb.uKey.wasPressedThisFrame ? DesertRoute.First :
                    areas.Desert != null && kb.iKey.wasPressedThisFrame ? DesertRoute.Well :
                    areas.Desert != null && kb.oKey.wasPressedThisFrame ? DesertRoute.Bottom :
                    junction ? RockRoute.Well :
                    (rooms.Count >= RockEast.Ladder) && kb.yKey.wasPressedThisFrame ? RockEast.Chain :
                    (rooms.Count >= RockRoute.First) && kb.kKey.wasPressedThisFrame ? RockRoute.First :
                    (rooms.Count >= RockRoute.First) && kb.lKey.wasPressedThisFrame ? RockRoute.Bottom :
                    areas.Party != null && kb.fKey.wasPressedThisFrame ? 14 :
                    areas.Party != null && kb.gKey.wasPressedThisFrame ? 16 :
                    areas.Party != null && kb.cKey.wasPressedThisFrame ? 19 :
                    map != null && kb.vKey.wasPressedThisFrame ? 20 :
                    map != null && kb.mKey.wasPressedThisFrame ? 23 :
                    map != null && kb.nKey.wasPressedThisFrame ? 24 :
                    kb.digit0Key.wasPressedThisFrame ? 9 :
                    kb.pKey.wasPressedThisFrame ? 12 : kb.bKey.wasPressedThisFrame ? 13 :
                    kb.pageDownKey.wasPressedThisFrame ? Mathf.Min(rooms.Room + 1, rooms.Count) :
                    kb.pageUpKey.wasPressedThisFrame ? Mathf.Max(rooms.Room - 1, 1) : 0;
                if (select > 0)
                {
                    SelectRoom(select,junction);
                    return true;
                }
            }
            return false;
        }
    }
}
