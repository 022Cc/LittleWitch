using NUnit.Framework;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Entity.Player;
using UnityEngine;
using static LittleWitch.Game.Entity.Player.PlayerController;

namespace LittleWitch.Tests
{
    public class EditorPlayerMovementTests
    {
        const float Step = .02f;

        [TestCase(1,false)]
        [TestCase(-1,false)]
        [TestCase(1,true)]
        [TestCase(-1,true)]
        public void WallBlocksOnlyInwardSpeedWithOrWithoutWallJump(int normal, bool climbable)
        {
            var contacts = new PlayerMotor.Contacts();
            var box = new Bounds(Vector3.zero,Vector3.one);
            contacts.AddSide(normal,box,box,climbable);
            Assert.AreEqual(climbable ? normal : 0,contacts.ClimbNormal);
            // 起步、持续走、靠墙起跳、下落和冲刺。
            foreach (Vector2 v in new[] { new Vector2(1.6f,0), new Vector2(3.2f,0),
                new Vector2(4.8f,7.49f), new Vector2(4.8f,-3), new Vector2(13.5f,0) })
            {
                var away = new Vector2(normal*v.x,v.y)*H;
                Assert.AreEqual(away,contacts.Limit(away));
                Assert.AreEqual(new Vector2(0,away.y),contacts.Limit(new Vector2(-away.x,away.y)));
            }
            var jump = new PlayerJump(ConfigPlayer.Values.Defaults);
            jump.Read(true,false,1,Step);
            int kick = jump.Prepare(Vector2.down,-normal,false,false,contacts.ClimbNormal,1,out _);
            Assert.AreEqual(climbable ? normal : 0,kick);
            if (climbable)
            {
                var velocity = jump.Kick(kick,Step);
                Assert.AreEqual(velocity,contacts.Limit(velocity));
            }
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void OpposingContactsBlockBothDirectionsForOneStep(int first)
        {
            var contacts = new PlayerMotor.Contacts();
            var box = new Bounds(Vector3.zero,Vector3.one);
            contacts.AddSide(first,box,box,true);
            contacts.AddSide(-first,box,box,false);
            Assert.AreEqual(first,contacts.ClimbNormal);
            Assert.AreEqual(0f,contacts.Limit(Vector2.left).x);
            Assert.AreEqual(0f,contacts.Limit(Vector2.right).x);
            contacts = default;
            Assert.AreEqual(Vector2.left,contacts.Limit(Vector2.left));
            Assert.AreEqual(Vector2.right,contacts.Limit(Vector2.right));
        }

        [Test]
        public void PassingWallCornersAndShallowNormalsDoNotBlockOrGrantGrip()
        {
            var contacts = new PlayerMotor.Contacts();
            var player = new Bounds(Vector3.zero,Vector3.one);
            contacts.AddSide(1,player,new Bounds(Vector3.down,Vector3.one),true);
            contacts.AddSide(-1,player,new Bounds(Vector3.up,Vector3.one),true);
            contacts.AddSide(.5f,player,player,true);
            Assert.AreEqual(0,contacts.ClimbNormal);
            Assert.AreEqual(Vector2.left,contacts.Limit(Vector2.left));
            Assert.AreEqual(Vector2.right,contacts.Limit(Vector2.right));
        }

        [TestCase(1,50)]
        [TestCase(-1,50)]
        [TestCase(1,60)]
        [TestCase(-1,120)]
        public void HoldingWallDoesNotInjectHorizontalSpeed(int normal,int rate)
        {
            var jump = new PlayerJump(ConfigPlayer.Values.Defaults);
            float dt = 1f/rate;
            Vector2 v = new(-normal * 4.8f * H,-3f * H);
            float x = 0, y = 0;
            for (int i = 0; i < rate*3; i++)
            {
                jump.Prepare(v,-normal,false,false,normal,i*dt,out _);
                v.x = jump.Steer(v.x,-normal*4.8f*H,dt);
                v.y = jump.Vertical(y,v.y,false,false,false,dt);
                x += v.x * dt;
                y += v.y * dt;
            }
            Assert.AreEqual(normal,jump.Grip);
            Assert.AreEqual(0f,x);
            Assert.AreEqual(-2.4f,y/H,.0001f);
            jump.Prepare(v,0,false,false,normal,3f,out _);
            Assert.IsFalse(jump.OnWall);
            Assert.Less(jump.Vertical(y,v.y,false,false,false,dt),v.y);
        }

        [Test]
        public void OnlyFlushStackedWallFacesAreInternalEdges()
        {
            Bounds Wall(float x,float top,float bottom) =>
                new(new Vector3(x,-(top+bottom)*.5f,0)*H,new Vector3(.65f,bottom-top,1)*H);
            var lower = Wall(239.925f,2.60f,10.92f);
            Assert.IsTrue(PlayerMotor.Joined(lower,Wall(239.925f,1.55f,2.60f)));
            Assert.IsFalse(PlayerMotor.Joined(lower,Wall(239.80f,1.55f,2.60f)));
            Assert.IsFalse(PlayerMotor.Joined(lower,Wall(239.925f,1.55f,2.58f)));
        }

        [Test]
        public void WallContactDoesNotCancelAscentOrEnableClimbing()
        {
            var jump = new PlayerJump(ConfigPlayer.Values.Defaults);
            jump.Prepare(Vector2.up,-1,false,false,1,0,out _);
            float up = jump.Vertical(0,3*H,false,false,true,Step);
            Assert.Greater(up,0);
            Assert.Less(up,3*H);
            float down = jump.Vertical(0,0,false,false,true,Step);
            Assert.AreEqual(-.8f*H,down,.00001f);
        }

        [Test]
        public void WallKickNeedsAnotherSideOrLandingAndHonorsEarlyTurn()
        {
            var jump = new PlayerJump(ConfigPlayer.Values.Defaults);
            jump.Prepare(Vector2.zero,-1,false,false,1,1,out _);
            jump.Read(true,false,1.04f,Step);
            int kick = jump.Prepare(Vector2.right,1,false,false,0,1.06f,out bool ground);
            Assert.AreEqual(1,kick);
            Assert.IsFalse(ground);
            Vector2 v = jump.Kick(kick,Step);
            Assert.AreEqual(5.5f,v.x/H,.0001f);
            Assert.AreEqual(6.89956f,v.y/H,.0001f);
            Assert.IsTrue(jump.FromWall);
            jump.End(); // 空中闪避和同侧接缝都不能刷新蹬墙
            jump.Read(true,false,1.28f,Step);
            Assert.AreEqual(0,jump.Prepare(Vector2.left,-1,false,false,1,1.3f,out _));
            jump.Read(true,false,1.6f,Step);
            Assert.AreEqual(-1,jump.Prepare(Vector2.right,1,false,false,-1,1.62f,out _));
            jump.Kick(-1,Step);
            jump.Prepare(Vector2.zero,0,true,false,0,2,out _);
            Assert.IsFalse(jump.FromWall);
            jump.Read(true,false,2.3f,Step);
            Assert.AreEqual(-1,jump.Prepare(Vector2.right,1,false,false,-1,2.32f,out _));
        }

        [Test]
        public void ReverseBrakesForSixPhysicsStepsBeforeMovingBack()
        {
            var jump = new PlayerJump(ConfigPlayer.Values.Defaults);
            float x = jump.Kick(1,Step).x;
            float target = -4.8f*H;
            for (int i=1;i<=6;i++)
            {
                x = jump.Steer(x,target,Step);
                Assert.AreEqual(5.5f*(6-i)/6,x/H,.0001f);
            }
            Assert.AreEqual(target,jump.Steer(x,target,Step));
        }

        [Test]
        public void DropConsumesPendingJumpAndCoyoteButOrdinaryJumpsStillBuffer()
        {
            var jump = new PlayerJump(ConfigPlayer.Values.Defaults);
            jump.Prepare(Vector2.zero,0,true,false,0,0,out _);
            jump.Read(true,false,.01f,Step);
            jump.End(true);
            jump.Prepare(Vector2.zero,0,false,false,0,.02f,out bool dropped);
            Assert.IsFalse(dropped);
            jump.Prepare(Vector2.zero,0,true,false,0,.04f,out bool buffered);
            Assert.IsFalse(buffered);
            jump.Read(true,false,.06f,Step);
            jump.Prepare(Vector2.zero,0,false,false,0,.08f,out bool coyote);
            Assert.IsTrue(coyote);
            jump.End();
            jump.Read(true,false,.40f,Step);
            jump.Prepare(Vector2.down,0,true,false,0,.48f,out bool normal);
            Assert.IsTrue(normal);
        }

        [TestCase("Platform",true,true,true)]
        [TestCase("thin  (39.5, 0.05)",true,true,true)]
        [TestCase("Bridge  (111.45, 16)",true,true,false)]
        [TestCase("car  (185.72, 12.78)",false,true,false)]
        [TestCase("Platform",false,true,false)]
        [TestCase("thin",true,false,false)]
        [TestCase("bottomPlate",true,true,false)]
        [TestCase("Lock",true,true,false)]
        public void DropOnlyThroughOrdinaryStaticOneWay(string name,bool stationary,bool oneWay,bool expected)
        {
            Assert.AreEqual(expected,PlayerPlatformDrop.Ordinary(name,stationary,oneWay));
        }

        [TestCase(1f, 0f, true)]
        [TestCase(.75f, -.12f, true)]
        [TestCase(.75f, .12f, true)]
        [TestCase(.749f, 0f, false)]
        [TestCase(1f, .121f, false)]
        [TestCase(1f, -.121f, false)]
        [TestCase(-1f, 0f, false)]
        public void SlamRequiresAnUpwardContactNearTheFeet(float normalY, float gap, bool expected)
        {
            Assert.AreEqual(expected, PlayerSlam.IsImpact(normalY, gap));
        }

        [TestCase(.12f)]
        [TestCase(.14f)]
        public void RestoreCollisionBeforeLandingOneLevelBelow(float thickness)
        {
            var platform = new Bounds(Vector3.down*(thickness*.5f*H),new Vector3(2*H,thickness*H,0));
            Bounds PlayerAt(float feet,float x = 0) =>
                new(new Vector3(x*H,feet*H+BodyHeight*.5f,0),new Vector3(BodyWidth,BodyHeight,0));
            Assert.IsFalse(PlayerPlatformDrop.Cleared(PlayerAt(.011f),platform));
            Assert.IsFalse(PlayerPlatformDrop.Cleared(PlayerAt(-.80f),platform));
            Assert.IsTrue(PlayerPlatformDrop.Cleared(PlayerAt(-1.05f+.011f),platform));
            Assert.IsTrue(PlayerPlatformDrop.Cleared(PlayerAt(-.22f,1.3f),platform));
        }
    }
}
