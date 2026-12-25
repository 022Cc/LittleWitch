using System;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.Manager.Camera;
using LittleWitch.Game.World.Room;
using UnityEngine;
using StreamingController = LittleWitch.Game.World.Streaming.StreamingController;

namespace LittleWitch.Game.World.Checkpoint
{
    internal sealed class CheckpointRespawn
    {
        readonly StreamingController streaming;
        readonly Rigidbody2D body;
        readonly PlayerController player;
        readonly RoomTracker rooms;
        readonly WorldAreas areas;
        readonly CameraManager cameraManager;
        readonly Action onPlaced;
        Action arriving;
        internal bool Waiting => arriving != null;

        internal CheckpointRespawn(StreamingController streaming, Rigidbody2D body, PlayerController player,
            RoomTracker rooms, WorldAreas areas, CameraManager cameraManager, Action onPlaced)
        {
            this.streaming = streaming;
            this.body = body;
            this.player = player;
            this.rooms = rooms;
            this.areas = areas;
            this.cameraManager = cameraManager;
            this.onPlaced = onPlaced;
        }

        internal void ResetPosition(Vector2 p)
        {
            areas.Upper?.ResetUpper(p);
            areas.City?.ResetCityPosition(p);
            if (areas.City == null) areas.Party?.Reset(rooms, false);
        }

        internal void MovePlayer(Vector2 p)
        {
            body.position = rooms.Feet(p.x, p.y);
            body.transform.position = body.position;
        }

        internal void Place(Vector2 p)
        {
            ResetPosition(p);
            player.ResetPractice();
            MovePlayer(p);
            onPlaced();
            areas.Enemies.Respawn();
            rooms.UpdateRoom();
            cameraManager.Tick(snap:true);
        }

        internal bool AwaitArea(int room, Action action)
        {
            if (streaming == null || streaming.Ready(room)) return false;
            if (arriving != null) return true;
            player.CancelRest();
            arriving = action;
            streaming.Destination = room;
            body.simulated = false;
            areas.Party.Cancel();
            return true;
        }

        internal bool Poll()
        {
            if (!Waiting) return false;
            if (!streaming.Ready(streaming.Destination.Value)) return true;
            var enter = arriving;
            Cancel();
            body.simulated = true;
            enter();
            return true;
        }

        internal void Cancel()
        {
            if (!Waiting) return;
            arriving = null;
            streaming.Destination = null;
        }
    }
}
