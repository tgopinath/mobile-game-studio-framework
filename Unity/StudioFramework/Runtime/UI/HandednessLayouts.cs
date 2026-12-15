using System.Collections.Generic;
using Studio.Core;
using Studio.Handedness;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Studio.UI
{
    /// <summary>
    /// Positions the on-screen controls under an <see cref="OnScreenControlsRoot"/> from the player's
    /// handedness layout. The root's RectTransform should fill the safe area (use SafeAreaFitter).
    /// </summary>
    [RequireComponent(typeof(OnScreenControlsRoot))]
    public sealed class HandednessLayoutApplier : MonoBehaviour
    {
        private IHandednessService _service;

        public void Bind(IHandednessService service)
        {
            if (_service != null) _service.Changed -= ApplyCurrent;
            _service = service;
            if (_service != null) _service.Changed += ApplyCurrent;
            ApplyCurrent();
        }

        private void OnDestroy() { if (_service != null) _service.Changed -= ApplyCurrent; }

        public void ApplyCurrent() { if (_service != null) Apply(_service.CurrentLayout); }

        public void Apply(ControlLayout layout)
        {
            float dpi = Screen.dpi > 0 ? Screen.dpi : 160f;
            var canvas = GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            foreach (var control in GetComponentsInChildren<OnScreenControl>(true))
            {
                var p = layout.Find(control.ControlName);
                if (p == null) continue;
                var rt = (RectTransform)control.transform;
                rt.anchorMin = rt.anchorMax = p.anchor;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                float size = LayoutMath.DpToPixels(p.sizeDp, dpi) / scale;
                rt.sizeDelta = new Vector2(size, size);
                var group = control.GetComponent<CanvasGroup>();
                if (group == null) group = control.gameObject.AddComponent<CanvasGroup>();
                group.alpha = p.opacity;
                if (control.gameObject.activeSelf != p.visible) control.gameObject.SetActive(p.visible);
            }
        }

        public Vector2 AreaPixels
        {
            get
            {
                var rt = (RectTransform)transform;
                var canvas = GetComponentInParent<Canvas>();
                float scale = canvas != null && canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
                return rt.rect.size * scale;
            }
        }
    }

    /// <summary>
    /// Lets players customise control placement. Every drag has a non-drag alternative (nudge, resize and
    /// opacity steps) so it works with switch access, keyboard, voice and screen readers. Controls are inert
    /// while editing. Saving validates first; an unusable layout cannot be saved.
    /// </summary>
    [RequireComponent(typeof(HandednessLayoutApplier))]
    public sealed class LayoutEditor : MonoBehaviour
    {
        public const float NudgeStep = 0.02f;
        public const float ResizeStepDp = 8f;
        public const float OpacityStep = 0.1f;

        private IHandednessService _service;
        private HandednessLayoutApplier _applier;
        private readonly List<OnScreenControl> _disabled = new List<OnScreenControl>();

        public bool IsEditing { get; private set; }
        public ControlLayout Draft { get; private set; }
        public string Selected { get; private set; }
        public List<LayoutIssue> Issues { get; private set; } = new List<LayoutIssue>();
        public event System.Action DraftChanged;

        public void Bind(IHandednessService service) { _service = service; _applier = GetComponent<HandednessLayoutApplier>(); }

        public void BeginEditing()
        {
            if (_service == null) { StudioLog.Warning("UI", "LayoutEditor has no handedness service."); return; }
            _applier = GetComponent<HandednessLayoutApplier>();
            Draft = _service.CurrentLayout;
            IsEditing = true;
            foreach (var c in GetComponentsInChildren<OnScreenControl>(true))
            {
                if (c.enabled) { c.enabled = false; _disabled.Add(c); }
                var handle = c.GetComponent<LayoutEditHandle>();
                if (handle == null) handle = c.gameObject.AddComponent<LayoutEditHandle>();
                handle.Editor = this;
                handle.enabled = true;
            }
            Changed();
        }

        public void Select(string controlName) { Selected = controlName; DraftChanged?.Invoke(); }

        public void Nudge(string controlName, Vector2 delta)
        {
            var p = Draft?.Find(controlName);
            if (p == null) return;
            p.anchor = new Vector2(Mathf.Clamp01(p.anchor.x + delta.x), Mathf.Clamp01(p.anchor.y + delta.y));
            Changed();
        }

        public void MoveTo(string controlName, Vector2 anchor)
        {
            var p = Draft?.Find(controlName);
            if (p == null) return;
            p.anchor = new Vector2(Mathf.Clamp01(anchor.x), Mathf.Clamp01(anchor.y));
            Changed();
        }

        public void Resize(string controlName, float deltaDp)
        {
            var p = Draft?.Find(controlName);
            if (p == null) return;
            p.sizeDp = Mathf.Clamp(p.sizeDp + deltaDp, _service.Profile.minSizeDp, 200f);
            Changed();
        }

        public void SetOpacity(string controlName, float opacity)
        {
            var p = Draft?.Find(controlName);
            if (p == null) return;
            p.opacity = Mathf.Clamp(opacity, 0.2f, 1f);
            Changed();
        }

        public Result Save()
        {
            if (!IsEditing) return Result.Fail("layout.not_editing", "Not editing.");
            var r = _service.SaveCustomLayout(Draft, _applier.AreaPixels, Screen.dpi > 0 ? Screen.dpi : 160f);
            if (r.IsSuccess) End();
            return r;
        }

        public void Cancel()
        {
            if (!IsEditing) return;
            End();
            _applier.ApplyCurrent();
        }

        public void RestoreDefaults()
        {
            _service.ResetToDefaults();
            if (IsEditing) { Draft = _service.CurrentLayout; Changed(); }
        }

        private void End()
        {
            IsEditing = false;
            foreach (var c in _disabled) if (c) c.enabled = true;
            _disabled.Clear();
            foreach (var h in GetComponentsInChildren<LayoutEditHandle>(true)) h.enabled = false;
            Selected = null;
            DraftChanged?.Invoke();
        }

        private void Changed()
        {
            _applier.Apply(Draft);
            Issues = _service.Validate(Draft, _applier.AreaPixels, Screen.dpi > 0 ? Screen.dpi : 160f);
            DraftChanged?.Invoke();
        }

        internal void DragTo(OnScreenControl control, Vector2 screenPoint, Camera cam)
        {
            var area = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPoint, cam, out var local)) return;
            var r = area.rect;
            Selected = control.ControlName;
            MoveTo(control.ControlName, new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height));
        }
    }

    /// <summary>Added to controls while editing: drag to move, tap to select.</summary>
    public sealed class LayoutEditHandle : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        internal LayoutEditor Editor;
        public void OnPointerDown(PointerEventData e) { if (Editor) Editor.Select(GetComponent<OnScreenControl>().ControlName); }
        public void OnDrag(PointerEventData e) { if (Editor) Editor.DragTo(GetComponent<OnScreenControl>(), e.position, e.pressEventCamera); }
    }
}
