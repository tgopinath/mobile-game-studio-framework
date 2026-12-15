using System;
using System.Collections.Generic;
using UnityEngine;

namespace Studio.Input
{
    [Serializable]
    public sealed class BindingOverride
    {
        public string actionId = "";
        public List<string> paths = new List<string>();
    }

    /// <summary>
    /// A player's input preferences for one profile. Serialised as JSON through <see cref="Studio.Core.ISettingsStore"/>.
    /// Negative values mean "use the profile default".
    /// </summary>
    [Serializable]
    public sealed class InputSettings
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public float sensitivity = -1f;
        public float deadZone = -1f;
        [Tooltip("Gameplay reads this to scale movement speed; the router does not apply it.")]
        public float movementSpeed = 1f;
        [Tooltip("Multiplies every action's holdSeconds. Below 1 makes long-presses shorter.")]
        public float holdDurationScale = 1f;
        public float repeatDelay = -1f;
        public float repeatInterval = -1f;
        public List<string> toggleActions = new List<string>();
        public List<string> autoRepeatOn = new List<string>();
        public List<string> autoRepeatOff = new List<string>();
        public List<BindingOverride> bindingOverrides = new List<BindingOverride>();

        public string ToJson() => JsonUtility.ToJson(this);

        /// <summary>Parses saved settings; returns null if the JSON is unreadable or from an unknown future version.</summary>
        public static InputSettings FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var s = JsonUtility.FromJson<InputSettings>(json);
                if (s == null || s.version > CurrentVersion) return null;
                s.toggleActions ??= new List<string>();
                s.autoRepeatOn ??= new List<string>();
                s.autoRepeatOff ??= new List<string>();
                s.bindingOverrides ??= new List<BindingOverride>();
                return s;
            }
            catch (ArgumentException) { return null; }
        }

        public BindingOverride FindOverride(string actionId)
        {
            foreach (var o in bindingOverrides) if (o.actionId == actionId) return o;
            return null;
        }
    }
}
