using LittleWitch.Game.Entity.Interaction;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.World.Region.City;
using NUnit.Framework;
using UnityEngine;
using Entry = LittleWitch.Game.World.Region.City.CityLanding.Entry;

namespace LittleWitch.Tests
{
    internal sealed class InteractionTests
    {
        readonly object a = new(), b = new();
        static InteractionOption Target(object owner, float x, InteractionKey key = InteractionKey.Up) =>
            new(owner, 2, new Vector2(x, 0), new Vector2(-x, 7), "使用", key);

        [Test]
        public void NearestAvailableInRoomWinsAndTiesKeepLastOwner()
        {
            var choices = new InteractionController();
            choices.Begin(2, Vector2.zero);
            choices.Offer(Target(a, 1));
            choices.Offer(Target(b, .1f), false);
            choices.Offer(new InteractionOption(b, 3, default, default, "跨房"));
            Assert.AreSame(a, choices.Current.Source);
            choices.Offer(Target(b, -.5f));
            Assert.AreSame(b, choices.Current.Source);
            choices.Begin(2, Vector2.zero);
            choices.Offer(Target(a, .5f));
            choices.Offer(Target(b, -.502f));
            Assert.AreSame(b, choices.Current.Source);
            choices.Begin(2, Vector2.zero);
            choices.Offer(Target(a, .5f));
            choices.Offer(Target(b, -.5f));
            Assert.AreSame(b, choices.Current.Source);
            choices.Begin(2, Vector2.right);
            choices.Offer(Target(b, -.5f));
            choices.Offer(Target(a, .5f));
            Assert.AreSame(a, choices.Current.Source);
            Assert.IsFalse(choices.TryUse(1, true, false, true, false));
            choices.Begin(2, Vector2.right);
            choices.Offer(Target(a, .5f));
            Assert.IsFalse(choices.TryUse(2, false, false, true, false));
            Assert.IsTrue(choices.TryUse(3, true, false, true, false));
            Assert.AreSame(a, choices.Current.Source);
            Assert.IsFalse(choices.TryUse(3, true, false, true, false));
        }

        [Test]
        public void HeldDirectionDoesNotActivateAFieldEvent()
        {
            var choices = new InteractionController();
            choices.Begin(2, default);
            Assert.IsFalse(choices.TryUse(0, false, true, false, true));
            choices.Begin(2, default);
            choices.Offer(Target(a, 0, InteractionKey.Down));
            Assert.IsFalse(choices.TryUse(1, false, false, false, true));
            Assert.IsFalse(choices.TryUse(2, true, false, true, false));
            Assert.IsTrue(choices.TryUse(3, false, true, false, true));
            Assert.IsFalse(choices.TryUse(4, false, false, false, true));
            choices.Begin(3, default);
            choices.Offer(Target(a, 0));
            Assert.IsNull(choices.Current.Source);
            choices.Clear();
            Assert.IsNull(choices.Current.Source);
        }

        [TestCase(13, true, false, false, Entry.Automatic)]
        [TestCase(13, true, true, false, Entry.Up)]
        [TestCase(14, false, false, false, Entry.Up)]
        [TestCase(15, true, false, false, Entry.Automatic)]
        [TestCase(15, false, false, false, Entry.Automatic)]
        [TestCase(15, true, true, false, Entry.Up)]
        [TestCase(15, false, true, false, Entry.Up)]
        [TestCase(25, true, false, false, Entry.Down)]
        [TestCase(25, true, true, false, Entry.Down)]
        [TestCase(26, true, false, true, Entry.Automatic)]
        [TestCase(27, false, true, false, Entry.Up)]
        [TestCase(27, false, false, true, Entry.Up)]
        [TestCase(16, true, false, false, Entry.None)]
        public void RealLandingRulesAndDirection(int room, bool top, bool returning, bool shaft, Entry expected)
        {
            var stop = new CityLanding(room);
            var p = new Vector2(stop.X, top ? stop.Top : stop.Bottom);
            var entry = stop.Check(p, 0, false, top, returning, shaft, out bool onTop);
            Assert.AreEqual(expected, entry);
            Assert.AreEqual(top, onTop);
            var prompt = CityLanding.Offer(a, room, p, entry, onTop);
            if (expected == Entry.Automatic || expected == Entry.None)
                Assert.IsNull(prompt.Source);
            else
            {
                Assert.AreSame(a, prompt.Source);
                Assert.AreEqual(top ? "乘梯下行" : "乘梯上行", prompt.Text);
                Assert.AreEqual(expected == Entry.Down ? InteractionKey.Down : InteractionKey.Up, prompt.Key);
            }
        }

        [Test]
        public void UnavailableCarsHaveNoPrompt()
        {
            var stop = new CityLanding(13);
            var p = new Vector2(stop.X, stop.Top);
            Assert.AreEqual(Entry.None, stop.Check(p, 0, false, false, true, false, out _));
            Assert.AreEqual(Entry.None, stop.Check(p, .08f, false, true, true, false, out _));
            Assert.AreEqual(Entry.None, stop.Check(p, 0, true, true, true, false, out _));
            Assert.AreEqual(Entry.None, stop.Check(p + Vector2.right * .8f, 0, false, true, true, false, out _));
            Assert.AreEqual(Entry.None, stop.Check(p + Vector2.up * .07f, 0, false, true, true, false, out _));
            Assert.IsFalse(stop.Left(p + Vector2.right));
            Assert.IsTrue(stop.Left(p + Vector2.right * 1.5f));
        }

        [Test]
        public void LiftRequestIsConsumedOnceByMatchingCarOrDroppedOnInterruption()
        {
            var choices = new InteractionController();
            var lift = CityLanding.Offer(a, 14, default, Entry.Up, false);
            choices.Begin(14, default);
            choices.Offer(lift);
            Assert.IsTrue(choices.TryUse(1, false, false, true, false));
            Assert.IsFalse(choices.TryUse(2, false, false, true, false));
            var ticket = choices.TakeLift();
            Assert.IsTrue(ticket.Same(lift));
            Assert.IsFalse(ticket.Same(CityLanding.Offer(b, 14, default, Entry.Up, false)));
            Assert.IsFalse(ticket.Same(CityLanding.Offer(a, 14, default, Entry.Up, true)));
            Assert.IsNull(choices.TakeLift().Source);
            choices.Clear();
            choices.Begin(14, default);
            choices.Offer(lift);
            Assert.IsFalse(choices.TryUse(3, false, false, true, false));
            Assert.IsTrue(choices.TryUse(4, true, false, true, false));
            choices.Begin(15, default);
            Assert.IsNull(choices.TakeLift().Source);
            choices.Offer(CityLanding.Offer(a, 15, default, Entry.Up, true));
            Assert.IsTrue(choices.TryUse(5, true, false, true, false));
            choices.Clear();
            Assert.IsNull(choices.TakeLift().Source);
        }

        [Test]
        public void OverlapCannotSendAnUnshownActionOrKeepAnOldRide()
        {
            var choices = new InteractionController();
            var lift = CityLanding.Offer(a, 25, Vector2.right, Entry.Down, true);
            var rest = new InteractionOption(b, 25, Vector2.zero, Vector2.up, "休息");
            choices.Begin(25, default);
            choices.Offer(lift);
            choices.Offer(rest);
            Assert.AreSame(b, choices.Current.Source);
            Assert.IsFalse(choices.TryUse(1, false, true, false, true));
            Assert.IsNull(choices.TakeLift().Source);
            choices.Begin(25, Vector2.right);
            choices.Offer(rest);
            choices.Offer(lift);
            Assert.IsFalse(choices.TryUse(2, false, false, false, false));
            choices.Begin(25, Vector2.right);
            choices.Offer(rest);
            choices.Offer(lift);
            Assert.IsTrue(choices.TryUse(3, false, true, false, true));
            choices.Begin(25, default);
            choices.Offer(lift);
            choices.Offer(rest);
            Assert.IsFalse(choices.TryUse(4, false, false, false, true));
            Assert.IsNull(choices.TakeLift().Source);
            choices.Begin(25, default);
            choices.Offer(lift);
            choices.Offer(rest);
            Assert.IsTrue(choices.TryUse(5, true, false, true, false));
            Assert.AreSame(b, choices.Current.Source);
        }

        [Test]
        public void CameraClipping()
        {
            var rect = new Rect(20, 30, 640, 360);
            Assert.IsTrue(InteractionView.OnScreen(new Vector3(100, 150, 1), rect));
            Assert.IsFalse(InteractionView.OnScreen(new Vector3(100, 150, -1), rect));
            Assert.IsFalse(InteractionView.OnScreen(new Vector3(19, 150, 1), rect));
            Assert.IsFalse(InteractionView.OnScreen(new Vector3(100, 390, 1), rect));
        }

        [Test]
        public void HeadlineUsesMeasuredWidthsAndReferencePosition()
        {
            Assert.AreEqual(1, InteractionLayout.Scale(1672, 941));
            var layout = new InteractionLayout(1672, 1, 0, 33, 0, 71);
            Assert.AreEqual(new Rect(644, 19, 384, 160), layout.Fog);
            Assert.AreEqual(new Vector2(44, 44), layout.Key.size);
            Assert.AreEqual(817, layout.Key.center.x, .51f);
            Assert.AreEqual(99, layout.Key.center.y);
            Assert.AreEqual(764.5f, layout.Press.center.x, .51f);
            Assert.AreEqual(836, (layout.Press.xMin + layout.Action.xMax) * .5f);
            Assert.AreEqual("休\u2006息", InteractionView.SpaceAction("休息"));
            Assert.AreEqual("进入 A12".Insert(1, "\u2006"), InteractionView.SpaceAction("进入 A12"));
        }

        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        [TestCase(1024, 768)]
        [TestCase(3440, 1440)]
        [TestCase(3840, 2160)]
        public void LiftAndLongLabelsStayCenteredWithAllDevices(int width, int height)
        {
            float s = InteractionLayout.Scale(width, height);
            foreach (float device in new[] { 0, 18, 39 })
            foreach (float text in new[] { 148, 530 })
            {
                var row = new InteractionLayout(width, s, -6, 33 * s, device * s, text * s);
                Assert.AreEqual(width, row.Press.xMin + row.Action.xMax, .01f);
                Assert.AreEqual(width * .5f, row.Fog.center.x, .01f);
                Assert.AreEqual(93 * s, row.Key.center.y, .01f);
                Assert.AreEqual(row.Key.center.y, row.Action.center.y, .01f);
                Assert.Less(row.Press.xMax, row.Stick.xMin);
                Assert.LessOrEqual(row.Stick.xMax, row.Key.xMin + .01f);
                Assert.Less(row.Key.xMax, row.Action.xMin);
                Assert.Greater(row.Fog.yMin, 0);
                Assert.Greater(row.Fog.xMin, 0);
                Assert.Less(row.Fog.xMin, row.Press.xMin);
                Assert.Greater(row.Fog.xMax, row.Action.xMax);
            }
        }

        [Test]
        public void SwitchingTargetsAndDevicesDoesNotRestartTheEntrance()
        {
            var view = new InteractionPrompt();
            var rest = new InteractionOption(a, 25, default, default, "休息");
            var lift = CityLanding.Offer(b, 25, default, Entry.Down, true);
            view.Tick(25, rest, PromptDevice.KeyboardMouse, .075f);
            Assert.AreEqual(.5f, view.Alpha, .0001f);
            Assert.AreEqual(-1.5f, view.Offset, .0001f);
            Assert.AreEqual("", view.Stick);
            Assert.AreEqual(InteractionKey.Up, view.Key);
            view.Tick(25, lift, PromptDevice.Gamepad, .075f);
            Assert.AreEqual(1, view.Alpha);
            Assert.AreEqual(0, view.Offset);
            Assert.AreEqual("LS", view.Stick);
            Assert.AreEqual(InteractionKey.Down, view.Key);
            Assert.AreEqual("乘梯下行", view.Text);
            view.Tick(25, rest, PromptDevice.PlayStation, .01f);
            Assert.AreEqual("L", view.Stick);
            Assert.AreEqual(1, view.Alpha);
            Assert.AreEqual("休息", view.Text);
            view.Tick(25, default, PromptDevice.Gamepad, .06f);
            Assert.AreEqual(.5f, view.Alpha, .0001f);
            Assert.AreEqual(0, view.Offset);
            view.Tick(25, default, PromptDevice.Gamepad, .06f);
            Assert.AreEqual(0, view.Alpha);
            Assert.IsNull(view.Text);
        }

        [Test]
        public void ReturningDuringFadeKeepsPositionAndOpacity()
        {
            var view = new InteractionPrompt();
            view.Tick(2, Target(a, 0), PromptDevice.PlayStation, .15f);
            view.Tick(2, default, PromptDevice.PlayStation, .03f);
            float fading = view.Alpha;
            view.Tick(2, Target(b, 0, InteractionKey.Down), PromptDevice.KeyboardMouse, .01f);
            Assert.Greater(view.Alpha, fading);
            Assert.AreEqual(0, view.Offset);
            Assert.AreEqual(InteractionKey.Down, view.Key);
            Assert.AreEqual("", view.Stick);
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        [TestCase(144)]
        public void TimingsHoldWithinOneRenderedFrame(int hz)
        {
            var view = new InteractionPrompt();
            float step = 1f / hz;
            int count = 0;
            Assert.AreEqual(-6, view.Offset);
            while (view.Alpha < .999999f && count < hz)
            {
                float y = view.Offset;
                view.Tick(2, Target(a, 0), PromptDevice.KeyboardMouse, step);
                Assert.GreaterOrEqual(view.Offset, y);
                count++;
            }
            Assert.AreEqual(Mathf.CeilToInt(hz * .15f), count);
            Assert.AreEqual(0, view.Offset, .0001f);
            count = 0;
            while (view.Alpha > 0 && count < hz)
            {
                view.Tick(2, default, PromptDevice.KeyboardMouse, step);
                count++;
            }
            Assert.AreEqual(Mathf.CeilToInt(hz * .12f), count);
            Assert.IsNull(view.Text);
        }

        [Test]
        public void FadingDoesNotDelayInputOrKeepAnActionAlive()
        {
            var choices = new InteractionController();
            var view = new InteractionPrompt();
            choices.Begin(2, default);
            choices.Offer(Target(a, 0));
            view.Tick(2, choices.Current, PromptDevice.KeyboardMouse, .01f);
            Assert.Less(view.Alpha, .1f);
            Assert.IsTrue(choices.TryUse(1, true, false, true, false));
            choices.Clear();
            view.Tick(2, default, PromptDevice.KeyboardMouse, .005f);
            Assert.Greater(view.Alpha, 0);
            Assert.IsFalse(choices.TryUse(2, true, false, true, false));
            view.Tick(3, Target(a, 0), PromptDevice.KeyboardMouse, .01f);
            Assert.IsNull(view.Text);
            Assert.AreEqual(0, view.Alpha);
            view.Tick(2, Target(a, 0), PromptDevice.KeyboardMouse, .15f);
            view.Tick(0, default, PromptDevice.KeyboardMouse, .001f);
            Assert.IsNull(view.Text);
            Assert.AreEqual(0, view.Alpha);
        }
    }
}
