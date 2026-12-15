using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Studio.Core;
using UnityEngine;

namespace Studio.Input
{
    public enum RebindConflictMode
    {
        /// <summary>Fail and report which actions already use the binding.</summary>
        Reject,
        /// <summary>Give the conflicting actions this action's previous binding.</summary>
        Swap,
        /// <summary>Keep both: one control triggers several actions.</summary>
        AllowDuplicate,
    }

    public readonly struct RebindResult
    {
        public readonly bool Success;
        public readonly string ErrorCode;
        public readonly string Message;
        public readonly IReadOnlyList<string> ConflictingActions;

        private RebindResult(bool ok, string code, string message, IReadOnlyList<string> conflicts)
        {
            Success = ok; ErrorCode = code; Message = message; ConflictingActions = conflicts ?? Array.Empty<string>();
        }

        internal static RebindResult Ok() => new RebindResult(true, null, null, null);
        internal static RebindResult Fail(string code, string message, IReadOnlyList<string> conflicts = null) => new RebindResult(false, code, message, conflicts);
        public override string ToString() => Success ? "Ok" : $"{ErrorCode}: {Message}";
    }

    /// <summary>
    /// The single path from every input source to gameplay. Sources (devices, on-screen controls,
    /// gestures, voice) submit raw signals; gameplay and UI read actions. See <see cref="InputRouter"/>.
    /// </summary>
    public interface IInputService
    {
        InputProfile Profile { get; }
        /// <summary>Live player settings. After changing fields directly, call <see cref="NotifySettingsChanged"/>.</summary>
        InputSettings Settings { get; }
        InputSourceKind ActiveSource { get; }
        float Sensitivity { get; }
        float DeadZone { get; }

        event Action<InputActionEvent> ActionEvent;
        event Action<InputSourceKind> ActiveSourceChanged;
        event Action BindingsChanged;

        IDisposable Subscribe(string actionId, Action<InputActionEvent> handler);
        bool IsActive(string actionId);
        float GetValue(string actionId);
        Vector2 GetVector(string actionId);

        IReadOnlyList<string> GetBindings(string actionId);
        /// <summary>Every distinct binding path in use, for device bridges to subscribe to.</summary>
        IEnumerable<string> AllBindingPaths();
        RebindResult Rebind(string actionId, int bindingIndex, string newPath, RebindConflictMode mode);
        RebindResult RemoveBinding(string actionId, int bindingIndex);
        void ResetBindings(string actionId = null);

        bool IsToggleEnabled(string actionId);
        bool SetToggleEnabled(string actionId, bool enabled);
        bool IsAutoRepeatEnabled(string actionId);
        bool SetAutoRepeatEnabled(string actionId, bool enabled);
        void NotifySettingsChanged();

        void SetContextActive(string context, bool active);
        bool IsContextActive(string context);

        void SubmitButton(string path, bool down, int pointerId = 0);
        void SubmitAxis(string path, float value, int pointerId = 0);
        void SubmitVector(string path, Vector2 value, int pointerId = 0);
        /// <summary>For sources that resolve actions themselves (voice). <paramref name="holderKey"/> separates simultaneous holders.</summary>
        void SubmitActionButton(string actionId, bool down, InputSourceKind source, string holderKey);
        /// <summary>For sources that resolve actions themselves (voice "move left"): drives an axis action directly. Zero releases.</summary>
        void SubmitActionVector(string actionId, Vector2 value, InputSourceKind source, string holderKey);
        /// <summary>True when the action exists in the profile.</summary>
        bool HasAction(string actionId);
        InputActionType TypeOf(string actionId);
        /// <summary>Advance time (unscaled seconds). Drives hold durations and auto-repeat; call once per frame.</summary>
        void Tick(double now);

        void SaveSettings();
    }

    /// <summary>
    /// Default <see cref="IInputService"/>. Engine-light and deterministic: time only moves through
    /// <see cref="Tick"/>, so all behaviour is unit-testable.
    ///
    /// Pipeline per action: holders (one per pressed control/pointer) → raw state (hold time, toggle,
    /// dead zone, sensitivity) → conflict-group resolution → context gate → Started/Performed/Canceled.
    /// </summary>
    public sealed class InputRouter : IInputService, IStudioService
    {
        private const string LogCategory = "Input";

        private sealed class Holder { public Vector2 Value; public long Seq; public InputSourceKind Kind; }

        private sealed class ActionRuntime
        {
            public InputActionDefinition Def;
            public readonly Dictionary<string, Holder> Holders = new Dictionary<string, Holder>();
            public readonly List<ConflictGroup> Groups = new List<ConflictGroup>();
            public bool PhysicalDown;
            public double DownSince;
            public bool Toggled;
            public bool RawActive;
            public long ActivationSeq;
            public bool Effective;
            public Vector2 Value;
            public InputSourceKind Source;
            public double NextRepeat;
            public List<Action<InputActionEvent>> Handlers;
        }

        private readonly ISettingsStore _store;
        private readonly string _settingsKey;
        private readonly Dictionary<string, ActionRuntime> _actions = new Dictionary<string, ActionRuntime>();
        private readonly List<ActionRuntime> _ordered = new List<ActionRuntime>();
        private readonly Dictionary<string, List<ActionRuntime>> _byPath = new Dictionary<string, List<ActionRuntime>>();
        private readonly HashSet<string> _activeContexts = new HashSet<string>();
        private long _seq;
        private double _now;

        public InputProfile Profile { get; }
        public InputSettings Settings { get; private set; }
        public InputSourceKind ActiveSource { get; private set; } = InputSourceKind.None;
        public float Sensitivity => Settings.sensitivity > 0f ? Settings.sensitivity : Profile.defaultSensitivity;
        public float DeadZone => Settings.deadZone >= 0f ? Settings.deadZone : Profile.defaultDeadZone;
        private float RepeatDelay => Settings.repeatDelay > 0f ? Settings.repeatDelay : Profile.defaultRepeatDelay;
        private float RepeatInterval => Settings.repeatInterval > 0f ? Settings.repeatInterval : Profile.defaultRepeatInterval;

        public event Action<InputActionEvent> ActionEvent;
        public event Action<InputSourceKind> ActiveSourceChanged;
        public event Action BindingsChanged;

        /// <param name="store">Where player settings persist. Null keeps them in memory only.</param>
        public InputRouter(InputProfile profile, ISettingsStore store = null)
        {
            Profile = profile ? profile : throw new ArgumentNullException(nameof(profile));
            _store = store;
            _settingsKey = "input." + profile.profileId;

            foreach (var def in profile.actions)
            {
                if (def == null || string.IsNullOrEmpty(def.id) || _actions.ContainsKey(def.id))
                {
                    StudioLog.Warning(LogCategory, $"Skipping invalid or duplicate action '{def?.id}' in profile '{profile.profileId}'.");
                    continue;
                }
                var rt = new ActionRuntime { Def = def };
                _actions.Add(def.id, rt);
                _ordered.Add(rt);
            }
            foreach (var g in profile.conflictGroups)
                foreach (var id in g.actionIds)
                    if (_actions.TryGetValue(id, out var rt)) rt.Groups.Add(g);
            foreach (var c in profile.defaultActiveContexts) _activeContexts.Add(c);

            Settings = LoadSettings();
            RebuildPathIndex();
        }

        // ---- lifecycle -------------------------------------------------------------------------

        public Task InitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task ShutdownAsync()
        {
            SaveSettings();
            return Task.CompletedTask;
        }

        private InputSettings LoadSettings()
        {
            if (_store != null && _store.TryRead(_settingsKey, out var json))
            {
                var loaded = InputSettings.FromJson(json);
                if (loaded != null) return loaded;
                StudioLog.Warning(LogCategory, $"Saved input settings for '{Profile.profileId}' were unreadable; using defaults.");
            }
            return new InputSettings();
        }

        public void SaveSettings() => _store?.Write(_settingsKey, Settings.ToJson());

        // ---- queries ---------------------------------------------------------------------------

        public IDisposable Subscribe(string actionId, Action<InputActionEvent> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            var rt = Get(actionId);
            (rt.Handlers ??= new List<Action<InputActionEvent>>()).Add(handler);
            return new Subscription(() => rt.Handlers.Remove(handler));
        }

        public bool IsActive(string actionId) => Get(actionId).Effective;
        public float GetValue(string actionId) { var rt = Get(actionId); return rt.Effective ? (rt.Def.type == InputActionType.Button ? 1f : rt.Value.x) : 0f; }
        public Vector2 GetVector(string actionId) { var rt = Get(actionId); return rt.Effective ? rt.Value : Vector2.zero; }

        public IReadOnlyList<string> GetBindings(string actionId) => EffectiveBindings(Get(actionId).Def);

        public IEnumerable<string> AllBindingPaths() => _byPath.Keys;

        public bool IsContextActive(string context) => _activeContexts.Contains(context);

        // ---- submission ------------------------------------------------------------------------

        public void SubmitButton(string path, bool down, int pointerId = 0) =>
            SubmitPath(path, down ? Vector2.right : Vector2.zero, pointerId);

        public void SubmitAxis(string path, float value, int pointerId = 0) =>
            SubmitPath(path, new Vector2(value, 0f), pointerId);

        public void SubmitVector(string path, Vector2 value, int pointerId = 0) =>
            SubmitPath(path, value, pointerId);

        private void SubmitPath(string path, Vector2 raw, int pointerId)
        {
            if (string.IsNullOrEmpty(path)) return;
            var kind = BindingPath.KindOf(path);
            if (raw != Vector2.zero) NoteSource(kind);
            if (!_byPath.TryGetValue(path, out var targets)) return;
            var key = pointerId == 0 ? path : path + "#" + pointerId;
            foreach (var rt in targets.ToArray())
            {
                if (!_activeContexts.Contains(rt.Def.context)) continue;
                SetHolder(rt, key, raw, kind);
                Evaluate(rt);
            }
        }

        public void SubmitActionButton(string actionId, bool down, InputSourceKind source, string holderKey)
        {
            var rt = Get(actionId);
            if (down) NoteSource(source);
            if (!_activeContexts.Contains(rt.Def.context)) return;
            SetHolder(rt, "action:" + (holderKey ?? source.ToString()), down ? Vector2.right : Vector2.zero, source);
            Evaluate(rt);
        }

        public void SubmitActionVector(string actionId, Vector2 value, InputSourceKind source, string holderKey)
        {
            var rt = Get(actionId);
            if (value != Vector2.zero) NoteSource(source);
            if (!_activeContexts.Contains(rt.Def.context)) return;
            SetHolder(rt, "action:" + (holderKey ?? source.ToString()), value, source);
            Evaluate(rt);
        }

        public bool HasAction(string actionId) => actionId != null && _actions.ContainsKey(actionId);
        public InputActionType TypeOf(string actionId) => Get(actionId).Def.type;

        public void Tick(double now)
        {
            if (now < _now) return; // time never goes backwards
            _now = now;
            foreach (var rt in _ordered)
            {
                if (rt.Def.type != InputActionType.Button) continue;
                if (rt.PhysicalDown && !rt.RawActive && rt.Def.holdSeconds > 0f && !IsToggleEnabled(rt.Def.id)) Evaluate(rt);
                if (rt.Effective && rt.PhysicalDown && !IsToggleEnabled(rt.Def.id) && IsAutoRepeatEnabled(rt.Def.id) && _now >= rt.NextRepeat)
                {
                    rt.NextRepeat = _now + RepeatInterval;
                    Emit(rt, InputPhase.Performed);
                }
            }
        }

        // ---- contexts and per-action options ----------------------------------------------------

        public void SetContextActive(string context, bool active)
        {
            if (active) { _activeContexts.Add(context); return; }
            if (!_activeContexts.Remove(context)) return;
            foreach (var rt in _ordered)
                if (rt.Def.context == context) Release(rt); // nothing stays stuck "held" in a hidden context
        }

        public bool IsToggleEnabled(string actionId) => Get(actionId).Def.allowToggle && Settings.toggleActions.Contains(actionId);

        public bool SetToggleEnabled(string actionId, bool enabled)
        {
            var rt = Get(actionId);
            if (enabled && !rt.Def.allowToggle) return false;
            Settings.toggleActions.Remove(actionId);
            if (enabled) Settings.toggleActions.Add(actionId);
            rt.Toggled = false;
            Evaluate(rt);
            return true;
        }

        public bool IsAutoRepeatEnabled(string actionId)
        {
            var def = Get(actionId).Def;
            if (!def.allowAutoRepeat) return false;
            if (Settings.autoRepeatOn.Contains(actionId)) return true;
            if (Settings.autoRepeatOff.Contains(actionId)) return false;
            return def.autoRepeatByDefault;
        }

        public bool SetAutoRepeatEnabled(string actionId, bool enabled)
        {
            var def = Get(actionId).Def;
            if (enabled && !def.allowAutoRepeat) return false;
            Settings.autoRepeatOn.Remove(actionId);
            Settings.autoRepeatOff.Remove(actionId);
            (enabled ? Settings.autoRepeatOn : Settings.autoRepeatOff).Add(actionId);
            return true;
        }

        public void NotifySettingsChanged()
        {
            foreach (var rt in _ordered) Evaluate(rt);
        }

        // ---- rebinding -------------------------------------------------------------------------

        public RebindResult Rebind(string actionId, int bindingIndex, string newPath, RebindConflictMode mode)
        {
            if (!_actions.TryGetValue(actionId ?? "", out var rt)) return RebindResult.Fail("rebind.unknown_action", $"No action '{actionId}'.");
            if (!rt.Def.rebindable) return RebindResult.Fail("rebind.locked", $"'{actionId}' cannot be rebound.");
            if (!BindingPath.IsWellFormed(newPath)) return RebindResult.Fail("rebind.malformed", $"'{newPath}' is not a valid binding.");
            var shape = InputProfileValidator.ShapeError(rt.Def.type, newPath);
            if (shape != null) return RebindResult.Fail("rebind.shape", shape);

            var mine = new List<string>(EffectiveBindings(rt.Def));
            if (bindingIndex < 0 || bindingIndex > mine.Count) return RebindResult.Fail("rebind.index", $"Index {bindingIndex} is out of range.");
            string oldPath = bindingIndex < mine.Count ? mine[bindingIndex] : null;
            if (oldPath == newPath) return RebindResult.Ok();

            var conflicts = new List<ActionRuntime>();
            foreach (var other in _ordered)
                if (other != rt && other.Def.context == rt.Def.context && Includes(EffectiveBindings(other.Def), newPath))
                    conflicts.Add(other);

            var conflictIds = conflicts.ConvertAll(c => c.Def.id);
            if (conflicts.Count > 0 && mode == RebindConflictMode.Reject)
                return RebindResult.Fail("rebind.conflict", $"'{newPath}' is already used by {string.Join(", ", conflictIds)}.", conflictIds);

            // Stage all changes, check the touch rule for every touched action, then commit.
            var staged = new Dictionary<ActionRuntime, List<string>>();
            if (bindingIndex < mine.Count) mine[bindingIndex] = newPath; else mine.Add(newPath);
            staged[rt] = mine;
            if (mode == RebindConflictMode.Swap)
            {
                foreach (var c in conflicts)
                {
                    if (!c.Def.rebindable) return RebindResult.Fail("rebind.locked", $"'{c.Def.id}' uses '{newPath}' and cannot be rebound.", conflictIds);
                    var theirs = new List<string>(EffectiveBindings(c.Def));
                    int i = theirs.IndexOf(newPath);
                    if (oldPath != null && !theirs.Contains(oldPath)) theirs[i] = oldPath; else theirs.RemoveAt(i);
                    staged[c] = theirs;
                }
            }
            foreach (var kv in staged)
                if (!HasTouchBinding(kv.Value))
                    return RebindResult.Fail("rebind.no_touch", $"'{kv.Key.Def.id}' would have no touch control left.", conflictIds);

            foreach (var kv in staged) SetOverride(kv.Key, kv.Value);
            CommitBindingChange();
            return RebindResult.Ok();
        }

        public RebindResult RemoveBinding(string actionId, int bindingIndex)
        {
            if (!_actions.TryGetValue(actionId ?? "", out var rt)) return RebindResult.Fail("rebind.unknown_action", $"No action '{actionId}'.");
            if (!rt.Def.rebindable) return RebindResult.Fail("rebind.locked", $"'{actionId}' cannot be rebound.");
            var mine = new List<string>(EffectiveBindings(rt.Def));
            if (bindingIndex < 0 || bindingIndex >= mine.Count) return RebindResult.Fail("rebind.index", $"Index {bindingIndex} is out of range.");
            mine.RemoveAt(bindingIndex);
            if (!HasTouchBinding(mine)) return RebindResult.Fail("rebind.no_touch", $"'{actionId}' would have no touch control left.");
            SetOverride(rt, mine);
            CommitBindingChange();
            return RebindResult.Ok();
        }

        public void ResetBindings(string actionId = null)
        {
            if (actionId == null) Settings.bindingOverrides.Clear();
            else Settings.bindingOverrides.RemoveAll(o => o.actionId == actionId);
            CommitBindingChange();
        }

        // ---- internals -------------------------------------------------------------------------

        private ActionRuntime Get(string actionId)
        {
            if (actionId != null && _actions.TryGetValue(actionId, out var rt)) return rt;
            throw new ArgumentException($"Unknown input action '{actionId}' in profile '{Profile.profileId}'.", nameof(actionId));
        }

        private IReadOnlyList<string> EffectiveBindings(InputActionDefinition def)
        {
            var o = Settings.FindOverride(def.id);
            return o != null ? o.paths : def.defaultBindings;
        }

        private static bool Includes(IReadOnlyList<string> paths, string path)
        {
            for (int i = 0; i < paths.Count; i++) if (paths[i] == path) return true;
            return false;
        }

        private static bool HasTouchBinding(List<string> paths)
        {
            foreach (var p in paths) if (BindingPath.IsTouchCapable(p)) return true;
            return false;
        }

        private void SetOverride(ActionRuntime rt, List<string> paths)
        {
            var o = Settings.FindOverride(rt.Def.id);
            if (o == null) { o = new BindingOverride { actionId = rt.Def.id }; Settings.bindingOverrides.Add(o); }
            o.paths = paths;
        }

        private void CommitBindingChange()
        {
            foreach (var rt in _ordered) Release(rt); // a remapped control must not leave an action held
            RebuildPathIndex();
            BindingsChanged?.Invoke();
        }

        private void RebuildPathIndex()
        {
            _byPath.Clear();
            foreach (var rt in _ordered)
                foreach (var p in EffectiveBindings(rt.Def))
                {
                    if (!_byPath.TryGetValue(p, out var list)) _byPath[p] = list = new List<ActionRuntime>();
                    if (!list.Contains(rt)) list.Add(rt);
                }
        }

        private void NoteSource(InputSourceKind kind)
        {
            if (kind == InputSourceKind.None || kind == ActiveSource) return;
            ActiveSource = kind;
            ActiveSourceChanged?.Invoke(kind);
        }

        private void SetHolder(ActionRuntime rt, string key, Vector2 raw, InputSourceKind kind)
        {
            if (raw == Vector2.zero) rt.Holders.Remove(key);
            else
            {
                if (!rt.Holders.TryGetValue(key, out var h)) rt.Holders[key] = h = new Holder();
                h.Value = raw; h.Seq = ++_seq; h.Kind = kind;
            }
        }

        private void Release(ActionRuntime rt)
        {
            rt.Holders.Clear();
            rt.PhysicalDown = false;
            rt.Toggled = false;
            Evaluate(rt);
        }

        private void Evaluate(ActionRuntime rt)
        {
            bool raw;
            Vector2 value;
            if (rt.Def.type == InputActionType.Button)
            {
                bool physical = rt.Holders.Count > 0;
                if (physical && !rt.PhysicalDown)
                {
                    rt.PhysicalDown = true;
                    rt.DownSince = _now;
                    if (IsToggleEnabled(rt.Def.id)) rt.Toggled = !rt.Toggled;
                }
                else if (!physical) rt.PhysicalDown = false;

                if (IsToggleEnabled(rt.Def.id)) raw = rt.Toggled;
                else raw = rt.PhysicalDown && _now - rt.DownSince >= rt.Def.holdSeconds * Mathf.Max(0f, Settings.holdDurationScale) - 1e-9;
                value = raw ? Vector2.right : Vector2.zero;
            }
            else
            {
                Holder latest = null;
                foreach (var h in rt.Holders.Values) if (latest == null || h.Seq > latest.Seq) latest = h;
                var rawVec = latest?.Value ?? Vector2.zero;
                value = rt.Def.type == InputActionType.Axis2D
                    ? AxisProcessing.Shape(rawVec, DeadZone, Sensitivity)
                    : new Vector2(AxisProcessing.Shape(rawVec.x, DeadZone, Sensitivity), 0f);
                raw = value != Vector2.zero;
            }

            Holder newest = null;
            foreach (var h in rt.Holders.Values) if (newest == null || h.Seq > newest.Seq) newest = h;
            if (newest != null) rt.Source = newest.Kind;
            bool valueChanged = value != rt.Value;
            rt.Value = value;
            if (raw && !rt.RawActive) rt.ActivationSeq = ++_seq;
            bool rawChanged = raw != rt.RawActive;
            rt.RawActive = raw;

            if (rt.Groups.Count == 0) UpdateEffective(rt, valueChanged);
            else if (rawChanged || valueChanged)
            {
                foreach (var g in rt.Groups)
                    foreach (var id in g.actionIds)
                        if (_actions.TryGetValue(id, out var member)) UpdateEffective(member, member == rt && valueChanged);
            }
        }

        private bool ComputeEffective(ActionRuntime rt)
        {
            if (!rt.RawActive || !_activeContexts.Contains(rt.Def.context)) return false;
            foreach (var g in rt.Groups)
            {
                int activeCount = 0;
                long best = rt.ActivationSeq;
                foreach (var id in g.actionIds)
                {
                    if (!_actions.TryGetValue(id, out var m) || !m.RawActive) continue;
                    activeCount++;
                    if (g.policy == ConflictPolicy.LastWins && m.ActivationSeq > best) return false;
                    if (g.policy == ConflictPolicy.FirstWins && m.ActivationSeq < best) return false;
                }
                if (g.policy == ConflictPolicy.Neutral && activeCount > 1) return false;
            }
            return true;
        }

        private void UpdateEffective(ActionRuntime rt, bool valueChanged)
        {
            bool now = ComputeEffective(rt);
            if (now && !rt.Effective)
            {
                rt.Effective = true;
                rt.NextRepeat = _now + RepeatDelay;
                Emit(rt, InputPhase.Started);
            }
            else if (!now && rt.Effective)
            {
                rt.Effective = false;
                Emit(rt, InputPhase.Canceled);
            }
            else if (now && valueChanged && rt.Def.type != InputActionType.Button)
            {
                Emit(rt, InputPhase.Performed);
            }
        }

        private void Emit(ActionRuntime rt, InputPhase phase)
        {
            var v = phase == InputPhase.Canceled ? Vector2.zero : rt.Value;
            var e = new InputActionEvent(rt.Def.id, phase, v.x, v, rt.Source);
            if (rt.Handlers != null)
                foreach (var h in rt.Handlers.ToArray()) Safe(h, e);
            if (ActionEvent != null)
                foreach (Action<InputActionEvent> h in ActionEvent.GetInvocationList()) Safe(h, e);
        }

        private static void Safe(Action<InputActionEvent> handler, InputActionEvent e)
        {
            try { handler(e); }
            catch (Exception ex) { StudioLog.Error(LogCategory, $"Handler for {e.ActionId} threw.", ex); }
        }

        private sealed class Subscription : IDisposable
        {
            private Action _dispose;
            public Subscription(Action dispose) { _dispose = dispose; }
            public void Dispose() { _dispose?.Invoke(); _dispose = null; }
        }
    }
}
