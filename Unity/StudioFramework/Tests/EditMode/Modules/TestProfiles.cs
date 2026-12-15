using System.Collections.Generic;
using Studio.Input;
using UnityEngine;

namespace Studio.Tests
{
    internal static class TestProfiles
    {
        public static InputActionDefinition Button(string id, params string[] bindings) =>
            new InputActionDefinition { id = id, displayName = id, type = InputActionType.Button, defaultBindings = new List<string>(bindings) };

        public static InputActionDefinition Axis2D(string id, params string[] bindings) =>
            new InputActionDefinition { id = id, displayName = id, type = InputActionType.Axis2D, defaultBindings = new List<string>(bindings) };

        /// <summary>A small but realistic profile: move, jump, crouch (toggleable, hold), fire (repeat), left/right, ui.back.</summary>
        public static InputProfile Standard()
        {
            var p = ScriptableObject.CreateInstance<InputProfile>();
            p.profileId = "test";
            p.defaultDeadZone = 0.2f;
            p.defaultRepeatDelay = 0.4f;
            p.defaultRepeatInterval = 0.1f;
            p.actions.Add(Axis2D("move", "<OnScreen>/stick", "<Gamepad>/leftStick", "composite:<Keyboard>/w,<Keyboard>/s,<Keyboard>/a,<Keyboard>/d"));
            p.actions.Add(Button("jump", "<OnScreen>/jump", "<Keyboard>/space", "<Gesture>/swipe-up"));
            var crouch = Button("crouch", "<OnScreen>/crouch", "<Keyboard>/c");
            crouch.allowToggle = true;
            p.actions.Add(crouch);
            var charge = Button("charge", "<OnScreen>/charge", "<Keyboard>/x");
            charge.holdSeconds = 0.5f;
            p.actions.Add(charge);
            var fire = Button("fire", "<OnScreen>/fire", "<Keyboard>/f");
            fire.allowAutoRepeat = true;
            p.actions.Add(fire);
            p.actions.Add(Button("left", "<OnScreen>/left", "<Keyboard>/leftArrow"));
            p.actions.Add(Button("right", "<OnScreen>/right", "<Keyboard>/rightArrow"));
            var back = Button("ui.back", "<OnScreen>/back", "<Keyboard>/escape");
            back.context = "ui";
            p.actions.Add(back);
            p.conflictGroups.Add(new ConflictGroup { name = "horizontal", policy = ConflictPolicy.LastWins, actionIds = new List<string> { "left", "right" } });
            return p;
        }
    }
}
