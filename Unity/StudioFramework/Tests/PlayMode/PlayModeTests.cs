using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Studio.Core;
using Studio.Input;
using Studio.Platform;
using Studio.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Studio.Tests.PlayMode
{
    public class PlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        private GameObject Spawn(string name, params System.Type[] components)
        {
            var go = new GameObject(name, components);
            _spawned.Add(go);
            return go;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var go in _spawned) if (go != null) Object.Destroy(go);
            _spawned.Clear();
            yield return null;
        }

        // ---- bootstrap -------------------------------------------------------------------------

        public interface IProbe { }

        public sealed class Probe : IProbe, IStudioService
        {
            public static int Inits, Stops;
            public Task InitializeAsync(CancellationToken ct) { Inits++; return Task.CompletedTask; }
            public Task ShutdownAsync() { Stops++; return Task.CompletedTask; }
        }

        public sealed class TestBootstrap : StudioBootstrap
        {
            protected override void RegisterServices(ServiceRegistry services) =>
                services.Register<IProbe>(new Probe(), typeof(IAppLifecycle));
        }

        [UnityTest]
        public IEnumerator Bootstrap_starts_services_and_shuts_them_down_on_destroy()
        {
            Probe.Inits = Probe.Stops = 0;
            var go = Spawn("Bootstrap", typeof(TestBootstrap));
            var boot = go.GetComponent<TestBootstrap>();
            for (int i = 0; i < 10 && boot.StartResult == null; i++) yield return null;
            Assert.IsTrue(boot.StartResult.HasValue && boot.StartResult.Value.IsSuccess, boot.StartResult?.ToString());
            Assert.AreSame(boot, StudioBootstrap.Instance);
            Assert.AreSame(boot, boot.Services.Resolve<IAppLifecycle>());
            Assert.AreEqual(1, Probe.Inits);
            Object.Destroy(go);
            yield return null;
            Assert.AreEqual(1, Probe.Stops);
            Assert.IsNull(StudioBootstrap.Instance);
        }

        // ---- navigator -------------------------------------------------------------------------

        private UIScreen MakeScreen(Transform parent, string id, bool modal, out Button button)
        {
            var go = new GameObject(id, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var screen = go.AddComponent<UIScreen>();
            SetPrivate(screen, "screenId", id);
            SetPrivate(screen, "isModal", modal);
            var b = new GameObject(id + "-button", typeof(RectTransform), typeof(Image), typeof(Button));
            b.transform.SetParent(go.transform, false);
            button = b.GetComponent<Button>();
            return screen;
        }

        private static void SetPrivate(object target, string field, object value) =>
            target.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.SetValue(target, value);

        [UnityTest]
        public IEnumerator Navigator_shows_modals_over_screens_blocks_them_and_restores_focus()
        {
            Spawn("EventSystem", typeof(EventSystem));
            var canvas = Spawn("Canvas", typeof(Canvas));
            canvas.SetActive(false); // build the hierarchy before Awake runs
            var home = MakeScreen(canvas.transform, "home", false, out var homeButton);
            var dialog = MakeScreen(canvas.transform, "dialog", true, out var dialogButton);
            var nav = canvas.AddComponent<ScreenNavigator>();
            SetPrivate(nav, "rootScreenId", "home");
            canvas.SetActive(true);
            yield return null;

            Assert.AreEqual("home", nav.Current);
            Assert.AreEqual(homeButton.gameObject, EventSystem.current.currentSelectedGameObject);

            nav.Push("dialog");
            Assert.IsTrue(home.gameObject.activeSelf, "screen under a modal stays visible");
            Assert.IsFalse(home.Group.interactable, "but cannot be used");
            Assert.AreEqual(dialogButton.gameObject, EventSystem.current.currentSelectedGameObject, "focus moves into the modal");

            bool atRoot = false;
            nav.BackAtRoot += () => atRoot = true;
            Assert.AreEqual(BackOutcome.Popped, nav.Back());
            Assert.IsFalse(dialog.gameObject.activeSelf);
            Assert.IsTrue(home.Group.interactable);
            Assert.AreEqual(homeButton.gameObject, EventSystem.current.currentSelectedGameObject, "focus restored");
            Assert.AreEqual(BackOutcome.AtRoot, nav.Back());
            Assert.IsTrue(atRoot);
        }

        // ---- on-screen controls ----------------------------------------------------------------

        [UnityTest]
        public IEnumerator On_screen_button_drives_the_action_and_releases_when_disabled()
        {
            var profile = ScriptableObject.CreateInstance<InputProfile>();
            profile.actions.Add(new InputActionDefinition { id = "jump", displayName = "Jump", defaultBindings = new List<string> { "<OnScreen>/jump" } });
            var router = new InputRouter(profile);

            var es = Spawn("EventSystem", typeof(EventSystem));
            var root = Spawn("Controls", typeof(RectTransform), typeof(OnScreenControlsRoot));
            var buttonGo = new GameObject("jump", typeof(RectTransform), typeof(Image), typeof(OnScreenButton));
            buttonGo.transform.SetParent(root.transform, false);
            root.GetComponent<OnScreenControlsRoot>().Bind(router);
            var button = buttonGo.GetComponent<OnScreenButton>();
            yield return null;

            var finger = new PointerEventData(es.GetComponent<EventSystem>()) { pointerId = 3 };
            ExecuteEvents.Execute<IPointerDownHandler>(buttonGo, finger, ExecuteEvents.pointerDownHandler);
            Assert.IsTrue(router.IsActive("jump"));
            Assert.AreEqual(InputSourceKind.OnScreen, router.ActiveSource);

            buttonGo.SetActive(false); // e.g. a pause menu hides the HUD mid-press
            Assert.IsFalse(router.IsActive("jump"), "no stuck input");
            Object.Destroy(profile);
        }
    }
}
