using System.Collections.Generic;
using UnityEngine;
using static BlockfallSkies.SpeakerId;

namespace BlockfallSkies
{
    /// <summary>Chapter 4: a carrier that rebuilds itself, and what to do about the people still inside when it stops.</summary>
    public class Mission4ItGrewBack : StoryMission
    {
        private static readonly Vector3 Post = new(-1500f, 640f, -900f); private GameObject _ship; private EnemyCraft _core; private readonly List<EnemyCraft> _boats = new(); private float _cycle, _launch, _fall, _spray; private bool _shot, _arriving, _floating; private readonly bool[] _wet = new bool[27]; private static readonly Vector3 Grave = new(-1000f, 0f, -1200f);
        private static void Gloom(bool on) { Atmosphere.Instance.SetStorm(on); Fx.Rain = false; }      // the carrier brings its own weather

        protected override void Dress()
        {
            Atmosphere.Instance.Set(TimeOfDay.Day); Citadels(1f); _boats.Clear(); _shot = _arriving = _floating = false; System.Array.Clear(_wet, 0, _wet.Length); _fall = _spray = 0f; _ship = Prop("Korrin_Carrier", Post, 70f, Livery.Korrin); Fly(new Vector3(-300f, 620f, -3600f), -20f); AddWingmen(("Anvil", new Vector3(-48f, 6f, -40f)), ("Varga", new Vector3(48f, 6f, -40f)));
        }

        protected override void Enter(int beat)
        {
            switch (beat)
            {
                case 0:
                {
                    // It arrives the way weather does: a glow in the cloud, then a hull that does not end, then its shadow on everyone below
                    Cut("CHAPTER 4: IT GREW BACK"); Gloom(true); Clouds.Deck(850f); Score.Play(Mood.Silence); _arriving = true; Vector3 r = Mission1NightFreight.Roof(); _ship.transform.SetPositionAndRotation(new Vector3(-20f, 985f, -60f), Quaternion.Euler(3f, 62f, 0f)); var dread = Dread.On(_ship, 850f, new Vector3(0f, -19f, 2f));
                    var kid = Mission1NightFreight.MakeNoor(r, 180f, false); Props.Add(kid); var life = kid.GetComponent<Life>(); life.Gaze = new Vector2(8f, -24f); Person(r + new Vector3(1.5f, 0f, .5f), 176f, "#6B4A5E", "#B9B4AA", "#8A5A3C"); Cam.Move(r + new Vector3(-2.3f, .75f, 5.2f), r + new Vector3(-1.8f, .6f, 4.4f), r + new Vector3(-22f, 26f, -60f), r + new Vector3(-26f, 38f, -60f), 9.5f, 64f, 58f, Wipe.Black, 1.4f);
                    Cue(5.2f, () =>
                    {
                        float t = Talk((Pip, "It is over the bay. People are standing in the street just looking up at it."), (Noor, "Kite, it is so big it made our kitchen dark."), (Anvil, "Six hundred metres of warship, and we have three planes. One of them used to deliver yoghurt."), (Varga, "Four thousand people live under that shadow. I am not going to promise anyone comes home. I am asking you to go anyway."), (Anvil, "I left the lamp on by the strip. Same as every night. Somebody had better be there to turn it off."));
                        On(1, () => { Cam.Move(r + new Vector3(1f, 1.05f, -3f), r + new Vector3(.6f, 1.1f, -2.2f), r + new Vector3(.1f, 1.2f, 0f), r + new Vector3(0f, 1.3f, 0f), 4.5f, 38f, 34f); Cam.Focus(() => kid != null ? kid.transform.position + Vector3.up * 1.25f : r, 65f); });
                        On(2, () => { Score.Play(Mood.Tension); Cam.Move(new Vector3(640f, 16f, 330f), new Vector3(610f, 14f, 300f), new Vector3(190f, 420f, 60f), new Vector3(150f, 330f, 40f), 7f, 66f, 60f, Wipe.Dissolve, 1.1f); }); On(3, () => { _arriving = false; Destroy(dread); Cam.Frame(_ship.transform, new Vector3(34f, 8f, 60f), new Vector3(18f, 6f, 42f), 8f); }); On(4, () => Cam.Ride(Ptf, new Vector3(14f, 5f, 30f), new Vector3(-10f, 3f, 24f), Ptf, 7f, 1f)); Cue(t, () => Go(1, true));
                    }); break;
                }
                case 1: Gloom(true); _arriving = false; _ship.transform.rotation = Quaternion.Euler(0f, 70f, 0f); if (_ship.TryGetComponent<Dread>(out var old)) Destroy(old); Fly(new Vector3(-300f, 620f, -3600f), -20f); Fight(""); Pack(CraftKind.Drone, "ESCORT", 6, Post + new Vector3(500f, 80f, -900f), 420f, 32f); for (int i = 0; i < 2; i++) Add(CraftKind.Rebuilder, $"REBUILDER {i + 1}", Post + new Vector3(-300f + i * 700f, 160f, -700f), 45f); TargetsReady(); Talk((Varga, "Escorts first. Then we take her apart, one piece at a time."), (Pip, "Lead escort is Barnaby. Barnaby looks nervous.")); break;
                case 2: Gloom(true); Fight(""); _launch = 12f; foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -150f, 20f, 180f }) Part($"DECK GUN {Gm.Targets.Count + 1}", new Vector3(s * 78f, 42f, z), 55f); TargetsReady(); Talk((Drenn, "Patchwork Squadron, this is Marshal Drenn. That ship heats eleven towns tonight. Please turn around."), (Anvil, "She said please. Did everyone hear her say please?")); break;
                case 3: Gloom(true); Fight(""); _launch = 14f; foreach (float s in new[] { -1f, 1f }) foreach (float x in new[] { -16f, 16f }) Part($"ENGINE {Gm.Targets.Count + 1}", new Vector3(s * 66f + x, 0f, -316f), 90f); TargetsReady(); Talk((Varga, "Guns are gone. Get behind her and put out those engines."), (Anvil, "Kite, I have your left. Go.")); break;
                case 4:
                {
                    Cut("SHE IS GOING DOWN"); ClearTargets(); for (int i = 0; i < 9; i++) { float z = (i - 4) * 62f; Cue(.2f + i * .28f, () => Fx.Explosion(_ship.transform.TransformPoint(Random.Range(-90f, 90f), Random.Range(-10f, 40f), z), Random.Range(34f, 60f))); }
                    Cam.Orbit(_ship.transform, new Vector3(120f, 860f, 90f), new Vector3(165f, 760f, 40f), 9f, 46f, 40f); Cue(2.6f, () => { Fx.Energy(_ship.transform.position, 60f); Regrow.Start(_ship, 9f, new Vector3(105f, 34f, 300f)); Gm.Shake(.8f); });
                    float t = Talk((Pip, "You got it! It is coming apart! Kite, you actually got it!"), (Noor, "There is sun in our kitchen again!"), (Pip, "Wait. The pieces stopped falling."), (Pip, "Commander, they are going back. All of them are going back."), (Anvil, "We killed it. I watched us kill it."), (Varga, "Look at the middle. When it opens to rebuild, there is a light. That is its heart. Put everything you have in there."));
                    On(1, () => { Gloom(false); Cam.Orbit(_ship.transform, new Vector3(215f, 1150f, -240f), new Vector3(200f, 1050f, -200f), 4f, 50f, 46f, Wipe.Dissolve, 1.4f); }); On(2, () => { Score.Play(Mood.Silence); Cam.Orbit(_ship.transform, new Vector3(170f, 700f, -60f), new Vector3(200f, 560f, -30f), 7f, 44f, 38f); }); On(4, () => { Score.Play(Mood.Tension); Cam.Frame(_ship.transform, new Vector3(30f, 8f, 50f), new Vector3(16f, 5f, 34f), 5f); }); On(5, () => Cam.Orbit(_ship.transform, new Vector3(5f, 640f, 40f), new Vector3(-4f, 430f, 10f), 7f, 44f, 34f)); Cue(t, () => Go(5, true)); break;
                }
                case 5: Fight(""); _cycle = 0f; _launch = 20f; _core = Add(CraftKind.Node, "CARRIER HEART", Vector3.zero, 620f, false, _ship.transform); _core.Resize(36f); foreach (float s in new[] { -1f, 1f }) Part($"DECK GUN {(s < 0 ? 1 : 2)}", new Vector3(s * 78f, 42f, 60f), 45f).IsSide = true; TargetsReady(); break;
                case 6:
                    Fight(""); ClearTargets(); _boats.Clear(); for (int i = 0; i < 6; i++) { var b = Add(CraftKind.Lifeboat, $"LIFEBOAT {i + 1}", _ship.transform.TransformPoint((i % 2 == 0 ? -1f : 1f) * 125f, 10f, (i - 2.5f) * 70f), 14f); b.Destination = Post + new Vector3(-2600f + i * 160f, -520f, -1700f - i * 120f); _boats.Add(b); } Score.Play(Mood.Silence);
                    float end = Talk((Drenn, "All stations, this is Drenn on open radio. There are two hundred people on that ship. Most are nineteen. Let my boats out."), (Anvil, "Those crews dropped Ninth Street on sleeping families. Nobody would blame you, Kite."), (Varga, "I will not order this one either way. It is your trigger."), (Pip, "They are waving something. Kite, it is just a bedsheet.")); Cue(Mathf.Max(end + 3f, 24f), () => Go(7)); break;
                case 7:
                {
                    Story.Mercy = !_shot; Cut("THE BAY"); ClearTargets(); Score.Play(Mood.Silence); Vector3 c = Grave; _ship.transform.SetPositionAndRotation(c + Vector3.up * 330f, Quaternion.Euler(13f, 70f, 9f)); _fall = 34f; System.Array.Clear(_wet, 0, _wet.Length);
                    // Watched from just above the water, far enough back to see all of her and the wave she throws
                    Cam.Move(c + new Vector3(190f, 44f, -780f), c + new Vector3(150f, 38f, -730f), c + Vector3.up * 200f, c + Vector3.up * 85f, 13f, 60f, 56f, Wipe.Black, 1.2f); Cue(9.5f, () => { Score.Play(Story.Mercy ? Mood.Home : Mood.Grief);
                    float t = Story.Mercy
                        ? Talk((Pip, "All six boats are down on the water. They are pulling each other out."), (Drenn, "Patchwork. That was... I have no word for it in your language. I will remember it."), (Anvil, "Hm. Would have been easier, the other way."), (Anvil, "Not better, though. Do not tell anyone I said that."), (Noor, "Kite! The sun came all the way back! I put your drawing in the window so you can find us!"))
                        : Talk((Pip, "The boats... there are only some of them left."), (Drenn, "I asked you. I said please."), (Varga, "We will all carry that one, not only you."), (Anvil, "Come on, delivery truck. Let's just go home."), (Noor, "Kite? The sun came back. Why does everybody on the radio sound sad?"));
                    On(2, () => Cam.Orbit(Ptf, new Vector3(35f, 46f, 6f), new Vector3(110f, 30f, 8f), 7f)); On(4, () => Cam.Move(new Vector3(-300f, 60f, 520f), new Vector3(-420f, 120f, 650f), new Vector3(-400f, 40f, 1100f), new Vector3(-300f, 70f, 1500f), 7f)); Cue(t + .6f, () => Complete($"CHAPTER 4 COMPLETE: IT GREW BACK\n{(Story.Mercy ? "The lifeboats reached the water. Someone across the bay will remember." : "The lifeboats were fired on. Someone across the bay will remember.")}")); }); break;
                }
            }
        }

        private EnemyCraft Part(string label, Vector3 at, float hp) => Add(CraftKind.ShipPart, label, at, hp, false, _ship.transform);

        protected override void Run(int beat, float t)
        {
            int left = Alive(); if (beat < 6 && !_arriving && _ship != null) _ship.transform.position = Post + new Vector3(Mathf.Sin(Time.time * .04f) * 160f, Mathf.Sin(Time.time * .2f) * 6f, 0f);
            if (beat is 2 or 3 or 5 && (_launch -= Time.deltaTime) <= 0f) { _launch = 22f; int n = 0; foreach (var e in Gm.Targets) if (e != null && e.IsAlive && e.Kind == CraftKind.Drone) n++; for (; n < 3; n++) Add(CraftKind.Drone, "LAUNCHED DRONE", _ship.transform.TransformPoint((n - 1) * 78f, 60f, 300f), 26f, true).Home = Post + Vector3.up * 120f; }
            switch (beat)
            {
                case 1: Seq.SetObjective($"Clear the carrier's escorts   |   {left} left"); if (left == 0) Go(2, true); break;
                case 2: Seq.SetObjective($"Destroy the deck guns   |   {left} left"); if (left == 0) Go(3, true); break;
                case 3: Seq.SetObjective($"Get behind the carrier and destroy the engines   |   {left} left"); if (left == 0) Go(4); break;
                case 5:
                    _cycle = Mathf.Repeat(_cycle + Time.deltaTime, 24f); bool open = _cycle < 16f; if (_core != null && _core.IsAlive && _core.Armoured == open) { _core.Armoured = !open; if (open) { Fx.Energy(_core.transform.position, 40f); Radio.ClearAndPlay(Pip, "It is opening again! The light, Kite, hit the light!", 3f); } else Radio.ClearAndPlay(Pip, "It is closing up. Break off, wait for it!", 3f); }
                    if (t > 6f && Step == 0) { Step = 1; Talk((Anvil, "It has a heartbeat. Why does a machine have a heartbeat?")); }
                    Seq.SetObjective(open ? $"HIT THE HEART WHILE IT IS OPEN   |   closes in {16f - _cycle:0}" : $"The heart is armoured   |   opens in {24f - _cycle:0}"); if (_core == null || _core.IsAlive) break; Fx.Explosion(_ship.transform.position, 90f); Fx.Energy(_ship.transform.position, 90f); Gm.Shake(1f); for (int i = 0; i < 6; i++) Fx.Burning(_ship.transform.TransformPoint(Random.Range(-100f, 100f), 36f, Random.Range(-260f, 260f)), 22f, 70f, _ship.transform); Go(6); break;
                case 6: case 7:
                    if (_ship != null) Sink(beat);
                    if (beat == 7) break; int safe = 0; foreach (var b in _boats) if (b != null && b.IsAlive) safe++; if (safe < _boats.Count && !_shot) { _shot = true; Radio.ClearAndPlay(Pip, "Kite... that was a lifeboat.", 4f); }
                    Seq.SetObjective(_shot ? $"Lifeboats left: {safe}" : "Lifeboats are leaving the ship. Hold your fire, or don't."); break;
            }
        }

        /// <summary>She falls, and each part of the hull hits the sea when it really gets there. The water stops her, she wallows level, then settles and burns.</summary>
        private void Sink(int beat)
        {
            float dt = Time.deltaTime; if (dt <= 0f) return; Transform s = _ship.transform; if (beat == 6) { float low = 1e9f; for (int i = 0; i < 27; i++) low = Mathf.Min(low, Hull(i).y); if (low > 60f) { s.position += Vector3.down * (9f * dt); s.Rotate(.55f * dt, 0f, .5f * dt); } return; }
            int wet = 0; for (int i = 0; i < 27; i++)
            {
                Vector3 p = Hull(i); if (p.y > 0f) continue; wet++; if (_wet[i]) continue; _wet[i] = true; p.y = 0f; float hard = Mathf.InverseLerp(4f, 50f, _fall); if (hard < .05f) continue;
                Fx.Splash(p, Mathf.Lerp(40f, 110f, hard)); Fx.Column(p, Mathf.Lerp(70f, 240f, hard)); Gm.Shake(.3f + .7f * hard); if (_floating) continue; _floating = true; Fx.Surge(p, 300f); Fx.Column(p, 330f); Sfx.Ui(Sfx.Clip.FarBoom, 1f, .6f); Sfx.Ui(Sfx.Clip.Splash, 1f, .55f);
            }
            float under = wet / 27f; if (wet == 0) _fall = Mathf.Min(62f, _fall + 11f * dt); else _fall = Mathf.Lerp(_fall, Mathf.Lerp(16f, 3.2f, Mathf.Clamp01(under * 1.6f)), 1f - Mathf.Exp(-(.3f + 1.9f * under) * dt));
            if (s.position.y > -72f) s.position += Vector3.down * (_fall * dt); if (wet == 0) { s.Rotate(1.1f * dt, 0f, .5f * dt); return; } s.rotation = Quaternion.RotateTowards(s.rotation, Quaternion.Euler(5f, 70f, 11f), 3.4f * Mathf.Clamp01(under * 2.4f) * dt);
            // White water all along the line where hull meets sea, for as long as she is moving
            for (_spray += Mathf.Lerp(14f, 110f, Mathf.InverseLerp(3f, 30f, _fall)) * dt; _spray >= 1f; _spray -= 1f) { Vector3 p = s.TransformPoint((Random.value < .5f ? -1f : 1f) * Random.Range(92f, 124f), 0f, Random.Range(-325f, 325f)); if (s.TransformPoint(s.InverseTransformPoint(p).x, -44f, s.InverseTransformPoint(p).z).y > 4f) continue; p.y = 1f; Fx.Mist(p, new Vector3(Random.Range(-6f, 6f), Random.Range(12f, 22f + _fall * 1.4f), Random.Range(-6f, 6f)), Random.Range(18f, 38f), Random.Range(1.4f, 2.6f), new Color(.96f, .99f, 1f, .95f)); }
            if (Random.value < .5f * dt) { Vector3 p = s.TransformPoint(Random.Range(-70f, 70f), Random.Range(60f, 110f), Random.Range(-240f, 240f)); if (p.y > 10f) Fx.Explosion(p, Random.Range(18f, 40f)); }
        }
        private Vector3 Hull(int i) => _ship.transform.TransformPoint((i % 3 - 1) * 72f, -44f, (i / 3 - 4) * 78f);

        public override void CollectMarkers(List<Marker> m) { if (_ship != null && Beat is >= 1 and <= 5) m.Add(new Marker(_ship.transform.position + Vector3.up * 60f, Palette.LatticeCore, "CARRIER")); }
    }
}
