using LittleWitch.Game.Core;
using System;
using System.Collections.Generic;
using LittleWitch.Framework;
using NUnit.Framework;

namespace LittleWitch.Tests
{
    public class FlowTests
    {
        sealed class Step : IState
        {
            public Action OnEnter, OnTick, OnExit;
            public float Game, Real;
            public void Enter() => OnEnter?.Invoke();
            public void Tick(float dt, float real)
            {
                Game = dt;
                Real = real;
                OnTick?.Invoke();
            }
            public void Exit() => OnExit?.Invoke();
        }

        [Test]
        public void ChangesAfterTickAndRejectsRecursiveTransitions()
        {
            var trace = new List<string>();
            var fsm = new StateMachine();
            var next = new Step { OnEnter = () => trace.Add("next"), OnExit = () => trace.Add("end") };
            var first = new Step
            {
                OnEnter = () => { trace.Add("first"); Assert.IsFalse(fsm.Change(next)); },
                OnTick = () =>
                {
                    Assert.Throws<InvalidOperationException>(() => fsm.Tick(0, 0));
                    Assert.IsTrue(fsm.Change(next));
                    Assert.IsFalse(fsm.Change(new Step()));
                    trace.Add("updated");
                },
                OnExit = () => { trace.Add("exit"); Assert.IsFalse(fsm.Change(next)); }
            };
            Assert.IsTrue(fsm.Change(first));
            Assert.IsFalse(fsm.Change(first));
            fsm.Tick(1, 2);
            Assert.AreSame(next, fsm.Current);
            Assert.AreEqual(2, first.Real);
            fsm.Dispose();
            fsm.Dispose();
            CollectionAssert.AreEqual(new[] { "first", "updated", "exit", "next", "end" }, trace);
        }

        [Test]
        public void FailedEnterCleansUpAndAllowsRecovery()
        {
            using var fsm = new StateMachine();
            int exits = 0;
            var bad = new Step { OnEnter = () => throw new Exception(), OnExit = () => exits++ };
            Assert.Throws<Exception>(() => fsm.Change(bad));
            Assert.AreEqual(1, exits);
            Assert.IsNull(fsm.Current);
            Assert.IsTrue(fsm.Change(new Step()));
        }

        [Test]
        public void ProcedureDoesNotStartUntilRequested()
        {
            using var flow = new Procedure();
            var play = new Step();
            flow.Add("start", new Step { OnTick = () => flow.Go("play") });
            flow.Add("play", play);
            Assert.Throws<ArgumentException>(() => flow.Add("play", play));
            Assert.IsNull(flow.Current);
            Assert.IsFalse(flow.Go("unknown"));
            flow.Go("start");
            flow.Tick(1, 2);
            Assert.AreSame(play, flow.Current);
            flow.Tick(3, 4);
            Assert.AreEqual(3, play.Game);
            Assert.AreEqual(4, play.Real);
        }

        [Test]
        public void NestedProcedureDisposeIsRejectedWithoutLosingTheNextStep()
        {
            using var flow = new Procedure();
            var next = new Step();
            flow.Add("first", new Step { OnTick = () => Assert.Throws<InvalidOperationException>(flow.Dispose) });
            flow.Add("next", next);
            flow.Go("first");
            flow.Tick(0, 0);
            Assert.IsTrue(flow.Go("next"));
            Assert.AreSame(next, flow.Current);
        }

        [Test]
        public void TimerSeparatesClocksAndDefersNestedCallbacks()
        {
            using var timers = new TimerQueue();
            var trace = new List<int>();
            TimerQueue.Handle cancelled = null;
            timers.After(0.5, () => trace.Add(3));
            timers.After(1, () =>
            {
                trace.Add(1);
                cancelled.Cancel();
                timers.After(0, () => trace.Add(2));
            }, true);
            cancelled = timers.After(1, () => Assert.Fail("cancelled"), true);
            timers.Tick(0, 1);
            CollectionAssert.AreEqual(new[] { 1 }, trace);
            timers.Tick(0.25f, 0);
            timers.Tick(0.25f, 0);
            timers.Tick(1, 1);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, trace);
            Assert.Throws<ArgumentOutOfRangeException>(() => timers.After(double.NaN, () => { }));
        }

        [Test]
        public void TimerExceptionDoesNotRepeatOrLoseLaterTimers()
        {
            using var timers = new TimerQueue();
            timers.After(0, () => throw new Exception());
            int fired = 0;
            timers.After(0, () => fired++);
            Assert.Throws<Exception>(() => timers.Tick(1, 1));
            timers.Tick(1, 1);
            Assert.AreEqual(1, fired);
        }

        [Test]
        public void PoolReusesByIdentityAndLimitsIdleCapacity()
        {
            int resets = 0, destroyed = 0;
            var pool = new ObjectPool<object>(() => new object(), 1, _ => resets++, _ => destroyed++);
            var a = pool.Rent();
            var b = pool.Rent();
            Assert.IsTrue(pool.Return(a));
            Assert.IsFalse(pool.Return(a));
            Assert.IsFalse(pool.Return(new object()));
            Assert.IsTrue(pool.Return(b));
            Assert.AreEqual(2, resets);
            Assert.AreEqual(1, destroyed);
            Assert.AreSame(a, pool.Rent());
            pool.Dispose();
            pool.Dispose();
            Assert.AreEqual(2, destroyed);
            Assert.IsFalse(pool.Return(a));
            Assert.Throws<ObjectDisposedException>(() => pool.Rent());
        }

        [Test]
        public void OldLeaseCannotReturnTheNextRentalOrBypassItsGeneration()
        {
            using var pool = new ObjectPool<object>(() => new object(), 1);
            using var timers = new TimerQueue();
            var first = pool.RentLease();
            bool staleReturned = true;
            timers.After(1, () => staleReturned = first.Return());
            Assert.IsTrue(first.Return());
            var current = pool.RentLease();
            Assert.AreSame(first.Item, current.Item);
            timers.Tick(1, 1);
            Assert.IsFalse(staleReturned);
            Assert.IsFalse(pool.Return(current.Item));
            Assert.IsTrue(current.Return());
            Assert.IsFalse(current.Return());
            var sync = pool.Rent();
            Assert.AreSame(current.Item, sync);
            Assert.IsFalse(current.Return());
            Assert.IsTrue(pool.Return(sync));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HostReportsTimerFailureAndRunsLaterCallbacksAndProcedure(bool scene)
        {
            using var host = new ModuleHost();
            var trace = new List<string>();
            var errors = new List<Exception>();
            var services = new CoreServices(null, errors.Add);
            host.Register(services);
            host.Initialize();
            services.Procedure.Add("play", new Step { OnTick = () => trace.Add("flow") });
            services.Procedure.Go("play");
            var queue = scene ? services.SceneTimers : services.Timers;
            var failure = new Exception("callback");
            queue.After(0, () => throw failure);
            queue.After(0, () => trace.Add("later"));
            host.Tick(0, 1);
            CollectionAssert.AreEqual(new[] { "later", "flow" }, trace);
            queue.After(1, () => trace.Add("next"), true);
            host.Tick(0, 1);
            CollectionAssert.AreEqual(new[] { "later", "flow", "next", "flow" }, trace);
            CollectionAssert.AreEqual(new[] { failure }, errors);
        }

        [Test]
        public void ProcedureFailureStillRollsBackTheHost()
        {
            using var host = new ModuleHost();
            var errors = new List<Exception>();
            var services = new CoreServices(null, errors.Add);
            host.Register(services);
            host.Initialize();
            var pending = services.SceneTimers.After(10, () => { });
            var failure = new Exception("flow");
            services.Procedure.Add("broken", new Step { OnTick = () => throw failure });
            services.Procedure.Go("broken");
            Assert.AreSame(failure, Assert.Throws<Exception>(() => host.Tick(1, 1)));
            Assert.IsEmpty(errors);
            Assert.IsFalse(pending.Pending);
            Assert.Throws<InvalidOperationException>(() => host.Tick(1, 1));
        }

        [Test]
        public void SceneChangeDuringTickReleasesOnlySceneTimersAndExitReleasesBoth()
        {
            using var host = new ModuleHost();
            var services = new CoreServices(null);
            host.Register(services);
            host.Initialize();
            var trace = new List<string>();
            var old = services.SceneTimers;
            services.Timers.After(2, () => trace.Add("session"));
            old.After(1, services.SceneChanged);
            var cancelled = old.After(1, () => trace.Add("old"));
            host.Tick(1, 1);
            Assert.IsFalse(cancelled.Pending);
            Assert.Throws<ObjectDisposedException>(() => old.After(0, () => { }));
            var next = services.SceneTimers;
            Assert.AreNotSame(old, next);
            next.After(1, () => trace.Add("new"));
            host.Tick(1, 1);
            CollectionAssert.AreEqual(new[] { "session", "new" }, trace);
            var scenePending = next.After(1, () => { });
            var sessionPending = services.Timers.After(1, () => { });
            host.Dispose();
            Assert.IsFalse(scenePending.Pending);
            Assert.IsFalse(sessionPending.Pending);
            Assert.Throws<ObjectDisposedException>(() => next.After(0, () => { }));
        }

        [Test]
        public void SessionTicksOnlyRequestedServicesAndClosesOnEveryRun()
        {
            int exits = 0;
            for (int i = 1; i <= 2; i++)
            {
                using var host = new ModuleHost();
                var services = new CoreServices(null);
                host.Register(services);
                host.Initialize();
                host.Tick(0, 0);
                var flow = services.Procedure;
                var step = new Step { OnExit = () => exits++ };
                flow.Add("test", step);
                services.Timers.After(1, () => flow.Go("test"), true);
                var pending = services.Timers.After(2, () => Assert.Fail());
                host.Tick(0, 1);
                Assert.AreEqual(1, step.Real);
                host.Dispose();
                Assert.AreEqual(i, exits);
                Assert.IsFalse(pending.Pending);
                Assert.Throws<InvalidOperationException>(() => { var unused = services.Timers; });
            }
        }
    }
}
