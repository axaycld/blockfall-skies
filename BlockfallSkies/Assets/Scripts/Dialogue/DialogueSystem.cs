using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    public enum SpeakerId
    {
        Tower,
        Varga,
        Anvil,
        Pip,
        Drenn,
        Vale,
        Driver,
        Child, Noor, Teo, Valkyrie, Lattice
    }

    public struct DialogueLine
    {
        public SpeakerId Speaker;
        public string Text;
        public float Duration;
        public bool IsSpoof;

        public DialogueLine(SpeakerId speaker, string text, float duration = 3.5f, bool isSpoof = false)
        {
            Speaker = speaker;
            Text = text;
            Duration = duration;
            IsSpoof = isSpoof;
        }
    }

    /// <summary>
    /// Priority-queued radio dialogue system for Brickwing.
    /// Supports speaker callsigns, color-coded tags, and Mission 7 spoof flags.
    /// </summary>
    public class DialogueSystem : MonoBehaviour
    {
        public static DialogueSystem Instance { get; private set; }

        private readonly Queue<DialogueLine> _queue = new();
        private DialogueLine? _current;
        private float _timer;

        public bool HasActiveLine => _current.HasValue;
        public DialogueLine CurrentLine => _current ?? default;

        private string _timed; private readonly List<(float at, int end)> _words = new();
        /// <summary>How many characters of the line are on screen: whole words appear one after another at speaking pace.</summary>
        public int Shown { get { if (!_current.HasValue) return 0; var l = _current.Value; if (_timed != l.Text) { _timed = l.Text; Words(l.Text, l.Duration, _words); } float t = l.Duration - _timer; int n = 0; foreach (var w in _words) if (t >= w.at) n = w.end; return n; } }

        /// <summary>How strongly the radio is speaking: 1 as a word appears, a dip between words, 0 at a full stop or comma and once every word is up.</summary>
        public float Speech
        {
            get
            {
                int n = Shown; if (n == 0) return 0f; int k = _words.FindIndex(w => w.end == n); var l = _current.Value; float t = l.Duration - _timer - _words[k].at; int from = k > 0 ? _words[k - 1].end + 1 : 0;
                bool last = k == _words.Count - 1, stop = last || l.Text[n - 1] is '.' or '!' or '?' or ',' or ';' or ':'; float gap = last ? 1f : _words[k + 1].at - _words[k].at, say = stop ? Mathf.Min(gap * .55f, .11f + .016f * Mathf.Min(n - from, 10)) : gap * .7f;
                return t < say ? 1f : stop ? 0f : .35f;
            }
        }

        /// <summary>When each word of a line appears. Longer words and full stops take longer, and the last word always leaves time to read.</summary>
        public static void Words(string text, float duration, List<(float at, int end)> into)
        {
            into.Clear(); float t = 0f; int i = 0; while (i < text.Length)
            {
                while (i < text.Length && text[i] == ' ') i++; if (i >= text.Length) break; int from = i; while (i < text.Length && text[i] != ' ') i++;
                into.Add((t, i)); char last = text[i - 1]; t += .11f + .016f * Mathf.Min(i - from, 10) + (last is '.' or '!' or '?' ? .24f : last is ',' or ';' or ':' ? .12f : 0f);
            }
            if (into.Count == 0) return; float fit = Mathf.Min(1f, duration * .6f / Mathf.Max(.01f, into[^1].at)); for (int k = 0; k < into.Count; k++) into[k] = (into[k].at * fit + .08f, into[k].end);
        }

        private void Awake()
        {
            Instance = this;
        }

        public void Enqueue(SpeakerId speaker, string text, float duration = 3.5f, bool isSpoof = false)
        {
            _queue.Enqueue(new DialogueLine(speaker, text, duration, isSpoof));
            if (!_current.HasValue) AdvanceNext();
        }

        public void ClearAndPlay(SpeakerId speaker, string text, float duration = 3.5f, bool isSpoof = false)
        {
            _queue.Clear();
            _current = null;
            Enqueue(speaker, text, duration, isSpoof);
        }

        /// <summary>Incidental warning: spoken only when nobody else is talking, so it never cuts off the story.</summary>
        public void Say(SpeakerId speaker, string text, float duration = 3f)
        {
            if (!_current.HasValue) Enqueue(speaker, text, duration);
        }

        public void ClearAll()
        {
            _queue.Clear();
            _current = null;
            _timer = 0f;
        }

        private void Update()
        {
            if (!_current.HasValue) return;
            _timer -= Time.deltaTime;
            if (_timer <= 0f) AdvanceNext();
        }

        private void AdvanceNext()
        {
            if (_queue.Count > 0)
            {
                _current = _queue.Dequeue();
                _timer = _current.Value.Duration;
            }
            else
            {
                _current = null;
            }
        }

        public string GetFormattedLine()
        {
            if (!_current.HasValue) return string.Empty;
            var line = _current.Value;
            string hex = ColorUtility.ToHtmlStringRGB(GetSpeakerColor(line.Speaker));
            string tag = line.IsSpoof ? $"{line.Speaker.ToString().ToUpper()}?" : line.Speaker.ToString().ToUpper();
            return $"<color=#{hex}><b>{tag}:</b></color> {line.Text}";
        }

        public static Color GetSpeakerColor(SpeakerId speaker)
        {
            return speaker switch
            {
                SpeakerId.Varga => Palette.EngineGlow,
                SpeakerId.Anvil => Palette.PatchMismatched,
                SpeakerId.Pip   => Palette.TargetAccent,
                SpeakerId.Drenn => Palette.LatticeCore,
                SpeakerId.Vale  => Palette.PatchKorrin,
                SpeakerId.Tower => Palette.KeyLight,
                SpeakerId.Child => Palette.TargetAccent,
                SpeakerId.Noor  => Palette.KeyLight,
                SpeakerId.Teo   => Palette.PatchMismatched,
                SpeakerId.Lattice => Palette.LatticeCore,
                _               => Palette.HudText
            };
        }
    }
}
