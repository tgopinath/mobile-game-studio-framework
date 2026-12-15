using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Studio.Core
{
    /// <summary>
    /// Explicit composition root for framework and game services.
    /// Services are registered against a contract interface with their declared dependencies,
    /// then started in dependency order (ties keep registration order) and stopped in reverse.
    /// No reflection, no hidden globals: a game builds one registry in its bootstrap scene.
    /// </summary>
    public sealed class ServiceRegistry
    {
        public enum RegistryState { Registering, Starting, Running, Stopped, Failed }

        private sealed class Entry
        {
            public Type Contract;
            public object Instance;
            public Type[] DependsOn;
            public int Order;
        }

        private const string LogCategory = "ServiceRegistry";
        private readonly Dictionary<Type, Entry> _entries = new Dictionary<Type, Entry>();
        private readonly List<Entry> _started = new List<Entry>();

        public RegistryState State { get; private set; } = RegistryState.Registering;

        /// <summary>Registers <paramref name="instance"/> as the implementation of <typeparamref name="TContract"/>.</summary>
        /// <param name="dependsOn">Contracts that must be initialised before this one.</param>
        public void Register<TContract>(TContract instance, params Type[] dependsOn) where TContract : class
        {
            if (State != RegistryState.Registering)
                throw new InvalidOperationException($"Cannot register services while the registry is {State}.");
            if (instance == null) throw new ArgumentNullException(nameof(instance));
            var contract = typeof(TContract);
            if (_entries.ContainsKey(contract))
                throw new InvalidOperationException($"{contract.Name} is already registered.");
            _entries.Add(contract, new Entry
            {
                Contract = contract,
                Instance = instance,
                DependsOn = dependsOn ?? Array.Empty<Type>(),
                Order = _entries.Count,
            });
        }

        public bool IsRegistered<TContract>() where TContract : class => _entries.ContainsKey(typeof(TContract));

        public TContract Resolve<TContract>() where TContract : class
        {
            if (TryResolve<TContract>(out var service)) return service;
            throw new InvalidOperationException($"No service registered for {typeof(TContract).Name}.");
        }

        public bool TryResolve<TContract>(out TContract service) where TContract : class
        {
            if (_entries.TryGetValue(typeof(TContract), out var e)) { service = (TContract)e.Instance; return true; }
            service = null;
            return false;
        }

        /// <summary>The order services will start in, or a failure naming a missing dependency or cycle.</summary>
        public Result<IReadOnlyList<Type>> ComputeStartOrder()
        {
            var ordered = TopologicalOrder(out var error);
            if (ordered == null) return Result<IReadOnlyList<Type>>.Fail(error);
            var types = new List<Type>(ordered.Count);
            foreach (var e in ordered) types.Add(e.Contract);
            return Result<IReadOnlyList<Type>>.Ok(types);
        }

        /// <summary>
        /// Initialises every <see cref="IStudioService"/> in dependency order. If one fails or is
        /// cancelled, services already started are shut down in reverse order and a failure is returned.
        /// </summary>
        public async Task<Result> StartAsync(CancellationToken cancellationToken = default)
        {
            if (State != RegistryState.Registering)
                return Result.Fail("registry.state", $"StartAsync called while the registry is {State}.");

            var ordered = TopologicalOrder(out var orderError);
            if (ordered == null) { State = RegistryState.Failed; return Result.Fail(orderError); }

            State = RegistryState.Starting;
            foreach (var entry in ordered)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    await StopStartedAsync();
                    State = RegistryState.Failed;
                    return Result.Fail("registry.cancelled", "Start-up was cancelled.");
                }
                if (!(entry.Instance is IStudioService service)) continue; // plain value services need no lifecycle
                try
                {
                    await service.InitializeAsync(cancellationToken);
                    _started.Add(entry);
                }
                catch (Exception ex)
                {
                    StudioLog.Error(LogCategory, $"{entry.Contract.Name} failed to initialise.", ex);
                    await StopStartedAsync();
                    State = RegistryState.Failed;
                    return Result.Fail("registry.init_failed", $"{entry.Contract.Name} failed to initialise: {ex.Message}");
                }
            }
            State = RegistryState.Running;
            return Result.Ok();
        }

        /// <summary>Shuts down started services in reverse start order. Safe to call more than once.</summary>
        public async Task ShutdownAsync()
        {
            if (State == RegistryState.Stopped) return;
            await StopStartedAsync();
            State = RegistryState.Stopped;
        }

        private async Task StopStartedAsync()
        {
            for (int i = _started.Count - 1; i >= 0; i--)
            {
                var entry = _started[i];
                try { await ((IStudioService)entry.Instance).ShutdownAsync(); }
                catch (Exception ex) { StudioLog.Error(LogCategory, $"{entry.Contract.Name} threw during shutdown.", ex); }
            }
            _started.Clear();
        }

        // Kahn's algorithm; among ready nodes the earliest-registered goes first, so order is deterministic.
        private List<Entry> TopologicalOrder(out Error error)
        {
            error = default;
            var remaining = new Dictionary<Entry, int>();
            var dependents = new Dictionary<Entry, List<Entry>>();
            foreach (var e in _entries.Values)
            {
                remaining[e] = 0;
                dependents[e] = new List<Entry>();
            }
            foreach (var e in _entries.Values)
            {
                foreach (var dep in e.DependsOn)
                {
                    if (dep == null || !_entries.TryGetValue(dep, out var d))
                    {
                        error = new Error("registry.missing_dependency",
                            $"{e.Contract.Name} depends on {dep?.Name ?? "null"}, which is not registered.");
                        return null;
                    }
                    if (d == e)
                    {
                        error = new Error("registry.cycle", $"{e.Contract.Name} depends on itself.");
                        return null;
                    }
                    remaining[e]++;
                    dependents[d].Add(e);
                }
            }

            var ready = new List<Entry>();
            foreach (var kv in remaining) if (kv.Value == 0) ready.Add(kv.Key);
            var result = new List<Entry>(_entries.Count);
            while (ready.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < ready.Count; i++) if (ready[i].Order < ready[best].Order) best = i;
                var next = ready[best];
                ready.RemoveAt(best);
                result.Add(next);
                foreach (var child in dependents[next])
                    if (--remaining[child] == 0) ready.Add(child);
            }

            if (result.Count != _entries.Count)
            {
                var stuck = new List<string>();
                foreach (var kv in remaining) if (kv.Value > 0) stuck.Add(kv.Key.Contract.Name);
                stuck.Sort(StringComparer.Ordinal);
                error = new Error("registry.cycle", "Dependency cycle among: " + string.Join(", ", stuck));
                return null;
            }
            return result;
        }
    }
}
