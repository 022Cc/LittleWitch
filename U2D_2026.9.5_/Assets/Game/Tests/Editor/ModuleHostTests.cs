using System;
using System.Collections.Generic;
using LittleWitch.Framework;
using NUnit.Framework;

namespace LittleWitch.Tests
{
    public class ModuleHostTests
    {
        sealed class Probe<T> : IModule
        {
            readonly List<string> trace;
            public Action Starting, Updating, Stopping;
            public float Game, Real;

            public Probe(List<string> trace) => this.trace = trace;

            public void Initialize()
            {
                trace.Add("+" + typeof(T).Name);
                Starting?.Invoke();
            }

            public void Tick(float deltaTime, float unscaledDeltaTime)
            {
                trace.Add("=" + typeof(T).Name);
                Game = deltaTime;
                Real = unscaledDeltaTime;
                Updating?.Invoke();
            }

            public void Dispose()
            {
                trace.Add("-" + typeof(T).Name);
                Stopping?.Invoke();
            }
        }

        [Test]
        public void UsesRegistrationOrderForBothPassesAndUnwindsOnce()
        {
            var trace = new List<string>();
            var host = new ModuleHost();
            var first = new Probe<string>(trace);
            var second = new Probe<int>(trace);
            host.Register(first);
            host.Register(second);
            host.Initialize();
            host.Tick(0.125f, 0.5f);
            host.Dispose();
            host.Dispose();
            CollectionAssert.AreEqual(new[] { "+String", "+Int32", "=String", "=Int32", "-Int32", "-String" }, trace);
            Assert.AreEqual(0.125f, first.Game);
            Assert.AreEqual(0.5f, second.Real);
            Assert.Throws<InvalidOperationException>(() => host.Tick(1, 1));
            Assert.Throws<InvalidOperationException>(host.Initialize);
        }

        [Test]
        public void RejectsDuplicateConcreteTypesAndInvalidPhases()
        {
            var trace = new List<string>();
            using var host = new ModuleHost();
            var probe = new Probe<int>(trace);
            Assert.Throws<ArgumentNullException>(() => host.Register(null));
            host.Register(probe);
            Assert.Throws<InvalidOperationException>(() => host.Register(probe));
            Assert.Throws<InvalidOperationException>(() => host.Register(new Probe<int>(trace)));
            Assert.Throws<InvalidOperationException>(() => host.Tick(0, 0));
            host.Initialize();
            Assert.Throws<InvalidOperationException>(host.Initialize);
            Assert.Throws<InvalidOperationException>(() => host.Register(new Probe<string>(trace)));
            CollectionAssert.AreEqual(new[] { "+Int32" }, trace);
        }

        [Test]
        public void RollsBackPartialInitializationAndSkipsUntouchedModules()
        {
            var trace = new List<string>();
            var host = new ModuleHost();
            var cause = new Exception("init");
            host.Register(new Probe<int>(trace));
            host.Register(new Probe<string>(trace) { Starting = () => throw cause });
            host.Register(new Probe<bool>(trace));
            Assert.AreSame(cause, Assert.Throws<Exception>(host.Initialize));
            host.Dispose();
            CollectionAssert.AreEqual(new[] { "+Int32", "+String", "-String", "-Int32" }, trace);
        }

        [Test]
        public void KeepsOriginalFailureAndContinuesAfterCleanupErrors()
        {
            var trace = new List<string>();
            var host = new ModuleHost();
            var cause = new Exception("tick");
            var cleanup = new Exception("cleanup");
            host.Register(new Probe<int>(trace) { Updating = () => throw cause });
            host.Register(new Probe<string>(trace) { Stopping = () => throw cleanup });
            host.Initialize();
            var error = Assert.Throws<AggregateException>(() => host.Tick(1, 1));
            CollectionAssert.AreEqual(new[] { cause, cleanup }, error.InnerExceptions);
            host.Dispose();
            CollectionAssert.AreEqual(new[] { "+Int32", "+String", "=Int32", "-String", "-Int32" }, trace);
        }

        [Test]
        public void RejectsReentrantLifecycleCalls()
        {
            var trace = new List<string>();
            using var host = new ModuleHost();
            host.Register(new Probe<int>(trace)
            {
                Starting = () => Assert.Throws<InvalidOperationException>(host.Dispose),
                Updating = () => Assert.Throws<InvalidOperationException>(() => host.Tick(0, 0))
            });
            host.Initialize();
            host.Tick(0, 0);
        }
    }
}
