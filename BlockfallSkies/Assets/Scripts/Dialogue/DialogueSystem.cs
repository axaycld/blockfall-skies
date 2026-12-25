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
    /// Priority-queued radio dialogue system for Blockfall Skies.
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
                Sfx.Ui(Sfx.Clip.Radio, .35f);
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
