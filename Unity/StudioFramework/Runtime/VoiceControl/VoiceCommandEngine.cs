using System;
using System.Collections.Generic;

namespace Studio.VoiceControl
{
    public readonly struct SpeechHypothesis
    {
        public readonly string Text;
        /// <summary>Recogniser confidence 0..1. Providers that give none should pass 0.8.</summary>
        public readonly float Confidence;
        public SpeechHypothesis(string text, float confidence) { Text = text ?? ""; Confidence = Math.Max(0f, Math.Min(1f, confidence)); }
    }

    public enum VoiceOutcome
    {
        Execute,
        NeedsConfirmation,
        Confirmed,
        Cancelled,
        Ambiguous,
        LowConfidence,
        NoMatch,
        NotAvailableHere,
        SensitiveBlocked,
        Duplicate,
        CoolingDown,
    }

    public sealed class VoiceDecision
    {
        public VoiceOutcome Outcome;
        public VoiceCommandDefinition Command;
        public VoiceModifier Modifier;
        public string Heard = "";
        public float Confidence;
        public readonly List<VoiceCommandDefinition> Alternatives = new List<VoiceCommandDefinition>();

        public bool Executes => Outcome == VoiceOutcome.Execute || Outcome == VoiceOutcome.Confirmed;
        public override string ToString() => $"{Outcome} {Command?.id} '{Heard}' {Confidence:0.00}";
    }

    /// <summary>
    /// Turns recogniser hypotheses into validated decisions. Rules, in order:
    /// 1. Split chained commands ("jump then move left").
    /// 2. Score every command phrase against every hypothesis; combined confidence = recogniser × match.
    /// 3. Reject weak matches (below minimum match or minimum confidence) rather than guess.
    /// 4. If two different commands score within the ambiguity margin, ask instead of acting.
    /// 5. Commands outside the active context are reported as "not available here".
    /// 6. Safety: confirm-required commands wait for "confirm"; never-by-voice commands are blocked and
    ///    handed to the UI to finish by touch.
    /// 7. Drop duplicates (the same final result delivered twice) and respect per-command cooldowns.
    /// </summary>
    public sealed class VoiceCommandEngine
    {
        public const float MinimumMatch = 0.78f;
        public const float AmbiguityMargin = 0.08f;
        public const double DuplicateWindowSeconds = 0.6;
        public const double ConfirmationTimeoutSeconds = 10;

        private readonly VoiceCommandRegistry _registry;
        private readonly Func<VoiceCommandParser> _parser;
        private readonly Func<float> _minConfidence;
        private readonly Func<ICollection<string>> _activeContexts;
        private readonly Dictionary<string, double> _lastExecuted = new Dictionary<string, double>();
        private readonly Dictionary<string, List<(string text, VoiceCommandDefinition cmd)>> _phraseCache = new Dictionary<string, List<(string, VoiceCommandDefinition)>>();
        private VoiceDecision _pending;
        private double _pendingExpiry;

        public VoiceCommandEngine(VoiceCommandRegistry registry, Func<VoiceCommandParser> parser, Func<float> minConfidence, Func<ICollection<string>> activeContexts)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _parser = parser ?? throw new ArgumentNullException(nameof(parser));
            _minConfidence = minConfidence ?? (() => 0.55f);
            _activeContexts = activeContexts ?? (() => Array.Empty<string>());
            _registry.Changed += _phraseCache.Clear;
        }

        public VoiceDecision Pending => _pending;

        public bool IsAvailable(VoiceCommandDefinition c)
        {
            if (c.kind == VoiceCommandKind.System || c.contexts == null || c.contexts.Count == 0) return true;
            var active = _activeContexts();
            foreach (var ctx in c.contexts) if (active.Contains(ctx)) return true;
            return false;
        }

        public List<VoiceCommandDefinition> AvailableCommands()
        {
            var list = new List<VoiceCommandDefinition>();
            foreach (var c in _registry.All()) if (IsAvailable(c)) list.Add(c);
            return list;
        }

        public List<VoiceDecision> Process(IReadOnlyList<SpeechHypothesis> hypotheses, double now)
        {
            var results = new List<VoiceDecision>();
            if (hypotheses == null || hypotheses.Count == 0) return results;
            if (_pending != null && now > _pendingExpiry) _pending = null;

            var parser = _parser();
            // Chain splitting uses the top hypothesis; the n-best list is used for single commands.
            var segments = parser.SplitSequence(hypotheses[0].Text);
            if (segments.Count > 1)
            {
                foreach (var seg in segments)
                {
                    var d = Decide(new[] { new SpeechHypothesis(seg, hypotheses[0].Confidence) }, now, parser);
                    results.Add(d);
                    if (!d.Executes) break; // don't run "then" steps after a step failed
                }
                return results;
            }
            results.Add(Decide(hypotheses, now, parser));
            return results;
        }

        private VoiceDecision Decide(IReadOnlyList<SpeechHypothesis> hypotheses, double now, VoiceCommandParser parser)
        {
            var decision = new VoiceDecision { Heard = hypotheses[0].Text };
            var phrases = PhrasesFor(parser);

            // Best score per command across all hypotheses.
            var scores = new Dictionary<VoiceCommandDefinition, (float combined, float match, VoiceModifier mod)>();
            foreach (var h in hypotheses)
            {
                var u = parser.Normalize(h.Text);
                if (u.Text.Length == 0) continue;
                foreach (var (text, cmd) in phrases)
                {
                    float match = VoiceCommandParser.Similarity(u.Text, text);
                    float combined = match * h.Confidence;
                    if (!scores.TryGetValue(cmd, out var best) || combined > best.combined) scores[cmd] = (combined, match, u.Modifier);
                }
            }

            VoiceCommandDefinition top = null, second = null, topAnywhere = null;
            (float combined, float match, VoiceModifier mod) topScore = default, secondScore = default, anywhereScore = default;
            foreach (var kv in scores)
            {
                if (kv.Value.match < MinimumMatch) continue;
                if (topAnywhere == null || kv.Value.combined > anywhereScore.combined) { topAnywhere = kv.Key; anywhereScore = kv.Value; }
                if (!IsAvailable(kv.Key)) continue;
                if (top == null || kv.Value.combined > topScore.combined) { second = top; secondScore = topScore; top = kv.Key; topScore = kv.Value; }
                else if (second == null || kv.Value.combined > secondScore.combined) { second = kv.Key; secondScore = kv.Value; }
            }

            if (top == null)
            {
                if (topAnywhere != null)
                {
                    decision.Outcome = VoiceOutcome.NotAvailableHere;
                    decision.Command = topAnywhere;
                    decision.Confidence = anywhereScore.combined;
                }
                else decision.Outcome = VoiceOutcome.NoMatch;
                return decision;
            }

            decision.Command = top;
            decision.Confidence = topScore.combined;
            decision.Modifier = topScore.mod;

            if (topScore.combined < _minConfidence()) { decision.Outcome = VoiceOutcome.LowConfidence; return decision; }
            // Compare phrase-match quality, not confidence-weighted scores, so the margin doesn't shrink when the recogniser is less sure.
            if (second != null && second.id != top.id && topScore.match - secondScore.match < AmbiguityMargin)
            {
                decision.Outcome = VoiceOutcome.Ambiguous;
                decision.Alternatives.Add(top);
                decision.Alternatives.Add(second);
                return decision;
            }

            if (top.kind == VoiceCommandKind.System && top.system == SystemCommand.Confirm)
            {
                if (_pending == null) { decision.Outcome = VoiceOutcome.NoMatch; return decision; }
                var confirmed = _pending;
                _pending = null;
                confirmed.Outcome = VoiceOutcome.Confirmed;
                _lastExecuted[confirmed.Command.id] = now;
                return confirmed;
            }
            if (top.kind == VoiceCommandKind.System && top.system == SystemCommand.Cancel && _pending != null)
            {
                decision.Command = _pending.Command;
                _pending = null;
                decision.Outcome = VoiceOutcome.Cancelled;
                return decision;
            }

            if (_lastExecuted.TryGetValue(top.id, out var last))
            {
                if (now - last < DuplicateWindowSeconds) { decision.Outcome = VoiceOutcome.Duplicate; return decision; }
                if (now - last < top.cooldownSeconds) { decision.Outcome = VoiceOutcome.CoolingDown; return decision; }
            }

            switch (top.safety)
            {
                case VoiceSafety.NeverByVoiceAlone:
                    decision.Outcome = VoiceOutcome.SensitiveBlocked;
                    return decision;
                case VoiceSafety.ConfirmRequired:
                    decision.Outcome = VoiceOutcome.NeedsConfirmation;
                    _pending = decision;
                    _pendingExpiry = now + ConfirmationTimeoutSeconds;
                    return decision;
            }

            decision.Outcome = VoiceOutcome.Execute;
            _lastExecuted[top.id] = now;
            return decision;
        }

        private List<(string, VoiceCommandDefinition)> PhrasesFor(VoiceCommandParser parser)
        {
            if (_phraseCache.TryGetValue(parser.Language, out var cached)) return cached;
            var list = new List<(string, VoiceCommandDefinition)>();
            foreach (var c in _registry.All())
                foreach (var p in c.PhrasesFor(parser.Language))
                {
                    var n = parser.Normalize(p).Text;
                    if (n.Length > 0) list.Add((n, c));
                }
            _phraseCache[parser.Language] = list;
            return list;
        }
    }
}
