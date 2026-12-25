using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World.Region.City;
using LittleWitch.Game.World.Region.Forest;
using NUnit.Framework;
using UnityEngine;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Tests
{
    internal sealed class PlayerLiftTests
    {
        [TestCase(ForestUpper.UpperY, ForestUpper.LowerY, .10f, 56)]
        [TestCase(ForestUpper.QueenFloor, 16f, .10f, 66)]
        [TestCase(18.1f, 24.1f, .10f, 66)]
        [TestCase(CityLift.TownTop, CityLift.TownBottom, .12f, 165)]
        public void RiderStaysOnDeckInBothDirections(float top, float bottom, float depth, int steps)
        {
            foreach (bool down in new[] { true, false })
            {
                var from = new Vector2(10, -(down ? top : bottom) * H);
                var to = new Vector2(10, -(down ? bottom : top) * H);
                float startX = from.x + (down ? .8f : -.8f) * H;
                const float dt = .02f;
                var previous = from - Vector2.up * (depth * H);
                var rider = new Vector2(startX, from.y + FootOffset + .015f);
                for (int i = 0; i <= steps; i++)
                {
                    var (car, centerX) = PlayerLift.Targets(from, to, depth * H, startX, (float)i / steps);
                    var velocity = (car - previous) / dt;
                    var contact = new PlayerMotor.Contacts();
                    contact.AddVertical(1, velocity.y);
                    rider += contact.Limit(new Vector2((centerX - rider.x) / dt, 0), velocity) * dt;
                    float surface = car.y + depth * H;
                    Assert.AreEqual(.015f, rider.y - FootOffset - surface, .00005f);
                    Assert.GreaterOrEqual((car.y - previous.y) * (down ? -1 : 1), -.00001f);
                    if (i == 0) Assert.AreEqual(startX, rider.x, .00001f);
                    if (i * 3 >= steps) Assert.AreEqual(car.x, rider.x, .00001f);
                    if (i == steps) Assert.AreEqual(to.y, surface, .00001f);
                    previous = car;
                }
            }
        }

        [TestCase(-4f)]
        [TestCase(0f)]
        [TestCase(4f)]
        public void WallAndDeckLimitOnlyInwardRelativeMotion(float speed)
        {
            var contacts = new PlayerMotor.Contacts();
            var box = new Bounds(Vector3.zero, Vector3.one);
            contacts.AddSide(-1, box, box, false);
            contacts.AddVertical(1, speed);
            var carrier = new Vector2(0, speed);
            Assert.AreEqual(carrier, contacts.Limit(new Vector2(3, -2), carrier));
            Assert.AreEqual(new Vector2(-3, speed + 2), contacts.Limit(new Vector2(-3, 2), carrier));
            Assert.AreEqual(new Vector2(0, speed), contacts.Limit(Vector2.right, carrier));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LandingFloorStopsDownwardTravelRegardlessOfContactOrder(bool floorFirst)
        {
            var contacts = new PlayerMotor.Contacts();
            contacts.AddVertical(1, floorFirst ? 0 : -2);
            contacts.AddVertical(1, floorFirst ? -2 : 0);
            Assert.AreEqual(Vector2.right, contacts.Limit(Vector2.right, Vector2.down * 2));
            Assert.AreEqual(Vector2.up, contacts.Limit(Vector2.up));
        }

        [Test]
        public void MovingWallAndCeilingUseTheirOwnVelocities()
        {
            var contacts = new PlayerMotor.Contacts();
            var box = new Bounds(Vector3.zero, Vector3.one);
            contacts.AddSide(1, box, box, false, 2);
            contacts.AddVertical(-1, -3);
            Assert.AreEqual(new Vector2(2, -3), contacts.Limit(Vector2.zero));
            Assert.AreEqual(new Vector2(4, -5), contacts.Limit(new Vector2(4, -5)));
        }

#if UNITY_EDITOR
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void TravelKeepsContactPolicyAndCancellationRestoresParking(bool parkedSolid, bool alreadyIgnored)
        {
            var rider = new GameObject("Rider");
            var car = new GameObject("Car");
            var floor = new GameObject("Floor");
            try
            {
                var body = rider.AddComponent<Rigidbody2D>();
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                var hitbox = rider.AddComponent<BoxCollider2D>();
                var motor = car.AddComponent<Rigidbody2D>();
                motor.bodyType = RigidbodyType2D.Kinematic;
                motor.position = new Vector2(0, -.1f);
                var deck = car.AddComponent<BoxCollider2D>();
                deck.size = new Vector2(2, .2f);
                body.position = new Vector2(0, .515f);
                var ground = floor.AddComponent<BoxCollider2D>();
                floor.transform.position = Vector3.down * 2;
                deck.enabled = parkedSolid;
                if (alreadyIgnored) Physics2D.IgnoreCollision(hitbox, deck);
                var ride = new PlayerLift(body, new PlayerMotor(body, hitbox, ConfigPlayer.Values.Defaults));
                ride.Begin(motor, Vector2.zero, Vector2.up, .1f, 1f, true);
                Assert.AreEqual(body.interpolation, motor.interpolation);
                Assert.IsFalse(ride.Step(.02f));
                Assert.AreEqual(Mathf.SmoothStep(0f, 1f, .02f) / .02f, body.velocity.y, .00001f);
                Assert.IsTrue(deck.enabled);
                Assert.AreEqual(alreadyIgnored, Physics2D.GetIgnoreCollision(hitbox, deck));
                Assert.IsFalse(Physics2D.GetIgnoreCollision(hitbox, ground));
                ride.Cancel();
                Assert.IsFalse(ride.Active);
                Assert.AreEqual(Vector2.zero, body.velocity);
                Assert.AreEqual(parkedSolid, deck.enabled);
                if (parkedSolid) Assert.AreEqual(alreadyIgnored, Physics2D.GetIgnoreCollision(hitbox, deck));
            }
            finally
            {
                Object.DestroyImmediate(rider);
                Object.DestroyImmediate(car);
                Object.DestroyImmediate(floor);
            }
        }
#endif
    }
}
