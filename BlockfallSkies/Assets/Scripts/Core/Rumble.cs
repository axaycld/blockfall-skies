using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BlockfallSkies
{
    /// <summary>Controller vibration. The heavy motor carries weight (hits, blasts, wheels), the light one carries detail (guns, lock, clicks).</summary>
    public class Rumble : MonoBehaviour
    {
        private struct Beat { public float Low, High, Start, Time; }
        private static readonly List<Beat> _beats = new();
        private float _warn; private bool _lock, _ground, _on, _paused;
        /// <summary>What the two motors were last told to do.</summary>
        public static float Low { get; private set; }
        public static float High { get; private set; }

        /// <summary>One push that fades out over its length.</summary>
        public static void Pulse(float low, float high, float time)
        {
            if (_beats.Count > 24) _beats.RemoveAt(0);
            _beats.Add(new Beat { Low = low, High = high, Start = Time.unscaledTime, Time = time });
        }

        /// <summary>Follows a camera shake of the same strength, softer in a cutscene.</summary>
        public static void Follow(float k)
        {
            if (k < .1f) return; var gm = GameLoopManager.Instance; k = Mathf.Min(1f, k) * (gm != null && gm.InCutscene ? .45f : 1f);
            Pulse(k * .85f, k * .4f, .1f + .4f * k);
        }

        private void Update()
        {
            var gm = GameLoopManager.Instance; var pad = Gamepad.current; float now = Time.unscaledTime, low = 0f, high = 0f;
            if (gm == null || gm.Player == null) { Set(pad, 0f, 0f); return; }
            if (gm.IsPaused && !_paused) _beats.Clear(); _paused = gm.IsPaused;      // pausing goes quiet at once; the menu can still answer after that
            bool fly = gm.State == LoopState.Playing && !gm.InCutscene && !gm.IsPaused; if (fly) Flying(gm.Player, ref low, ref high); else { _lock = false; _ground = gm.Player.OnGround; _warn = 0f; }
            for (int i = _beats.Count - 1; i >= 0; i--)
            {
                var b = _beats[i]; float left = 1f - (now - b.Start) / b.Time; if (left <= 0f) { _beats.RemoveAt(i); continue; }
                low = Mathf.Max(low, b.Low * left); high = Mathf.Max(high, b.High * left);
            }
            bool use = pad != null && Options.Vibration && gm.Player.ActiveInput == InputDeviceType.Gamepad; Set(pad, use ? low : 0f, use ? high : 0f);
        }

        private void Flying(FlightController pl, ref float low, ref float high)
        {
            if (pl.OnGround) { low = .22f * Mathf.InverseLerp(5f, 90f, pl.Speed); if (!_ground && pl.Speed > 30f) Pulse(.7f, .35f, .3f); }      // wheels on the runway, and the touchdown
            else if (pl.Throttle > .95f) low = .07f;      // burner
            _ground = pl.OnGround;
            bool locked = pl.WeaponsAllowed && pl.HasMissileLock; if (locked && !_lock) Pulse(0f, .3f, .1f); _lock = locked;
            if (Missile.Inbound.Count == 0) { _warn = 0f; return; }
            _warn -= Time.deltaTime; if (_warn <= 0f) { _warn = .5f; Pulse(.4f, .2f, .16f); }      // missile on the way: a steady heartbeat
        }

        private void Set(Gamepad pad, float low, float high)
        {
            Low = Mathf.Clamp01(low); High = Mathf.Clamp01(high); bool on = Low > .01f || High > .01f; if (pad == null || !on && !_on) return; _on = on; pad.SetMotorSpeeds(on ? Low : 0f, on ? High : 0f);
        }

        private void Stop() { _beats.Clear(); _on = false; Low = High = 0f; foreach (var p in Gamepad.all) p.SetMotorSpeeds(0f, 0f); }
        private void OnApplicationFocus(bool focus) { if (!focus) Stop(); }
        private void OnDisable() => Stop();
    }
}
