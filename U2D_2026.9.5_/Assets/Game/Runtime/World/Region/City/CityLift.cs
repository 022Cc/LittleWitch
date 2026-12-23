using LittleWitch.Game.Entity.Companion;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.Forest;
using LittleWitch.Game.World.Room;
using UnityEngine;
using static LittleWitch.Game.World.Room.RoomTracker;
using UnityEngine.InputSystem;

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
        public bool Riding => activeCar != null;
        public bool InTown => townCar && activeCar == townCar;
        public bool Descending => descending;
        public bool SelectShaft { private get; set; }
        public const float TownCarX = 187.05f, TownTop = 12.78f, TownBottom = 29.74f;
        float rideTime;
        Rigidbody2D activeCar;
        bool descending;
        float fromY, toY, startX, carX;

        public CityLift(RoomTracker rooms, PlayerController player, CompanionParty party)
        {
            this.rooms = rooms;
            this.player = player;
            this.party = party;
            body = player.GetComponent<Rigidbody2D>();
        }

        internal void Forest(WorldAreaData area, ForestUpper upper)
        {
            upperArea = upper;
            queenCar = area ? area.queenCar : null;
            pathCar = area ? area.pathCar : null;
            var p = rooms.MapPosition;
            SetCar(queenCar, p.y < 13f);
            SetCar(pathCar, p.y < 20f);
        }

        internal void Town(WorldAreaData area)
        {
            townCar = area ? area.townCar : null;
            var p = rooms.MapPosition;
            SetCar(townCar, p.x < 181.8f || p.y < TownBottom - .1f);
        }

        public void OpenHatch() => SetCar(queenCar, true);

        public void Reset(Vector2 p)
        {
            activeCar = null;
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
            float y = queen ? (up ? 9.34f : 16f) : (up ? 18.10f : 24.10f);
            car.position = rooms.Point(queen ? 108.13168f : 86.8f, y + .1f);
            car.GetComponent<BoxCollider2D>().enabled = up;
            if (queen) car.gameObject.SetActive(cleared);
        }

        bool leaveCityLift;
        public bool StepCityLift(Vector2 p)
        {
            if (!cleared) return false;
            if (!activeCar)
            {
                if (upperArea?.Riding == true) return false;
                bool queen = Room == 13 || Room == 14;
                bool town = Branches && Room >= 25 && Room <= 27;
                if (!queen && Room != 15 && !town) return false;
                var car = town ? townCar : queen ? queenCar : pathCar;
                carX = town ? TownCarX : queen ? 108.13168f : 86.80f;
                float upper = town ? TownTop : queen ? 9.34f : 18.10f;
                float lower = town ? TownBottom : queen ? 16 : 24.10f;
                float dx = Mathf.Abs(p.x - carX);
                if (dx > 1.46f) leaveCityLift = false;
                if (dx > (queen ? .78f : .94f) || Mathf.Abs(body.velocity.y) > .07f || player.Dodging) return false;
                bool onTop = Mathf.Abs(p.y - upper) < .066f;
                if (!onTop && Mathf.Abs(p.y - lower) > .066f) return false;
                // Walk across the F14 meeting point freely. Up requests the ride back.
                var kb = Keyboard.current;
                var pad = Gamepad.current;
                bool up = (kb != null && (kb.wKey.isPressed || kb.upArrowKey.isPressed)) ||
                    (pad != null && (pad.dpad.up.isPressed || pad.leftStick.y.ReadValue() > .6f));
                if (town)
                {
                    if (onTop ? !SelectShaft && !player.Input.Down : !up) return false;
                    SelectShaft = false;
                }
                else if ((leaveCityLift || (queen && !onTop)) && !up) return false;
                if (onTop && !car.GetComponent<BoxCollider2D>().enabled) return false;
                descending = onTop;
                fromY = onTop ? upper : lower;
                toY = onTop ? lower : upper;
                startX = p.x;
                activeCar = car;
                rideTime = 0;
                player.StopForLift();
                party.Cancel();
            }
            rideTime += Time.fixedDeltaTime;
            bool inTown = activeCar == townCar;
            float t = Mathf.Clamp01(rideTime / (inTown ? 3.3f : 1.32f));
            float y = Mathf.SmoothStep(fromY, toY, t);
            activeCar.MovePosition(rooms.Point(carX, y + (inTown ? .12f : .10f)));
            body.position = rooms.Feet(Mathf.SmoothStep(startX, carX, t * 3), y);
            body.velocity = Vector2.zero;
            if (t >= 1)
            {
                SetCar(activeCar, !descending);
                activeCar = null;
                leaveCityLift = true;
            }
            return true;
        }
    }
}
