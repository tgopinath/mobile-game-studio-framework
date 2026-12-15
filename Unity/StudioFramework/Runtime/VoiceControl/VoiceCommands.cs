using System;
using System.Collections.Generic;
using UnityEngine;

namespace Studio.VoiceControl
{
    public enum VoiceCommandKind
    {
        /// <summary>Tap a button action ("jump").</summary>
        Press,
        /// <summary>Hold a button action for holdSeconds or until "stop" ("crouch").</summary>
        Hold,
        /// <summary>Drive a movement action in a direction ("move left").</summary>
        Move,
        /// <summary>Ask the UI to do something ("open settings", "go back").</summary>
        Ui,
        /// <summary>Voice-control itself: stop, confirm, cancel, help, voice off.</summary>
        System,
    }

    public enum VoiceSafety
    {
        Normal,
        /// <summary>Leave room, restart, quit match, social actions: ask "are you sure?" first.</summary>
        ConfirmRequired,
        /// <summary>Purchases, account deletion, permanent changes: voice may open the screen, never complete it.</summary>
        NeverByVoiceAlone,
    }

    public enum SystemCommand { None, Stop, Confirm, Cancel, Help, VoiceOff }

    [Serializable]
    public sealed class LocalizedPhrases
    {
        [Tooltip("BCP-47 language, e.g. 'en', 'en-IN', 'ta', 'hi'. Regional packs fall back to the base language.")]
        public string language = "en";
        public List<string> phrases = new List<string>();
    }

    [Serializable]
    public sealed class VoiceCommandDefinition
    {
        [Tooltip("Stable id, e.g. 'jump', 'move.left', 'ui.open.settings'.")]
        public string id = "";
        public VoiceCommandKind kind = VoiceCommandKind.Press;
        [Tooltip("Input action for Press/Hold/Move.")]
        public string actionId = "";
        [Tooltip("Move direction in the game's own space. Each game decides what 'front', 'behind', 'up' mean.")]
        public Vector2 direction;
        [Tooltip("UI command id for Ui commands, e.g. 'back', 'open.settings'.")]
        public string uiCommand = "";
        public SystemCommand system = SystemCommand.None;
        [Tooltip("Active only in these contexts (input contexts or screen ids). Empty = everywhere.")]
        public List<string> contexts = new List<string>();
        public VoiceSafety safety = VoiceSafety.Normal;
        [Min(0)] public float holdSeconds = 0.6f;
        [Tooltip("Move duration in seconds; 0 = keep moving until 'stop'.")]
        [Min(0)] public float moveSeconds;
        [Min(0)] public float cooldownSeconds;
        [Tooltip("Shown in voice help.")]
        public string description = "";
        public List<LocalizedPhrases> phrases = new List<LocalizedPhrases>();

        /// <summary>Phrases for a language, falling back from "en-IN" to "en".</summary>
        public List<string> PhrasesFor(string language)
        {
            var exact = Find(language);
            if (exact != null && exact.Count > 0) return exact;
            var dash = language?.IndexOf('-') ?? -1;
            if (dash > 0) { var baseLang = Find(language.Substring(0, dash)); if (baseLang != null) return baseLang; }
            return new List<string>();
        }

        private List<string> Find(string language)
        {
            foreach (var p in phrases)
                if (string.Equals(p.language, language, StringComparison.OrdinalIgnoreCase)) return p.phrases;
            return null;
        }

        public static VoiceCommandDefinition Create(string id, VoiceCommandKind kind, params string[] englishPhrases) =>
            new VoiceCommandDefinition
            {
                id = id, kind = kind, description = englishPhrases.Length > 0 ? englishPhrases[0] : id,
                phrases = new List<LocalizedPhrases> { new LocalizedPhrases { language = "en", phrases = new List<string>(englishPhrases) } },
            };
    }

    /// <summary>A game's (or the framework's) voice commands, authored as an asset.</summary>
    [CreateAssetMenu(menuName = "Studio/Voice Command Set", fileName = "VoiceCommandSet")]
    public sealed class VoiceCommandSet : ScriptableObject
    {
        public string setId = "game";
        public List<VoiceCommandDefinition> commands = new List<VoiceCommandDefinition>();
    }

    /// <summary>
    /// All commands currently available, from any number of sources (framework navigation, the game's set,
    /// a settings screen's generated commands). Sources can be added and removed at runtime.
    /// </summary>
    public sealed class VoiceCommandRegistry
    {
        private readonly Dictionary<string, List<VoiceCommandDefinition>> _sources = new Dictionary<string, List<VoiceCommandDefinition>>();
        private readonly List<string> _order = new List<string>();
        public event Action Changed;

        public void Register(string sourceId, IEnumerable<VoiceCommandDefinition> commands)
        {
            if (string.IsNullOrEmpty(sourceId)) throw new ArgumentException("Source id is empty.", nameof(sourceId));
            if (!_sources.ContainsKey(sourceId)) _order.Add(sourceId);
            _sources[sourceId] = new List<VoiceCommandDefinition>(commands);
            Changed?.Invoke();
        }

        public void Register(VoiceCommandSet set) => Register(set.setId, set.commands);

        public void Unregister(string sourceId)
        {
            if (_sources.Remove(sourceId)) { _order.Remove(sourceId); Changed?.Invoke(); }
        }

        public IEnumerable<VoiceCommandDefinition> All()
        {
            foreach (var s in _order) foreach (var c in _sources[s]) yield return c;
        }

        public VoiceCommandDefinition Find(string id)
        {
            foreach (var c in All()) if (c.id == id) return c;
            return null;
        }
    }
}
