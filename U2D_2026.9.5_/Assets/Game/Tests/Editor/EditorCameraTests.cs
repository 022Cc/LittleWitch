using LittleWitch.Game.Config;
using NUnit.Framework;
using SpellPractice;
using UnityEngine;

namespace LittleWitch.Tests
{
    public class EditorCameraTests
    {
        WorldCameraMotion motion;
        float dt;

        Vector2 Frame(float x,float y,float vx=0,float vy=0,bool ground=true,
            bool grip=false,bool kick=false,float? center=null,bool snap=false)
        {
            var aim = motion.Aim(new Vector2(x,y),new Vector2(vx,vy),ground,grip,kick,center,dt,snap);
            return motion.Follow(aim,aim,dt,snap,false);
        }

        void StartAt(int rate,float x=0,float y=0)
        {
            motion = new WorldCameraMotion(ConfigCamera.Values.Defaults,4.8f);
            dt = 1f/rate;
            Frame(x,y,snap:true);
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void AnticipatesContinuousRunWithoutWhippingOnTap(int rate)
        {
            StartAt(rate);
            float x = 0;
            Vector2 view = default;
            for (int i=0;i<rate;i++) view = Frame(x+=4.8f*dt,0,4.8f);
            Assert.That(view.x-x,Is.InRange(.48f,.9f));
            var before = view;
            for (int i=0;i<rate/20;i++) view = Frame(x-=4.8f*dt,0,-4.8f);
            Assert.Greater(view.x,x);
            Assert.Less(Mathf.Abs(before.x-view.x),.24f);
            for (int i=0;i<rate;i++) view = Frame(x-=4.8f*dt,0,-4.8f);
            Assert.That(x-view.x,Is.InRange(.48f,.9f));
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void ShortHopKeepsGroundBaselineWhileLongFallLooksDown(int rate)
        {
            StartAt(rate);
            var start = Frame(0,0);
            for (int i=1;i<=rate/2;i++)
            {
                float t = i*dt*2;
                float height = 2.4f*t*(1-t);
                var view = Frame(0,-height,0,4.8f*(1-2*t),false);
                Assert.AreEqual(start.y,view.y,.002f);
            }
            Frame(0,0);
            float distance = 0;
            Vector2 falling = default;
            for (int i=1;i<=rate/2;i++)
            {
                float t = i*dt;
                distance = 11.02f*t*t;
                falling = Frame(0,distance,0,-22.04f*t,false);
            }
            Assert.Greater(falling.y-distance,.25f);
            Assert.Less(falling.y-distance,1f);
            for (int i=0;i<rate;i++) falling = Frame(0,distance);
            Assert.AreEqual(start.y,falling.y-distance,.01f);
        }

        [Test]
        public void AlternatingWallJumpsKeepShaftCenteredAndShowSpaceAbove()
        {
            const float center = 241.3f;
            StartAt(60,center,9);
            Vector2 last = default;
            for (int i=0;i<120;i++)
            {
                int side = (i/20)%2==0 ? 1 : -1;
                float x = center+side*(.8f-.08f*(i%20));
                float y = 9-i*.035f;
                last = Frame(x,y,-side*4.8f,2.1f,false,i%20==0,true,center);
                Assert.AreEqual(center,last.x,.0001f);
            }
            Assert.Greater(9-119*.035f-last.y,1.15f);
        }

        [Test]
        public void PauseAndSnapDoNotCarryMomentumOrPreviousGuide()
        {
            StartAt(50);
            var p = Frame(6,1,4.8f);
            var paused = motion.Follow(Vector2.zero,Vector2.right,0,false,false);
            Assert.AreEqual(p,paused);
            var snap = Frame(28,55,snap:true);
            Assert.AreEqual(28,snap.x);
            Assert.AreEqual(55-ConfigCamera.Values.Defaults.GroundHeight,snap.y,.001f);
            Assert.AreEqual(snap,Frame(28,55));
            var target = new Vector2(40,24);
            Assert.AreEqual(target,motion.Follow(snap,target,dt,true,false));
            Assert.AreEqual(target,motion.Follow(snap,target,dt,false,false));
        }

        [Test]
        public void InvalidSettingsStayFinite()
        {
            var c = ConfigCamera.Values.Defaults;
            c.TurnTime = 0;
            c.RunLead = float.NaN;
            c.GroundHeight = float.NegativeInfinity;
            c.DeadWidth = -10;
            var clean = ConfigCamera.Values.Validate(c);
            Assert.Greater(clean.TurnTime,0);
            Assert.AreEqual(ConfigCamera.Values.Defaults.RunLead,clean.RunLead);
            Assert.AreEqual(ConfigCamera.Values.Defaults.GroundHeight,clean.GroundHeight);
            Assert.AreEqual(0,clean.DeadWidth);
        }
    }
}
