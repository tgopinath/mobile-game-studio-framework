using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Studio.Input
{
    public enum IssueSeverity { Warning, Error }

    public readonly struct ProfileIssue
    {
        public readonly IssueSeverity Severity;
        public readonly string ActionId;
        public readonly string Message;

        public ProfileIssue(IssueSeverity severity, string actionId, string message)
        {
            Severity = severity; ActionId = actionId; Message = message;
        }

        public override string ToString() => $"{Severity} [{ActionId}] {Message}";
    }

    /// <summary>
    /// Design-time checks for an <see cref="InputProfile"/>. Errors block CI and the editor validation menu.
    /// Enforces the studio rule that every action has a touch-operable binding, so no game needs a
    /// keyboard, controller or voice to be played.
    /// </summary>
    public static class InputProfileValidator
    {
        private static readonly Regex IdPattern = new Regex("^[a-z][a-z0-9_-]*(\\.[a-z0-9_-]+)*$");

        public static List<ProfileIssue> Validate(InputProfile profile)
        {
            var issues = new List<ProfileIssue>();
            if (profile == null) { issues.Add(new ProfileIssue(IssueSeverity.Error, "", "Profile is null.")); return issues; }
            if (string.IsNullOrWhiteSpace(profile.profileId)) issues.Add(new ProfileIssue(IssueSeverity.Error, "", "profileId is empty."));

            var ids = new HashSet<string>();
            var pathOwners = new Dictionary<string, string>(); // context|path -> action
            foreach (var a in profile.actions)
            {
                if (a == null) { issues.Add(new ProfileIssue(IssueSeverity.Error, "", "Null action entry.")); continue; }
                var id = a.id ?? "";
                if (!IdPattern.IsMatch(id)) issues.Add(new ProfileIssue(IssueSeverity.Error, id, "Id must be lower-case dotted, e.g. 'jump' or 'ui.back'."));
                if (!ids.Add(id)) issues.Add(new ProfileIssue(IssueSeverity.Error, id, "Duplicate action id."));
                if (string.IsNullOrWhiteSpace(a.displayName)) issues.Add(new ProfileIssue(IssueSeverity.Warning, id, "No display name; remapping and help screens will show the id."));
                if (string.IsNullOrWhiteSpace(a.context)) issues.Add(new ProfileIssue(IssueSeverity.Error, id, "Context is empty."));

                bool touch = false;
                foreach (var path in a.defaultBindings)
                {
                    if (!BindingPath.IsWellFormed(path)) { issues.Add(new ProfileIssue(IssueSeverity.Error, id, $"Malformed binding '{path}'.")); continue; }
                    var shapeError = ShapeError(a.type, path);
                    if (shapeError != null) issues.Add(new ProfileIssue(IssueSeverity.Error, id, shapeError));
                    if (BindingPath.IsTouchCapable(path)) touch = true;
                    if (a.holdSeconds > 0f && BindingPath.KindOf(path) == InputSourceKind.Gesture)
                        issues.Add(new ProfileIssue(IssueSeverity.Error, id, $"Gestures are instantaneous and cannot satisfy holdSeconds ('{path}')."));
                    var key = a.context + "|" + path;
                    if (pathOwners.TryGetValue(key, out var other))
                        issues.Add(new ProfileIssue(IssueSeverity.Warning, id, $"'{path}' also triggers '{other}' in context '{a.context}'."));
                    else pathOwners[key] = id;
                }
                if (!touch) issues.Add(new ProfileIssue(IssueSeverity.Error, id, "No touch binding (<OnScreen>, <Gesture> or <Touchscreen>). Every action must be playable by touch alone."));
                if (a.autoRepeatByDefault && !a.allowAutoRepeat) issues.Add(new ProfileIssue(IssueSeverity.Error, id, "autoRepeatByDefault requires allowAutoRepeat."));
                if (a.type != InputActionType.Button && (a.allowToggle || a.allowAutoRepeat || a.holdSeconds > 0f))
                    issues.Add(new ProfileIssue(IssueSeverity.Error, id, "Toggle, auto-repeat and hold apply to buttons only."));
            }

            foreach (var g in profile.conflictGroups)
            {
                if (g.actionIds.Count < 2) issues.Add(new ProfileIssue(IssueSeverity.Warning, g.name, "Conflict group has fewer than two actions."));
                foreach (var member in g.actionIds)
                    if (!ids.Contains(member)) issues.Add(new ProfileIssue(IssueSeverity.Error, g.name, $"Conflict group references unknown action '{member}'."));
            }
            return issues;
        }

        public static bool HasErrors(List<ProfileIssue> issues)
        {
            foreach (var i in issues) if (i.Severity == IssueSeverity.Error) return true;
            return false;
        }

        /// <summary>Null when the binding can drive an action of this type.</summary>
        internal static string ShapeError(InputActionType type, string path)
        {
            if (!BindingPath.IsComposite(path)) return null; // device controls adapt; on-screen controls declare their own shape
            int parts = BindingPath.CompositeParts(path).Length;
            if (type == InputActionType.Axis1D && parts != 2) return $"1D axis composites need 2 parts (negative, positive): '{path}'.";
            if (type == InputActionType.Axis2D && parts != 4) return $"2D axis composites need 4 parts (up, down, left, right): '{path}'.";
            if (type == InputActionType.Button) return $"Buttons cannot use composites: '{path}'.";
            return null;
        }
    }
}
