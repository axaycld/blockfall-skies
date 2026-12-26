using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>Recorded radio lines, spoken ahead of time by Tools/build_voices.py. A line without a recording keeps its soft radio notes.</summary>
    public static class Voices
    {
        private static readonly Dictionary<string, AudioClip> Loaded = new();

        /// <summary>File name of a line: the speaker and an FNV-1a hash of the words, leaving out key hints in brackets. Must match the tool.</summary>
        public static string Key(SpeakerId who, string text)
        {
            uint h = 2166136261; int open = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ' && i + 1 < text.Length && text[i + 1] == '(') { open++; continue; }
                if (open > 0) { if (text[i] == ')') open--; continue; }
                h = unchecked((h ^ text[i]) * 16777619);
            }
            return $"{who}_{h:x8}";
        }

        public static AudioClip Find(SpeakerId who, string text)
        {
            string k = Key(who, text); if (!Loaded.TryGetValue(k, out var c) || c == null) Loaded[k] = c = Resources.Load<AudioClip>("Voices/" + k); return c;
        }

        /// <summary>How long a line stays up: at least as asked, and never shorter than the voice.</summary>
        public static float Hold(SpeakerId who, string text, float asked) { var c = Find(who, text); return c == null ? asked : Mathf.Max(asked, c.length + .35f); }
    }
}
