using System;
using System.Collections.Generic;
using UnityEngine;

namespace Studio.VoiceControl
{
    public enum VoiceModifier { None, Slightly, Fast, Slow }

    [Serializable] public sealed class WordMapping { public string from = ""; public string to = ""; }
    [Serializable] public sealed class ModifierWord { public string word = ""; public VoiceModifier modifier; }

    /// <summary>
    /// Language rules for turning speech into comparable tokens: filler words to ignore, synonyms, speed and
    /// size modifiers, and words that chain commands ("jump then move left"). One per language; games can
    /// extend them. Keep synonyms conservative: a game can always list extra phrases on a command instead.
    /// </summary>
    [CreateAssetMenu(menuName = "Studio/Voice Language Pack", fileName = "LanguagePack")]
    public sealed class LanguagePack : ScriptableObject
    {
        public string language = "en";
        public List<string> fillerWords = new List<string>();
        public List<WordMapping> synonyms = new List<WordMapping>();
        public List<ModifierWord> modifiers = new List<ModifierWord>();
        public List<string> sequenceWords = new List<string>();

        public static LanguagePack English()
        {
            var p = CreateInstance<LanguagePack>();
            p.name = "English (built-in)";
            p.language = "en";
            p.fillerWords.AddRange(new[] { "please", "the", "a", "an", "to", "now", "can", "you", "could", "would", "will", "i", "want", "just", "okay", "ok", "hey", "um", "uh", "er", "like", "go ahead and", "my" });
            foreach (var (from, to) in new[] { ("shift", "move"), ("travel", "move"), ("leap", "jump"), ("hop", "jump"), ("fire", "shoot"), ("begin", "start"), ("halt", "stop"), ("freeze", "stop"), ("yes", "confirm"), ("no", "cancel"), ("louder", "volume up"), ("quieter", "volume down"), ("backwards", "backward") })
                p.synonyms.Add(new WordMapping { from = from, to = to });
            foreach (var (word, mod) in new[] { ("slightly", VoiceModifier.Slightly), ("a little", VoiceModifier.Slightly), ("a bit", VoiceModifier.Slightly), ("little bit", VoiceModifier.Slightly), ("fast", VoiceModifier.Fast), ("quickly", VoiceModifier.Fast), ("quick", VoiceModifier.Fast), ("slowly", VoiceModifier.Slow), ("slow", VoiceModifier.Slow) })
                p.modifiers.Add(new ModifierWord { word = word, modifier = mod });
            p.sequenceWords.AddRange(new[] { "and then", "then", "after that" });
            return p;
        }
    }
}
