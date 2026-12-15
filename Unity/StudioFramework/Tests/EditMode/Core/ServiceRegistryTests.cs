using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Studio.Core.Tests
{
    public class ServiceRegistryTests
    {
        private interface IA { }
        private interface IB { }
        private interface IC { }

        private sealed class Recorder : IA, IB, IC, IStudioService
        {
            private readonly string _name;
            private readonly List<string> _log;
            private readonly bool _failOnInit;

            public Recorder(string name, List<string> log, bool failOnInit = false)
            {
                _name = name; _log = log; _failOnInit = failOnInit;
            }

            public Task InitializeAsync(CancellationToken cancellationToken)
            {
                if (_failOnInit) throw new InvalidOperationException("boom");
                _log.Add("init " + _name);
                return Task.CompletedTask;
            }

            public Task ShutdownAsync()
            {
                _log.Add("stop " + _name);
                return Task.CompletedTask;
            }
        }

        // Services here complete synchronously, so blocking on the task cannot deadlock.
        private static Result Start(ServiceRegistry r) => r.StartAsync().GetAwaiter().GetResult();

        [Test]
        public void Starts_in_dependency_order_and_stops_in_reverse()
        {
            var log = new List<string>();
            var r = new ServiceRegistry();
            r.Register<IC>(new Recorder("C", log), typeof(IB));
            r.Register<IB>(new Recorder("B", log), typeof(IA));
            r.Register<IA>(new Recorder("A", log));

            Assert.IsTrue(Start(r).IsSuccess);
            Assert.AreEqual(ServiceRegistry.RegistryState.Running, r.State);
            r.ShutdownAsync().GetAwaiter().GetResult();

            CollectionAssert.AreEqual(new[] { "init A", "init B", "init C", "stop C", "stop B", "stop A" }, log);
            Assert.AreEqual(ServiceRegistry.RegistryState.Stopped, r.State);
        }

        [Test]
        public void Independent_services_keep_registration_order()
        {
            var log = new List<string>();
            var r = new ServiceRegistry();
            r.Register<IB>(new Recorder("B", log));
            r.Register<IA>(new Recorder("A", log));
            Assert.IsTrue(Start(r).IsSuccess);
            CollectionAssert.AreEqual(new[] { "init B", "init A" }, log);
        }

        [Test]
        public void Missing_dependency_fails_before_anything_starts()
        {
            var log = new List<string>();
            var r = new ServiceRegistry();
            r.Register<IA>(new Recorder("A", log), typeof(IB));
            var result = Start(r);
            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual("registry.missing_dependency", result.Error.Code);
            Assert.IsEmpty(log);
        }

        [Test]
        public void Cycle_is_reported()
        {
            var r = new ServiceRegistry();
            r.Register<IA>(new Recorder("A", new List<string>()), typeof(IB));
            r.Register<IB>(new Recorder("B", new List<string>()), typeof(IA));
            var order = r.ComputeStartOrder();
            Assert.IsFalse(order.IsSuccess);
            Assert.AreEqual("registry.cycle", order.Error.Code);
            StringAssert.Contains("IA", order.Error.Message);
        }

        [Test]
        public void Failed_init_rolls_back_started_services()
        {
            var log = new List<string>();
            var r = new ServiceRegistry();
            r.Register<IA>(new Recorder("A", log));
            r.Register<IB>(new Recorder("B", log, failOnInit: true), typeof(IA));
            var result = Start(r);
            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual("registry.init_failed", result.Error.Code);
            Assert.AreEqual(ServiceRegistry.RegistryState.Failed, r.State);
            CollectionAssert.AreEqual(new[] { "init A", "stop A" }, log);
        }

        [Test]
        public void Cancelled_start_rolls_back()
        {
            var log = new List<string>();
            var r = new ServiceRegistry();
            r.Register<IA>(new Recorder("A", log));
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                var result = r.StartAsync(cts.Token).GetAwaiter().GetResult();
                Assert.AreEqual("registry.cancelled", result.Error.Code);
            }
            Assert.IsEmpty(log);
        }

        [Test]
        public void Resolve_and_registration_rules()
        {
            var r = new ServiceRegistry();
            var a = new Recorder("A", new List<string>());
            r.Register<IA>(a);
            Assert.AreSame(a, r.Resolve<IA>());
            Assert.IsFalse(r.TryResolve<IB>(out _));
            Assert.Throws<InvalidOperationException>(() => r.Register<IA>(a));
            Assert.IsTrue(Start(r).IsSuccess);
            Assert.Throws<InvalidOperationException>(() => r.Register<IB>(a));
        }
    }
}
