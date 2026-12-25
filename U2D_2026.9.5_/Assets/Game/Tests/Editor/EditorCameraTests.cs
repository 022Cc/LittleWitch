using NUnit.Framework;
using LittleWitch.Game.Data.Config;
using LittleWitch.Game.Manager.Camera;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World.Room;
using UnityEngine;

namespace LittleWitch.Tests
{
    public class EditorCameraTests
    {
        CameraMotion motion;
        float dt;

        Vector2 Frame(float x,float y,int move=0,bool ground=true,bool snap=false,int look=0,bool dropping=false) =>
            motion.Follow(new Vector2(x,y),new Vector2Int(move,look),ground,dt,snap,dropping);

        void StartAt(int rate,float x=0,float y=0,ConfigCamera.Values? settings=null)
        {
            motion = new CameraMotion(settings ?? ConfigCamera.Values.Defaults);
            dt = 1f/rate;
            Frame(x,y,snap:true);
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void FlatRunAcrossFormerCameraTriggersHasTheSameTrajectory(int rate)
        {
            var c = ConfigCamera.Values.Defaults;
            // 出生点、越沟、过桥、进城、存档、井口使用同样的折返输入。
            foreach (float boundary in new[] {20f, 50f, 110.5f, 131.6f, 135.5f, 154.47f, 241.3f})
            {
                const float y = 18.08f;
                StartAt(rate,boundary+1,y);
                var baseline = new CameraMotion(c);
                baseline.Follow(Vector2.right,Vector2Int.zero,true,dt,true);
                for (int i=1;i<=rate*3;i++)
                {
                    int stop = rate*3/5, reverse = rate*3/2;
                    int move = i<=stop ? -1 : i<=reverse ? 0 : 1;
                    int steps = Mathf.Max(0,i-reverse)-Mathf.Min(i,stop);
                    float x = 1+4.8f*steps/rate;
                    var reference = baseline.Follow(new Vector2(x,0),new Vector2Int(move,0),true,dt,false);
                    var view = Frame(boundary+x,y,move);
                    Assert.AreEqual(reference.x,view.x-boundary,.0001f);
                    Assert.AreEqual(y-c.GroundHeight,view.y,.00001f);
                }
            }
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void AnticipatesContinuousRunWithoutWhippingOnTap(int rate)
        {
            var c = ConfigCamera.Values.Defaults;
            c.TurnTime = .24f;
            c.RunLead = .88f;
            c.DeadWidth = .2f;
            StartAt(rate,settings:c);
            float x = 0;
            Vector2 view = default;
            for (int i=0;i<rate;i++) view = Frame(x+=4.8f*dt,0,1);
            Assert.That(view.x-x,Is.InRange(.48f,.9f));
            var before = view;
            for (int i=0;i<rate/20;i++) view = Frame(x-=4.8f*dt,0,-1);
            Assert.Greater(view.x,x);
            Assert.Less(Mathf.Abs(before.x-view.x),.24f);
            for (int i=0;i<rate;i++) view = Frame(x-=4.8f*dt,0,-1);
            Assert.That(x-view.x,Is.InRange(.48f,.9f));
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void DeadZoneIgnoresTapsAndStopKeepsTheViewAhead(int rate)
        {
            StartAt(rate);
            for (int i=0;i<rate;i++)
            {
                int side = i%2 == 0 ? 1 : -1;
                Assert.AreEqual(0,Frame(.15f*side,0,side).x,.0001f);
            }
            float x = 0;
            Vector2 view = default;
            for (int i=0;i<2*rate;i++) view = Frame(x+=4.8f*dt,0,1);
            float atStop = view.x;
            for (int i=0;i<rate;i++) view = Frame(x,0);
            var c = ConfigCamera.Values.Defaults;
            Assert.AreEqual(c.RunLead-c.DeadWidth,view.x-x,.01f);
            Assert.Less(Mathf.Abs(view.x-atStop),.06f);
            // 反向挪动尚未触及另一边，镜头保持原构图。
            for (int i=0;i<rate;i++) Assert.AreEqual(view.x,Frame(x-.25f,0,-1).x,.001f);
        }

        [Test]
        public void MapBoundsNeverRevealSpaceBeyondEitherEdge()
        {
            const float left=6.5f, right=80f;
            Assert.AreEqual(left,CameraManager.BoundX(left-1,left,right));
            Assert.AreEqual(right,CameraManager.BoundX(right+1,left,right));
            Assert.AreEqual(30,CameraManager.BoundX(30,left,right));
            Assert.AreEqual(5,CameraManager.BoundX(0,6,4));
            float previous = left;
            for (int i=-100;i<=100;i++)
            {
                float x = left+i*.01f;
                float a = CameraManager.BoundX(x,left,right);
                float b = CameraManager.BoundX(right-i*.01f,left,right);
                Assert.That(a-previous,Is.InRange(0f,.01001f));
                Assert.AreEqual(a-left,right-b,.00001f);
                previous = a;
            }
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void SingleFocusAreaMovesOnlyByOverflowAndReversesAtOppositeEdge(int rate)
        {
            StartAt(rate);
            var c = ConfigCamera.Values.Defaults;
            float width = c.DeadWidth;
            float offset = 0, velocity = 0;
            float[] feet = {width, width+.1f, width+.1f, 0, .1f-width+.01f, -width-.1f};
            float[] centers = {0, .1f, .1f, .1f, .1f, -.1f};
            int[] moves = {1, 1, 0, -1, -1, -1};
            int[] targets = {0, 1, 1, 1, 1, -1};
            for (int i=0;i<feet.Length;i++)
            {
                offset = Mathf.SmoothDamp(offset,targets[i]*c.RunLead,ref velocity,c.TurnTime,Mathf.Infinity,dt);
                Assert.AreEqual(centers[i]+offset,Frame(feet[i],0,moves[i]).x,.00001f);
            }
        }

        [Test]
        public void ReversalUsesUncappedLookAheadAfterCrossingTheFullWidth()
        {
            StartAt(60);
            var c = ConfigCamera.Values.Defaults;
            float offset = 0, velocity = 0;
            for (int i=0;i<240;i++)
            {
                int direction = i<120 ? 1 : -1;
                float feet = direction*(c.DeadWidth+1);
                offset = Mathf.SmoothDamp(offset,direction*c.RunLead,ref velocity,c.TurnTime,Mathf.Infinity,dt);
                Assert.AreEqual(direction+offset,Frame(feet,0,direction).x,.00001f);
            }
        }

        [Test]
        public void ReleasingDuringAccelerationUsesOneQuarterOfRemainingLookAheadOnce()
        {
            StartAt(60);
            float x = 0;
            Vector2 aim = default;
            for (int i=0;i<10;i++)
            {
                x += .08f;
                aim = Frame(x,0,1);
            }
            var c = ConfigCamera.Values.Defaults;
            float center = x-c.DeadWidth;
            float expected = Mathf.Lerp(aim.x-center,c.RunLead,.25f);
            Vector2 view = default;
            for (int i=0;i<120;i++)
            {
                if (i<3) x += .02f;
                view = Frame(x,0);
            }
            Assert.AreEqual(expected,view.x-(x-c.DeadWidth),.001f);
        }

        [TestCase(50,1)]
        [TestCase(60,-1)]
        [TestCase(120,1)]
        public void GroundLookStartsImmediatelyAndReturnsOnReleaseOrJump(int rate,int direction)
        {
            var settings = ConfigCamera.Values.Defaults;
            StartAt(rate);
            float baseline = Frame(0,0).y;
            float velocity = 0;
            float first = Mathf.SmoothDamp(0,direction*settings.LookDistance,ref velocity,settings.LookTime,Mathf.Infinity,dt);
            Assert.AreEqual(baseline-first,Frame(0,0,look:direction).y,.00001f);
            Vector2 view = default;
            for (int i=0;i<rate*3;i++) view = Frame(0,0,look:direction);
            Assert.AreEqual(baseline-direction*settings.LookDistance,view.y,.002f);
            float distance = Mathf.Abs(view.y-baseline);
            for (int i=0;i<rate;i++)
            {
                view = direction>0 ? Frame(0,0) : Frame(0,-.5f,ground:false,look:direction);
                float remaining = Mathf.Abs(view.y-baseline);
                Assert.LessOrEqual(remaining,distance+.0001f);
                Assert.Less(distance-remaining,.12f);
                distance = remaining;
            }
            Assert.AreEqual(baseline,view.y,.002f);
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void DroppingThroughStepsHoldsOnePreviewThenReturnsSmoothly(int rate)
        {
            const float step = 1.2f;
            foreach (float hold in new[] {0f,.08f,.5f,1.5f})
            foreach (bool keepDown in new[] {false,true})
            {
                StartAt(rate);
                float floor = Frame(0,0).y;
                float previous = floor;
                for (int i=0;i<(int)(rate*hold);i++)
                    previous = Frame(0,0,look:-1).y;
                float target = floor+step+ConfigCamera.Values.Defaults.DescentLead;
                for (int i=0;i<rate*3/2;i++)
                {
                    float t = i*dt;
                    float y = Mathf.Min(step,11.02f*t*t);
                    bool landed = y >= step;
                    // 第一帧可能仍报告接地。落地后再保持一段时间的下方向。
                    int look = keepDown && t<.7f ? -1 : 0;
                    float current = Frame(0,y,ground:i==0 || landed,look:look,dropping:!landed).y;
                    Assert.That(current-previous,Is.InRange(-.00001f,4f*dt));
                    Assert.LessOrEqual(current,target+.00001f);
                    previous = current;
                }
                Assert.AreEqual(target,previous,.01f);
                for (int i=0;i<rate*3;i++)
                {
                    float current = Frame(0,step).y;
                    Assert.That(current-previous,Is.InRange(-1.61f*dt,.001f));
                    previous = current;
                }
                Assert.AreEqual(floor+step,previous,.001f);
                Assert.Greater(Frame(0,step,look:-1).y,previous);
            }
        }

        [Test]
        public void RepressingDownWhileLandingContinuesFromCurrentHeight()
        {
            StartAt(60);
            Frame(0,0,look:-1,dropping:true);
            Frame(0,.85f,ground:false,look:-1,dropping:true);
            Frame(0,1.05f,look:-1);
            float previous = Frame(0,1.05f).y;
            float next = Frame(0,1.05f,look:-1).y;
            Assert.That(next-previous,Is.InRange(0f,4f*dt));
            // 连续下穿不应把上次的观察状态带到下一层。
            float second = Frame(0,1.05f,look:-1,dropping:true).y;
            Assert.That(second-next,Is.InRange(0f,4f*dt));
            var snap = Frame(0,0,snap:true);
            Assert.Greater(Frame(0,0,look:-1).y,snap.y);
        }

        [Test]
        public void LandingInsideFocusAreaDoesNotPullTheCameraToTheNewFloor()
        {
            StartAt(60);
            var c = ConfigCamera.Values.Defaults;
            float baseline = -c.GroundHeight;
            for (int i=0;i<60;i++)
            {
                float height = 1.35f*(i+1)/60;
                Assert.AreEqual(baseline,Frame(0,-height,ground:false).y,.0001f);
            }
            for (int i=0;i<60;i++) Assert.AreEqual(baseline,Frame(0,-1.05f).y,.0001f);

            float expected = baseline, velocity = 0;
            for (int i=0;i<90;i++)
            {
                expected = Mathf.SmoothDamp(expected,baseline-.4f,ref velocity,.2f,Mathf.Infinity,dt);
                Assert.AreEqual(expected,Frame(0,-c.RiseDead-.4f,ground:false).y,.0001f);
            }
            // 回到刚才的高台，不低于起跳点，不应启动下降前瞻。
            expected = Mathf.SmoothDamp(expected,baseline-.4f,ref velocity,.2f,Mathf.Infinity,dt);
            Assert.AreEqual(expected,Frame(0,-1.05f).y,.0001f);
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void MovingLookAndReleaseUseOnlyOneSmoothDampPerFrame(int rate)
        {
            StartAt(rate);
            var c = ConfigCamera.Values.Defaults;
            float baseline = -c.GroundHeight;
            float offset = 0, velocity = 0, x = 0;
            for (int i=0;i<rate;i++)
            {
                int direction = i<rate/2 ? 1 : -1;
                offset = Mathf.SmoothDamp(offset,direction*c.LookDistance,ref velocity,.5f,Mathf.Infinity,dt);
                var view = Frame(x+=4.8f*dt,0,1,look:direction);
                Assert.AreEqual(baseline-offset,view.y,.00001f);
            }

            // 松开同时向下跨台阶，第一帧回到之前的目标，随后跟随新下沿。
            float expected = baseline-offset;
            velocity = 0;
            for (int i=0;i<rate;i++)
            {
                float target = i==0 ? baseline : baseline+.35f;
                expected = Mathf.SmoothDamp(expected,target,ref velocity,.2f,Mathf.Infinity,dt);
                Assert.AreEqual(expected,Frame(x,.35f).y,.00001f);
            }
        }

        [Test]
        public void VerticalRideKeepsHorizontalFocusAndUsesNormalDamping()
        {
            var c = ConfigCamera.Values.Defaults;
            StartAt(60,85,4);
            float expected = 4-c.GroundHeight, velocity = 0;
            for (int i=1;i<=120;i++)
            {
                float y = 4+i*.04f;
                var view = Frame(85.2f,y);
                expected = Mathf.SmoothDamp(expected,y-c.GroundHeight,ref velocity,c.FollowTime,Mathf.Infinity,dt);
                Assert.AreEqual(85,view.x,.00001f);
                Assert.AreEqual(expected,view.y,.00001f);
            }
        }

        [Test]
        public void RespawnClearsBothLookOffsetsEvenWithPausedClock()
        {
            StartAt(60);
            for (int i=0;i<60;i++) Frame((i+1)*.08f,0,1);
            for (int i=0;i<60;i++) Frame(4.8f,0,look:-1);
            dt = 0;
            var snap = Frame(28,55,snap:true);
            Assert.AreEqual(28,snap.x);
            Assert.AreEqual(55-ConfigCamera.Values.Defaults.GroundHeight,snap.y,.001f);
            dt = 1f/60;
            for (int i=0;i<60;i++) Assert.AreEqual(snap,Frame(28,55));
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void WalkingOffLedgeInsideDeadZoneRevealsLowerPlatform(int rate)
        {
            // 从下层跳到高 1.2 H 的实心台阶。跟随区仍留在下层，再从边缘走下。
            StartAt(rate);
            const float step = 1.2f;
            float start = Frame(0,0).y;
            Frame(0,-1.35f,ground:false);
            for (int i=0;i<rate;i++) Assert.AreEqual(start,Frame(0,-step).y,.0001f);
            float previous = start;
            for (int i=1;i<=rate*3;i++)
            {
                float t = i*dt;
                float feet = Mathf.Min(0,11.02f*t*t-step);
                float view = Frame(0,feet,ground:feet>=0,look:t>.8f ? -1 : 0).y;
                Assert.That(view-previous,Is.InRange(-.00001f,4f*dt));
                if (t>=1.2f)
                {
                    float feetFraction = .5f+(feet-view)*RoomTracker.H/10;
                    Assert.That(feetFraction,Is.InRange(.46f,.48f));
                }
                previous = view;
            }
            Assert.AreEqual(start+ConfigCamera.Values.Defaults.DescentLead,previous,.001f);
            for (int i=0;i<rate;i++) Assert.AreEqual(previous,Frame(0,0).y,.001f);
            for (int i=0;i<rate*3;i++) previous = Frame(0,0).y;
            Assert.AreEqual(start,previous,.001f);
        }

        [TestCase(0f)]
        [TestCase(1.2f)]
        public void JumpOnlyLooksAheadWhenLandingLowerThanTakeoff(float step)
        {
            StartAt(60);
            float baseline = Frame(0,0).y;
            float view = baseline;
            for (int i=1;i<=120;i++)
            {
                float t = i*dt;
                float feet = Mathf.Min(step,11.02f*t*(t-.7f));
                view = Frame(0,feet,ground:feet>=step).y;
                if (feet<=0) Assert.AreEqual(baseline,view,.0001f);
            }
            float lead = step>0 ? ConfigCamera.Values.Defaults.DescentLead : 0;
            Assert.AreEqual(baseline+step+lead,view,.01f);
        }

        [Test]
        public void SuccessiveDropsKeepTheViewAheadWithoutStackingOffsets()
        {
            StartAt(60);
            float baseline = Frame(0,0).y, previous = baseline;
            for (int level=0;level<3;level++)
            {
                for (int i=0;i<60;i++)
                {
                    float t = i*dt;
                    float y = Mathf.Min(1.05f,11.02f*t*t);
                    float view = Frame(0,level*1.05f+y,ground:y>=1.05f).y;
                    Assert.That(view-previous,Is.InRange(-.00001f,4f*dt));
                    previous = view;
                }
            }
            Assert.AreEqual(baseline+3*1.05f+ConfigCamera.Values.Defaults.DescentLead,previous,.02f);
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void LongFallKeepsFeetInFrameAndResetsAtRespawn(int rate)
        {
            StartAt(rate);
            for (int i=1;i<=rate;i++)
            {
                float t = i*dt;
                float y = Mathf.Min(6,11.02f*t*t);
                var view = Frame(0,y,ground:y>=6);
                Assert.Less((y-view.y)*RoomTracker.H,4f);
            }
            var reset = Frame(0,0,snap:true);
            Assert.AreEqual(-ConfigCamera.Values.Defaults.GroundHeight,reset.y,.0001f);
            Assert.AreEqual(reset,Frame(0,0));
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void DisablingDescentLeadPreservesDeadCellVerticalDamping(int rate)
        {
            var settings = ConfigCamera.Values.Defaults;
            settings.DescentLead = 0;
            StartAt(rate,settings:settings);
            var start = Frame(0,0);
            for (int i=1;i<=rate/2;i++)
            {
                float t = i*dt*2;
                float height = 2.4f*t*(1-t);
                var view = Frame(0,-height,ground:false);
                Assert.AreEqual(start.y,view.y,.002f);
            }
            Frame(0,0);
            float distance = 0;
            float expected = start.y, velocity = 0;
            for (int i=1;i<=rate*2;i++)
            {
                bool landed = i>rate/2;
                if (!landed) distance = 11.02f*i*dt*i*dt;
                expected = Mathf.SmoothDamp(expected,start.y+distance,ref velocity,.2f,Mathf.Infinity,dt);
                Assert.AreEqual(expected,Frame(0,distance,ground:landed).y,.00001f);
            }
        }

        [Test]
        public void AlternatingWallJumpsPushTheSameFocusAreaOnBothAxes()
        {
            const float center = 241.3f;
            StartAt(60,center,9);
            var c = ConfigCamera.Values.Defaults;
            float expected = 9-c.GroundHeight, velocity = 0, focusX = center;
            float lead = 0, leadVelocity = 0, target = 0;
            for (int i=0;i<120;i++)
            {
                int side = (i/20)%2==0 ? 1 : -1;
                float x = center+side*(.8f-.08f*(i%20));
                float y = 9-i*.035f;
                float prior = focusX;
                focusX = Mathf.Clamp(focusX,x-c.DeadWidth,x+c.DeadWidth);
                // 到墙边的最后一帧仍朝墙移动，下一帧再蹬回对侧。
                int move = i%20 == 0 ? side : -side;
                if (focusX != prior) target = Mathf.Sign(focusX-prior)*c.RunLead;
                lead = Mathf.SmoothDamp(lead,target,ref leadVelocity,c.TurnTime,Mathf.Infinity,dt);
                var last = Frame(x,y,move,ground:false);
                float bottom = Mathf.Min(9,y+c.RiseDead);
                expected = Mathf.SmoothDamp(expected,bottom-c.GroundHeight,ref velocity,c.FollowTime,Mathf.Infinity,dt);
                Assert.AreEqual(expected,last.y,.00001f);
                Assert.AreEqual(focusX+lead,last.x,.0001f);
            }
        }

        [Test]
        public void PauseFreezesFocusAndSnapClearsMomentum()
        {
            StartAt(50);
            var p = Frame(6,1,1);
            dt = 0;
            var paused = Frame(0,0,-1);
            Assert.AreEqual(p,paused);
            dt = 1f/50;
            var snap = Frame(28,55,snap:true);
            Assert.AreEqual(28,snap.x);
            Assert.AreEqual(55-ConfigCamera.Values.Defaults.GroundHeight,snap.y,.001f);
            Assert.AreEqual(snap,Frame(28,55));
            Assert.AreEqual(snap,Frame(28.2f,54,-1));
        }

        [TestCase(1920,1080,0,0,1920,1080)]
        [TestCase(2560,1080,320,0,1920,1080)]
        [TestCase(1280,1024,0,152,1280,720)]
        public void FixedViewportCentersDesignWithoutStretch(int w,int h,int x,int y,int width,int height)
        {
            var rect = CameraManager.Fit(w,h,new Vector2(1280,720));
            Assert.AreEqual(new Rect(x,y,width,height),rect);
        }

        [TestCase(false,1.6f,.05f)]
        [TestCase(true,-2.6f,.08f)]
        public void FixedHitDecaysDuringHitStopAndDoesNotMoveHome(bool heavy,float pixels,float duration)
        {
            var home = new Vector3(0,2.75f,-10);
            var mode = new CameraFixed(home,new Vector2(1280,720));
            mode.Hit(heavy,0);
            Assert.AreEqual(home.y+pixels/80,mode.Position(0,0).y,.00001f);
            Assert.AreEqual(home.y+pixels/160,mode.Position(0,duration/2).y,.00001f);
            Assert.AreEqual(home,mode.Position(0,duration));
        }

        [Test]
        public void FixedImpactReturnsHomeAndRestartClearsBothOffsets()
        {
            var home = new Vector3(3,2.75f,-10);
            var mode = new CameraFixed(home,new Vector2(1280,720));
            mode.Impact();
            Assert.AreNotEqual(home.y,mode.Position(.01f,1).y);
            Assert.AreEqual(home,mode.Position(.15f,1.15f));
            mode.Impact();
            mode.Hit(true,2);
            mode.Reset();
            Assert.AreEqual(home,mode.Position(0,2));
        }

        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void PracticeAndWorldFollowTheSameTrajectoryPastTheShaft(int rate)
        {
            var c = ConfigCamera.Values.Defaults;
            var practice = new CameraFollow(c,(-29f,17f),-12);
            var world = new CameraFollow(c,(-155f,200f),-15);
            const float half = 5f*4/3;
            for (int i=0;i<=2*rate;i++)
            {
                float t = (float)i/rate;
                int move = t<1 ? -1 : 1;
                float x = -15-5.6f*(1-Mathf.Abs(1-t));
                float y = PlayerController.FootOffset+Mathf.Max(0,3-5*Mathf.Abs(1-t));
                var input = new Vector2Int(move,0);
                var center = new Vector2(x,y);
                var a = practice.Position(center,input,false,half,1f/rate,i==0);
                var b = world.Position(center+new Vector2(50,-9),input,false,half,1f/rate,i==0);
                Assert.AreEqual(b.x-50,a.x,.0001f);
                Assert.AreEqual(b.y+9,a.y,.0001f);
                Assert.AreEqual(-12,a.z);
                Assert.AreEqual(-15,b.z);
            }
        }

        [Test]
        public void PracticeRespawnResetsLeadAtTheFeetAndClampsToArenaEdges()
        {
            var c = ConfigCamera.Values.Defaults;
            var camera = new CameraFollow(c,(-29f,17f),-12);
            const float half = 5f*16/9;
            Vector3 Snap(float x) => camera.Position(new Vector2(x,PlayerController.FootOffset),
                Vector2Int.zero,false,half,0,true);
            Assert.AreEqual(-29+half,Snap(-28).x,.0001f);
            for (int i=0;i<60;i++)
                camera.Position(new Vector2(-28+i*.2f,2),Vector2Int.right,false,half,1f/60,false);
            var respawn = Snap(.75f);
            Assert.AreEqual(.75f,respawn.x,.0001f);
            Assert.AreEqual(c.GroundHeight*PlayerController.H,respawn.y,.0001f);
            Assert.AreEqual(17-half,Snap(16).x,.0001f);
        }

        [Test]
        public void WorldEdgesUseAllRoomBoundsAndWorldShift()
        {
            var rooms = new RoomTracker(new Vector2(-147.55f,-36.38f),
                new[] {new Rect(20,4,18,9),new Rect(0,4,20,9),new Rect(38,0,24,21)},
                false,null,null);
            var edges = rooms.WorldEdges();
            Assert.AreEqual(rooms.Point(0,0).x,edges.left,.0001f);
            Assert.AreEqual(rooms.Point(62,0).x,edges.right,.0001f);
        }

        [Test]
        public void InvalidSettingsStayFinite()
        {
            var c = ConfigCamera.Values.Defaults;
            c.TurnTime = 0;
            c.RunLead = float.NaN;
            c.GroundHeight = float.NegativeInfinity;
            c.DeadWidth = -10;
            c.LookDistance = float.NaN;
            c.LookTime = 0;
            c.DescentLead = float.NaN;
            c.DescentHold = -1;
            var clean = ConfigCamera.Values.Validate(c);
            Assert.Greater(clean.TurnTime,0);
            Assert.AreEqual(ConfigCamera.Values.Defaults.RunLead,clean.RunLead);
            Assert.AreEqual(ConfigCamera.Values.Defaults.GroundHeight,clean.GroundHeight);
            Assert.AreEqual(0,clean.DeadWidth);
            Assert.AreEqual(ConfigCamera.Values.Defaults.LookDistance,clean.LookDistance);
            Assert.Greater(clean.LookTime,0);
            Assert.AreEqual(ConfigCamera.Values.Defaults.DescentLead,clean.DescentLead);
            Assert.AreEqual(0,clean.DescentHold);
        }
    }
}
