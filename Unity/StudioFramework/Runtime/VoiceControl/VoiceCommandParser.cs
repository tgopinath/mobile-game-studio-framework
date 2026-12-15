using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Studio.VoiceControl
{
    public sealed class NormalizedUtterance
    {
        public readonly string Text;
        public readonly VoiceModifier Modifier;
        public NormalizedUtterance(string text, VoiceModifier modifier) { Text = text; Modifier = modifier; }
        public override string ToString() => Modifier == VoiceModifier.None ? Text : $"{Text} [{Modifier}]";
    }

    /// <summary>
    /// Normalises spoken text and command phrases the same way, then scores how well they match.
    /// Pure and deterministic so recognition behaviour is unit-tested without audio.
    /// </summary>
    public sealed class VoiceCommandParser
    {
        private static readonly Regex NonWord = new Regex(@"[^\p{L}\p{N}\s]", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.Compiled);
        private readonly LanguagePack _pack;
        private readonly List<WordMapping> _synonyms;
        private readonly List<ModifierWord> _modifiers;
        private readonly List<string> _fillers;
        private readonly List<string> _sequence;

        public VoiceCommandParser(LanguagePack pack)
        {
            _pack = pack ? pack : throw new ArgumentNullException(nameof(pack));
            // Longest first so "a little" wins over "a".
            _synonyms = new List<WordMapping>(pack.synonyms); _synonyms.Sort((a, b) => b.from.Length.CompareTo(a.from.Length));
            _modifiers = new List<ModifierWord>(pack.modifiers); _modifiers.Sort((a, b) => b.word.Length.CompareTo(a.word.Length));
            _fillers = new List<string>(pack.fillerWords); _fillers.Sort((a, b) => b.Length.CompareTo(a.Length));
            _sequence = new List<string>(pack.sequenceWords); _sequence.Sort((a, b) => b.Length.CompareTo(a.Length));
        }

        public string Language => _pack.language;

        /// <summary>Splits "jump then move left" into separate utterances.</summary>
        public List<string> SplitSequence(string text)
        {
            var parts = new List<string> { Clean(text) };
            foreach (var word in _sequence)
            {
                var next = new List<string>();
                foreach (var part in parts)
                    next.AddRange(Regex.Split(" " + part + " ", @"\s" + Regex.Escape(word) + @"\s"));
                parts = next;
            }
            var result = new List<string>();
            foreach (var p in parts) { var t = p.Trim(); if (t.Length > 0) result.Add(t); }
            return result;
        }

        public NormalizedUtterance Normalize(string text)
        {
            var s = " " + Clean(text) + " ";
            var modifier = VoiceModifier.None;
            foreach (var m in _modifiers)
            {
                var token = " " + m.word + " ";
                if (s.Contains(token)) { if (modifier == VoiceModifier.None) modifier = m.modifier; s = s.Replace(token, " "); }
            }
            foreach (var syn in _synonyms) s = ReplaceWord(s, syn.from, syn.to);
            foreach (var f in _fillers) s = ReplaceWord(s, f, "");
            return new NormalizedUtterance(Spaces.Replace(s, " ").Trim(), modifier);
        }

        /// <summary>0..1: 1 for an exact match after normalisation, otherwise edit-distance similarity.</summary>
        public static float Similarity(string a, string b)
        {
            if (a == b) return 1f;
            if (a.Length == 0 || b.Length == 0) return 0f;
            int d = Levenshtein(a, b);
            return 1f - (float)d / Math.Max(a.Length, b.Length);
        }

        private static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var lower = text.ToLowerInvariant().Replace('’', '\'').Replace("'", "");
            return Spaces.Replace(NonWord.Replace(lower, " "), " ").Trim();
        }

        private static string ReplaceWord(string padded, string from, string to)
        {
            if (string.IsNullOrEmpty(from)) return padded;
            var token = " " + from + " ";
            var replacement = to.Length == 0 ? " " : " " + to + " ";
            // Replace repeatedly to handle adjacent occurrences that share a space.
            string prev;
            do { prev = padded; padded = padded.Replace(token, replacement); } while (padded != prev);
            return padded;
        }

        private static int Levenshtein(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                var t = prev; prev = cur; cur = t;
            }
            return prev[b.Length];
        }
    }
}
