using UnityEngine;
using UnityEngine.UI;

namespace Studio.UI
{
    /// <summary>
    /// One screen or modal dialog. Visibility and interactivity are driven through a CanvasGroup by
    /// <see cref="ScreenNavigator"/>, so hidden and covered screens can never receive taps or focus.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class UIScreen : MonoBehaviour
    {
        [SerializeField] private string screenId = "";
        [Tooltip("Modal screens keep the screen beneath visible but block it.")]
        [SerializeField] private bool isModal;
        [Tooltip("Focused when the screen opens with keyboard/gamepad/switch navigation.")]
        [SerializeField] private Selectable defaultSelected;

        private CanvasGroup _group;

        public string ScreenId => string.IsNullOrEmpty(screenId) ? name : screenId;
        public bool IsModal => isModal;
        public Selectable DefaultSelected => defaultSelected;
        /// <summary>The control focused when the player last left this screen; restored on return.</summary>
        internal GameObject LastFocused { get; set; }

        public CanvasGroup Group => _group != null ? _group : (_group = GetComponent<CanvasGroup>());

        /// <summary>Return true if the screen consumed the back request (closed an inner panel, asked to confirm).</summary>
        public virtual bool OnBackRequested() => false;
        public virtual void OnShown() { }
        public virtual void OnHidden() { }

        internal void SetState(bool visible, bool interactive)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
            Group.alpha = visible ? 1f : 0f;
            Group.interactable = interactive;
            Group.blocksRaycasts = interactive;
        }
    }
}
