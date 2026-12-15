using System.Collections.Generic;
using UnityEngine;

namespace Studio.VoiceControl
{
    /// <summary>
    /// Ready-made English command sets. Games register what they need and add their own phrases or languages.
    /// Spatial words are deliberately not global: <see cref="Movement"/> takes the game's own meaning of
    /// forward/backward, and nothing here maps "back" to movement (it is menu navigation).
    /// </summary>
    public static class VoiceCommandLibrary
    {
        public const string SystemSet = "studio.system";
        public const string NavigationSet = "studio.navigation";

        public static List<VoiceCommandDefinition> System()
        {
            return new List<VoiceCommandDefinition>
            {
                Sys("voice.stop", SystemCommand.Stop, "stop", "stop moving", "stop it"),
                Sys("voice.confirm", SystemCommand.Confirm, "confirm", "do it", "i am sure"),
                Sys("voice.cancel", SystemCommand.Cancel, "cancel", "never mind"),
                Sys("voice.help", SystemCommand.Help, "help", "what can i say", "voice help"),
                Sys("voice.off", SystemCommand.VoiceOff, "turn voice control off", "voice off", "stop listening"),
            };
        }

        /// <summary>UI navigation. Ui command ids are handled by the UI layer (see VoiceUiCommands in the UI module).</summary>
        public static List<VoiceCommandDefinition> Navigation()
        {
            return new List<VoiceCommandDefinition>
            {
                Ui("ui.back", "back", "go back", "back", "previous screen"),
                Ui("ui.close", "close", "close menu", "close", "close this"),
                Ui("ui.open.settings", "open.settings", "open settings", "settings"),
                Ui("ui.open.profile", "open.profile", "open profile", "my profile"),
                Ui("ui.open.inventory", "open.inventory", "open inventory", "inventory"),
                Ui("ui.open.shop", "open.shop", "open shop", "store"),
                Ui("ui.open.friends", "open.friends", "open friends", "friends list"),
                Ui("ui.open.leaderboard", "open.leaderboard", "view leaderboard", "open leaderboard", "leaderboard"),
                Ui("ui.room.create", "room.create", "create room", "make a room"),
                Ui("ui.room.join", "room.join", "join room", "join a room"),
                Ui("ui.friend.invite", "friend.invite", "invite friend", "invite a friend", VoiceSafety.ConfirmRequired),
                Ui("ui.room.leave", "room.leave", "leave room", "leave the room", VoiceSafety.ConfirmRequired),
                Ui("ui.mode.select", "mode.select", "select game mode", "game mode"),
                Ui("ui.game.start", "game.start", "start game", "play"),
                Ui("ui.game.pause", "game.pause", "pause", "pause game"),
                Ui("ui.game.resume", "game.resume", "resume", "continue"),
                Ui("ui.game.restart", "game.restart", "restart", "restart level", VoiceSafety.ConfirmRequired),
                Ui("ui.scroll.down", "scroll.down", "scroll down", "next page"),
                Ui("ui.scroll.up", "scroll.up", "scroll up", "previous page"),
                Ui("ui.volume.up", "volume.up", "increase volume", "volume up"),
                Ui("ui.volume.down", "volume.down", "decrease volume", "volume down"),
                Ui("ui.select", "select", "select", "choose this"),
                Ui("ui.next", "focus.next", "next", "next item"),
                Ui("ui.previous", "focus.previous", "previous", "previous item"),
            };
        }

        /// <summary>
        /// Directional movement for an Axis2D (or Axis1D/button) action. <paramref name="forward"/> is the game's
        /// meaning of "forward" (Vector2.up for top-down, Vector2.right for a side-scroller).
        /// </summary>
        public static List<VoiceCommandDefinition> Movement(string actionId, Vector2 forward, bool includeVertical = true, string context = "gameplay")
        {
            var list = new List<VoiceCommandDefinition>
            {
                Move("move.left", actionId, Vector2.left, context, "move left", "go left", "left", "turn left"),
                Move("move.right", actionId, Vector2.right, context, "move right", "go right", "right", "turn right"),
                Move("move.forward", actionId, forward, context, "move forward", "go forward", "forward", "go ahead"),
                Move("move.backward", actionId, -forward, context, "move backward", "go backward", "backward", "come back"),
            };
            if (includeVertical)
            {
                list.Add(Move("move.up", actionId, Vector2.up, context, "move up", "go up", "up"));
                list.Add(Move("move.down", actionId, Vector2.down, context, "move down", "go down", "down"));
            }
            return list;
        }

        public static VoiceCommandDefinition Action(string id, string actionId, string context, params string[] phrases)
        {
            var c = VoiceCommandDefinition.Create(id, VoiceCommandKind.Press, phrases);
            c.actionId = actionId;
            if (!string.IsNullOrEmpty(context)) c.contexts.Add(context);
            return c;
        }

        private static VoiceCommandDefinition Sys(string id, SystemCommand cmd, params string[] phrases)
        {
            var c = VoiceCommandDefinition.Create(id, VoiceCommandKind.System, phrases);
            c.system = cmd;
            return c;
        }

        private static VoiceCommandDefinition Ui(string id, string uiCommand, string p1, string p2, VoiceSafety safety) =>
            UiCore(id, uiCommand, safety, p1, p2);

        private static VoiceCommandDefinition Ui(string id, string uiCommand, params string[] phrases) =>
            UiCore(id, uiCommand, VoiceSafety.Normal, phrases);

        private static VoiceCommandDefinition UiCore(string id, string uiCommand, VoiceSafety safety, params string[] phrases)
        {
            var c = VoiceCommandDefinition.Create(id, VoiceCommandKind.Ui, phrases);
            c.uiCommand = uiCommand;
            c.safety = safety;
            return c;
        }

        private static VoiceCommandDefinition Move(string id, string actionId, Vector2 dir, string context, params string[] phrases)
        {
            var c = VoiceCommandDefinition.Create(id, VoiceCommandKind.Move, phrases);
            c.actionId = actionId;
            c.direction = dir;
            if (!string.IsNullOrEmpty(context)) c.contexts.Add(context);
            return c;
        }
    }
}
