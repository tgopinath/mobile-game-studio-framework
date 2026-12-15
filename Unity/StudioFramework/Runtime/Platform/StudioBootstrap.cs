using System;
using System.Threading;
using Studio.Core;
using UnityEngine;

namespace Studio.Platform
{
    /// <summary>
    /// Composition root for a game. Put one subclass in the first scene. It survives scene loads,
    /// checks framework compatibility, registers itself as <see cref="IAppLifecycle"/>, asks the game to
    /// register its services, then starts them in dependency order.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public abstract class StudioBootstrap : MonoBehaviour, IAppLifecycle
    {
        [Tooltip("Framework version this game was built and tested against.")]
        [SerializeField] private string requiredFrameworkVersion = FrameworkInfo.VersionString;

        private static UnityLogSink _logSink;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();

        public static StudioBootstrap Instance { get; private set; }
        public ServiceRegistry Services { get; private set; }
        /// <summary>Null until start-up finishes.</summary>
        public Result? StartResult { get; private set; }
        public event Action<Result> Started;

        public bool IsPaused { get; private set; }
        public bool HasFocus { get; private set; } = true;
        public event Action Paused;
        public event Action Resumed;
        public event Action<bool> FocusChanged;
        public event Action Quitting;

        /// <summary>Register framework and game services here. Called once, before start-up.</summary>
        protected abstract void RegisterServices(ServiceRegistry services);

        /// <summary>Called when the framework is incompatible or a service fails to start. Show a recoverable error screen.</summary>
        protected virtual void OnStartFailed(Result result) => StudioLog.Error("Bootstrap", result.ToString());

        protected virtual void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);
            if (_logSink == null) { _logSink = new UnityLogSink(); StudioLog.AddSink(_logSink); }
        }

        protected virtual async void Start()
        {
            if (Instance != this) return;
            var compat = FrameworkInfo.EnsureCompatible(requiredFrameworkVersion);
            if (!compat.IsSuccess) { Finish(compat); return; }

            Services = new ServiceRegistry();
            Services.Register<IAppLifecycle>(this);
            try { RegisterServices(Services); }
            catch (Exception ex)
            {
                StudioLog.Error("Bootstrap", "RegisterServices threw.", ex);
                Finish(Result.Fail("bootstrap.register_failed", ex.Message));
                return;
            }
            Finish(await Services.StartAsync(_lifetime.Token));
        }

        private void Finish(Result result)
        {
            StartResult = result;
            if (!result.IsSuccess) OnStartFailed(result);
            Started?.Invoke(result);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused == IsPaused) return;
            IsPaused = paused;
            if (paused) Paused?.Invoke(); else Resumed?.Invoke();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (focus == HasFocus) return;
            HasFocus = focus;
            FocusChanged?.Invoke(focus);
        }

        private void OnApplicationQuit()
        {
            Quitting?.Invoke();
            _lifetime.Cancel();
            // Unity does not wait for async work at quit: services must save synchronously on Paused/Quitting.
            _ = Services?.ShutdownAsync();
        }

        protected virtual void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            _lifetime.Cancel();
            _ = Services?.ShutdownAsync();
        }
    }
}
