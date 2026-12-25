using System;
using LittleWitch.Framework;
using LittleWitch.Game.Core;
using LittleWitch.Game.Manager.Event;
using NUnit.Framework;

namespace LittleWitch.Tests
{
    public sealed class AbilityEventTests
    {
        static readonly AbilityAcquired Dash = new(AbilityId.Dash);

        [Test]
        public void EachListenerIsReleasedIndependently()
        {
            using var events = new EventManager();
            int a = 0, b = 0;
            var first = events.Subscribe(message => { Assert.AreEqual(AbilityId.Dash, message.Id); a++; });
            using var second = events.Subscribe(_ => b++);
            events.Publish(Dash);
            first.Dispose();
            first.Dispose();
            events.Publish(Dash);
            Assert.AreEqual(1, a);
            Assert.AreEqual(2, b);
        }

        [Test]
        public void ScenesShareOneManagerPairButNewPlayStartsFresh()
        {
            using var host = new ModuleHost();
            var services = new CoreServices(null);
            host.Register(services);
            host.Initialize();
            var events = services.Events;
            var panels = services.Panels;
            var stack = services.UI;
            services.SceneChanged();
            services.SceneChanged();
            Assert.AreSame(events, services.Events);
            Assert.AreSame(panels, services.Panels);
            Assert.AreSame(stack, services.UI);
            host.Dispose();
            Assert.IsFalse(panels.Back());
            Assert.IsFalse(panels.Show(AbilityId.Dash));
            Assert.Throws<ObjectDisposedException>(() => events.Subscribe(_ => Assert.Fail()));
            using var next = new ModuleHost();
            var fresh = new CoreServices(null);
            next.Register(fresh);
            next.Initialize();
            Assert.AreNotSame(events, fresh.Events);
            Assert.AreNotSame(panels, fresh.Panels);
            Assert.AreNotSame(stack, fresh.UI);
        }

#if UNITY_EDITOR
        [Test]
        public void MissingAssetsNeverPauseAndDisposalUnsubscribes()
        {
            int lookups = 0;
            using var events = new EventManager();
            using var stack = new PanelStack<UnityEngine.GameObject>((_, _) => Assert.Fail());
            using var cache = new ResourceCache<UnityEngine.Object>((path, _) =>
            {
                if (path == "Ability/Dash") lookups++;
                return null;
            });
            var scale = UnityEngine.Time.timeScale;
            var audio = UnityEngine.AudioListener.pause;
            using var ui = new Game.Manager.UI.UIManager(events, stack, cache);
            events.Publish(Dash);
            Assert.AreEqual(1, lookups);
            Assert.IsNull(stack.Top);
            Assert.IsFalse(ui.Blocking);
            Assert.AreEqual(scale, UnityEngine.Time.timeScale);
            Assert.AreEqual(audio, UnityEngine.AudioListener.pause);
            ui.Dispose();
            events.Publish(Dash);
            Assert.AreEqual(1, lookups);
        }
#endif

        [Test]
        public void RestoringPlayerProgressDoesNotPublishOrReplayAPickup()
        {
            using var host = new ModuleHost();
            var services = new CoreServices(null);
            host.Register(services);
            host.Initialize();
            var session = new CoreSession();
            int count = 0;
            var events = services.Events;
            using var subscription = events.Subscribe(_ => count++);
            session.Player.LearnDash();
            session.Reset();
            session.Player.LearnDash();
            Assert.Zero(count);
            events.Publish(Dash);
            services.SceneChanged();
            Assert.AreEqual(1, count);
            host.Dispose();
            events.Publish(Dash);
            Assert.AreEqual(1, count);
        }
    }
}
