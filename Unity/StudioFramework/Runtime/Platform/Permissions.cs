using System.Threading.Tasks;
using Studio.Core;
using UnityEngine;

namespace Studio.Platform
{
    public enum PermissionKind
    {
        Microphone = 0,
    }

    public enum PermissionStatus
    {
        /// <summary>Never asked on this install. Show an explanation before requesting.</summary>
        NotDetermined = 0,
        Granted = 1,
        /// <summary>Refused, but the app may ask again.</summary>
        Denied = 2,
        /// <summary>Refused and the OS will not show the prompt again; only system settings can change it.</summary>
        Blocked = 3,
        /// <summary>Not available on this platform or device.</summary>
        Unsupported = 4,
    }

    /// <summary>
    /// Runtime permission access. Callers must check before use and never assume a grant:
    /// a permission can be revoked from system settings while the app is in the background.
    /// Speech-recognition authorisation on iOS is separate from the microphone and is handled by
    /// the voice provider (Phase 3).
    /// </summary>
    public interface IPermissionService
    {
        PermissionStatus GetStatus(PermissionKind kind);
        /// <summary>Shows the OS prompt when allowed. Call only after the game has explained why it needs it.</summary>
        Task<PermissionStatus> RequestAsync(PermissionKind kind);
        /// <summary>Opens this app's page in system settings, for the <see cref="PermissionStatus.Blocked"/> case.</summary>
        void OpenAppSettings();
    }

    /// <summary>Android, iOS and Editor implementation on Unity's built-in permission APIs.</summary>
    public sealed class UnityPermissionService : IPermissionService
    {
        private const string AskedKeyPrefix = "studio.permission.asked.";

        /// <summary>Editor only: what the editor pretends the OS answered, so denied flows can be tested.</summary>
        public static PermissionStatus EditorSimulatedStatus { get; set; } = PermissionStatus.Granted;

        private static bool WasAsked(PermissionKind kind) => PlayerPrefs.GetInt(AskedKeyPrefix + kind, 0) == 1;
        private static void MarkAsked(PermissionKind kind) { PlayerPrefs.SetInt(AskedKeyPrefix + kind, 1); PlayerPrefs.Save(); }

        public PermissionStatus GetStatus(PermissionKind kind)
        {
#if UNITY_EDITOR
            return EditorSimulatedStatus;
#elif UNITY_ANDROID
            var name = AndroidName(kind);
            if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(name)) return PermissionStatus.Granted;
            if (!WasAsked(kind)) return PermissionStatus.NotDetermined;
            // After a refusal Android stops showing the rationale flag once the user chose "don't ask again".
            return UnityEngine.Android.Permission.ShouldShowRequestPermissionRationale(name)
                ? PermissionStatus.Denied
                : PermissionStatus.Blocked;
#elif UNITY_IOS
            if (Application.HasUserAuthorization(IosName(kind))) return PermissionStatus.Granted;
            // iOS shows the microphone prompt once; after that only Settings can grant it.
            return WasAsked(kind) ? PermissionStatus.Blocked : PermissionStatus.NotDetermined;
#else
            return PermissionStatus.Unsupported;
#endif
        }

        public Task<PermissionStatus> RequestAsync(PermissionKind kind)
        {
            var current = GetStatus(kind);
            if (current == PermissionStatus.Granted || current == PermissionStatus.Blocked || current == PermissionStatus.Unsupported)
                return Task.FromResult(current);
#if UNITY_EDITOR
            MarkAsked(kind);
            return Task.FromResult(EditorSimulatedStatus);
#elif UNITY_ANDROID
            var tcs = new TaskCompletionSource<PermissionStatus>();
            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => tcs.TrySetResult(PermissionStatus.Granted);
            callbacks.PermissionDenied += _ => tcs.TrySetResult(GetStatus(kind));
            MarkAsked(kind);
            UnityEngine.Android.Permission.RequestUserPermission(AndroidName(kind), callbacks);
            return tcs.Task;
#elif UNITY_IOS
            var tcs = new TaskCompletionSource<PermissionStatus>();
            MarkAsked(kind);
            var op = Application.RequestUserAuthorization(IosName(kind));
            op.completed += _ => tcs.TrySetResult(Application.HasUserAuthorization(IosName(kind)) ? PermissionStatus.Granted : PermissionStatus.Blocked);
            return tcs.Task;
#else
            return Task.FromResult(PermissionStatus.Unsupported);
#endif
        }

        public void OpenAppSettings()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                using (var uri = uriClass.CallStatic<AndroidJavaObject>("fromParts", "package", Application.identifier, null))
                using (var intent = new AndroidJavaObject("android.content.Intent", "android.settings.APPLICATION_DETAILS_SETTINGS", uri))
                {
                    intent.Call<AndroidJavaObject>("addFlags", 0x10000000); // FLAG_ACTIVITY_NEW_TASK
                    activity.Call("startActivity", intent);
                }
            }
            catch (System.Exception ex) { StudioLog.Error("Permissions", "Could not open app settings.", ex); }
#elif UNITY_IOS && !UNITY_EDITOR
            Application.OpenURL("app-settings:");
#else
            StudioLog.Info("Permissions", "OpenAppSettings is a no-op on this platform.");
#endif
        }

#if UNITY_ANDROID
        private static string AndroidName(PermissionKind kind) => UnityEngine.Android.Permission.Microphone;
#endif
#if UNITY_IOS
        private static UserAuthorization IosName(PermissionKind kind) => UserAuthorization.Microphone;
#endif
    }
}
