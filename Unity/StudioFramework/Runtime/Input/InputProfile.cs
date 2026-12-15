using System;
using System.Collections.Generic;
using UnityEngine;

namespace Studio.Input
{
    [Serializable]
    public sealed class InputActionDefinition
    {
        [Tooltip("Stable id, lower-case dotted, e.g. 'move', 'jump', 'ui.back'. Saved bindings and voice commands refer to it.")]
        public string id = "";
        [Tooltip("Player-facing name shown in remapping and help screens.")]
        public string displayName = "";
        public InputActionType type = InputActionType.Button;
        [Tooltip("Context the action belongs to, e.g. 'gameplay' or 'ui'. Inactive contexts ignore input.")]
        public string context = "gameplay";
        public List<string> defaultBindings = new List<string>();
        public bool rebindable = true;
        [Tooltip("Players may switch this hold action to tap-to-toggle (motor accessibility).")]
        public bool allowToggle;
        [Tooltip("Seconds a button must be held before the action starts. 0 = immediate. Scaled by the player's hold-duration setting.")]
        [Min(0)] public float holdSeconds;
        [Tooltip("Players may enable auto-repeat while held, instead of tapping repeatedly.")]
        public bool allowAutoRepeat;
        public bool autoRepeatByDefault;
        [Tooltip("Expose to voice control (Phase 3).")]
        public bool voiceEnabled = true;
    }

    [Serializable]
    public sealed class ConflictGroup
    {
        public string name = "";
        public ConflictPolicy policy = ConflictPolicy.LastWins;
        public List<string> actionIds = new List<string>();
    }

    /// <summary>
    /// A game's input design: every action the player can take, default bindings, conflict rules and
    /// default tuning. One asset per game (or per game mode). Player changes live in <see cref="InputSettings"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Studio/Input Profile", fileName = "InputProfile")]
    public sealed class InputProfile : ScriptableObject
    {
        [Tooltip("Stable id used as the key for saved player settings.")]
        public string profileId = "default";
        public List<InputActionDefinition> actions = new List<InputActionDefinition>();
        public List<ConflictGroup> conflictGroups = new List<ConflictGroup>();
        public List<string> defaultActiveContexts = new List<string> { "gameplay", "ui" };
        [Range(0.1f, 5f)] public float defaultSensitivity = 1f;
        [Range(0f, 0.9f)] public float defaultDeadZone = 0.15f;
        [Min(0.05f)] public float defaultRepeatDelay = 0.4f;
        [Min(0.02f)] public float defaultRepeatInterval = 0.1f;

        public InputActionDefinition Find(string actionId)
        {
            foreach (var a in actions) if (a.id == actionId) return a;
            return null;
        }
    }
}
