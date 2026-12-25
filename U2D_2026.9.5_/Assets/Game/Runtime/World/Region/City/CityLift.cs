using LittleWitch.Game.Entity.Companion;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.Forest;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.World.Room.RoomTracker;
using LittleWitch.Game.Entity.Interaction;

namespace LittleWitch.Game.World.Region.City
{
    internal sealed class CityLift
    {
        readonly RoomTracker rooms;
        ForestUpper upperArea;
        readonly CompanionParty party;
        readonly PlayerController player;
        readonly Rigidbody2D body;
        Rigidbody2D queenCar, pathCar, townCar;
        int Room => rooms.Room;
        bool Branches => townCar != null;
        bool cleared => rooms.World.Has(LittleWitch.Game.Data.Model.ModelWorld.Flag.F13Queen);
        public bool Riding => player.Lift.Active && (InTown || player.Lift.Car == queenCar || player.Lift.Car == pathCar);
        public bool InTown => townCar && player.Lift.Car == townCar;
        public bool Descending => descending;
        public bool SelectShaft { private get; set; }
        public const float TownCarX = 187.05f, TownTop = 12.78f, TownBottom = 29.74f;
        bool descending;

        public CityLift(RoomTracker rooms, PlayerController player, CompanionParty party)
        {
            this.rooms = rooms;
            this.player = player;
            this.party = party;
            body = player.GetComponent<Rigidbody2D>();
        }

        internal void Forest(WorldAreaData area, ForestUpper upper)
        {
            if (!area && Riding && !InTown) player.Lift.Cancel();
            upperArea = upper;
            queenCar = area ? area.queenCar : null;
            pathCar = area ? area.pathCar : null;
            var p = rooms.MapPosition;
            SetCar(queenCar, p.y < 13f);
            SetCar(pathCar, p.y < 20f);
        }

        internal void Town(WorldAreaData area)
        {
            if (!area && InTown) player.Lift.Cancel();
            townCar = area ? area.townCar : null;
            var p = rooms.MapPosition;
            SetCar(townCar, p.x < 181.8f || p.y < TownBottom - .1f);
        }

        public void OpenHatch() => SetCar(queenCar, true);

        public void Reset(Vector2 p)
        {
            if (Riding) player.Lift.Cancel();
            leaveCityLift = false;
            SetCar(queenCar, p.y < 13f);
            SetCar(pathCar, p.y < 20f);
            SelectShaft = false;
            if (Branches) SetCar(townCar, p.x < 181.8f || p.y < TownBottom - .1f);
        }

        public void Recall(Vector2 p)
        {
            // Both landings can recall the car if entered from a different room.
            if (Mathf.Abs(p.x - TownCarX) > 4f) return;
            if (Room == 25 && p.y <= TownTop + .05f && townCar.position.y < rooms.Point(TownCarX, TownTop + 1).y)
                SetCar(townCar, true);
            if (Room == 27 && p.y >= TownBottom - .05f && townCar.position.y > rooms.Point(TownCarX, TownBottom - 1).y)
                SetCar(townCar, false);
        }

        // A parked car never adds another collision edge on top of the lower floor.
        void SetCar(Rigidbody2D car, bool up)
        {
            if (!car) return;
            if (car == townCar)
            {
                car.position = rooms.Point(TownCarX, (up ? TownTop : TownBottom) + .12f);
                return;
            }
            bool queen = car == queenCar;
            float y = queen ? (up ? QueenTop : 16f) : (up ? 18.10f : 24.10f);
            car.position = rooms.Point(queen ? 108.13168f : 86.8f, y + .1f);
            car.GetComponent<BoxCollider2D>().enabled = up;
            if (queen) car.gameObject.SetActive(cleared);
        }

        bool leaveCityLift;
        float QueenTop => upperArea?.StageFloor ?? ForestUpper.QueenFloor;

        CityLanding.Entry Landing(Vector2 p, bool step, out CityLanding stop, out Rigidbody2D car, out bool top)
        {
            stop = new CityLanding(Room, QueenTop);
            car = stop.Town ? townCar : stop.Queen ? queenCar : stop.Path ? pathCar : null;
            top = false;
            if (!cleared || player.Lift.Active || !car || !car.gameObject.activeInHierarchy)
                return CityLanding.Entry.None;
            if (stop.Left(p))
            {
                if (step) leaveCityLift = false;
                return CityLanding.Entry.None;
            }
            return stop.Check(p, body.velocity.y, player.Dodging, car.GetComponent<BoxCollider2D>().enabled,
                leaveCityLift, SelectShaft, out top);
        }

        InteractionOption Option(CityLanding stop, Rigidbody2D car, bool top, CityLanding.Entry entry) =>
            CityLanding.Offer(car, Room, rooms.Point(stop.X, top ? stop.Top : stop.Bottom), entry, top);

        internal InteractionOption Prompt(Vector2 p)
        {
            var entry = Landing(p, false, out var stop, out var car, out bool top);
            return Option(stop, car, top, entry);
        }

        public bool StepCityLift(Vector2 p, in InteractionOption request)
        {
            if (!cleared) return false;
            if (!Riding)
            {
                var entry = Landing(p, true, out var stop, out var car, out bool top);
                if (entry == CityLanding.Entry.None) return false;
                if (entry != CityLanding.Entry.Automatic && !request.Same(Option(stop, car, top, entry)))
                    return false;
                if (stop.Town) SelectShaft = false;
                // 从别处走到下站时，先召回仍停在上站的梯板，首个物理步只走本次行程。
                else if (!top && car.GetComponent<BoxCollider2D>().enabled) SetCar(car, false);
                descending = top;
                player.StartLift(car, rooms.Point(stop.X, top ? stop.Top : stop.Bottom),
                    rooms.Point(stop.X, top ? stop.Bottom : stop.Top), (stop.Town ? .12f : .10f) * H,
                    stop.Town ? 3.3f : 1.32f, solidAtEnd: stop.Town || !top);
                party.Cancel();
            }
            if (player.Lift.Step(Time.fixedDeltaTime)) leaveCityLift = true;
            return true;
        }
    }
}
