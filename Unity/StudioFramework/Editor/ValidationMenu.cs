using System.Text;
using Studio.Audio;
using Studio.Input;
using Studio.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.Editor
{
    /// <summary>
    /// Studio ▸ Validate menu. The same checks are exposed as static methods returning an error count so
    /// game CI can call them with -executeMethod.
    /// </summary>
    public static class ValidationMenu
    {
        [MenuItem("Studio/Validate/Input Profiles")]
        private static void InputProfilesMenu() => Report("Input profiles", ValidateInputProfiles());

        [MenuItem("Studio/Validate/Sound Cues")]
        private static void SoundCuesMenu() => Report("Sound cues", ValidateSoundCues());

        [MenuItem("Studio/Validate/Touch Targets In Open Scenes")]
        private static void TouchTargetsMenu() => Report("Touch targets", ValidateTouchTargets());

        public static int ValidateInputProfiles()
        {
            int errors = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(InputProfile)))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var profile = AssetDatabase.LoadAssetAtPath<InputProfile>(path);
                foreach (var issue in InputProfileValidator.Validate(profile))
                {
                    if (issue.Severity == IssueSeverity.Error) { errors++; Debug.LogError($"{path}: {issue}", profile); }
                    else Debug.LogWarning($"{path}: {issue}", profile);
                }
            }
            return errors;
        }

        public static int ValidateSoundCues()
        {
            int errors = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(SoundCue)))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var cue = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
                foreach (var problem in cue.Validate()) { errors++; Debug.LogError($"{path}: {problem}", cue); }
            }
            return errors;
        }

        /// <summary>Uses the game view's current resolution and a 160 dpi baseline, so check at your smallest target device size.</summary>
        public static int ValidateTouchTargets()
        {
            float minDp = ThemeContext.Current != null ? ThemeContext.Current.minTouchTargetDp : 48f;
            float dpi = Screen.dpi > 0 ? Screen.dpi : 160f;
            int errors = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                    foreach (var s in TouchTargets.FindUndersized(root.transform, minDp, dpi))
                    {
                        errors++;
                        Debug.LogError($"{GetPath(s.transform)} is smaller than {minDp} dp.", s);
                    }
            }
            return errors;
        }

        private static string GetPath(Transform t)
        {
            var sb = new StringBuilder(t.name);
            while ((t = t.parent) != null) sb.Insert(0, t.name + "/");
            return sb.ToString();
        }

        private static void Report(string what, int errors)
        {
            if (errors == 0) Debug.Log($"{what}: no errors.");
            else Debug.LogError($"{what}: {errors} error(s). See the console entries above.");
        }
    }
}
