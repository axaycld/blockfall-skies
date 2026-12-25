using System.Collections.Generic;
using UnityEngine;
using static BlockfallSkies.SpeakerId;

namespace BlockfallSkies
{
    /// <summary>Chapter 8: the Lattice turns on Korrin too. Fly beside the enemy, and cut the arms off an old man's shuttle.</summary>
    public class Mission8TheDefector : StoryMission
    {
        private class Arm { public EnemyCraft Joint; public Vector3 Root; public float Grip, Side; public readonly List<Transform> Bits = new(); }
        private static readonly Vector3[] Path = { new(-2300f, 720f, 4300f), new(-2600f, 620f, 2700f), new(-1900f, 520f, 900f), new(-900f, 420f, -500f), new(-300f, 330f, -1900f) };
        private readonly List<Arm> _arms = new(); private GameObject _shuttle; private int _leg, _hp, _cut; private float _nextArm; private EnemyCraft _drenn;

        protected override void OnCleanup() { foreach (var a in _arms) foreach (var b in a.Bits) if (b != null) Destroy(b.gameObject); _arms.Clear(); }
        protected override void Dress() { Atmosphere.Instance.Set(TimeOfDay.Dawn); Atmosphere.Instance.SetBlackout(1f, true); Citadels(1f); Fly(new Vector3(-700f, 520f, -700f), -10f); AddWingmen(("Varga", new Vector3(48f, 6f, -40f))); }

        protected override void Enter(int beat)
        {
            switch (beat)
            {
                case 0:
                {
                    Cut("CHAPTER 8: THE DEFECTOR"); var hull = Prop("Siege_Cruiser", new Vector3(-1600f, 620f, 2300f), 120f, Livery.Korrin, .8f); Vector3 h = hull.transform.position; Cam.Orbit(hull.transform, new Vector3(20f, 520f, 60f), new Vector3(60f, 400f, 20f), 9f, 46f, 40f, Wipe.Black, 1.2f); for (int i = 0; i < 26; i++) Cue(i * .5f, () => { Vector3 p = hull.transform.TransformPoint(Random.Range(-24f, 24f), Random.Range(-10f, 30f), Random.Range(-110f, 110f)); Fx.Blocks(p, 14, 4f, Vector3.up * 22f, new Color(.25f, .27f, .3f), 20f); Fx.Glow(p, 40f, .4f, new Color(.35f, .8f, 1f)); });
                    float t = Talk((Pip, "Commander, the Lattice is eating a cruiser. Not one of ours. One of THEIRS."), (Drenn, "Mayday. Mayday. This is Marshal Drenn on every channel I have. It does not know us any more. It is taking my people."), (Varga, "It ran out of our planes, so it started on hers."), (Drenn, "I have an old man in a freighter who says he built it. I cannot protect him alone. Patchwork. Please."), (Pip, "She said please again."), (Varga, "...Kite. Your call. You are already turning, aren't you."));
                    On(1, () => { Score.Play(Mood.Battle); Cam.Move(h + new Vector3(420f, -60f, -420f), h + new Vector3(330f, 40f, -500f), h, h + Vector3.up * 30f, 7f, 48f, 40f); }); On(3, () => Cam.Orbit(Ptf, new Vector3(40f, 40f, 6f), new Vector3(110f, 28f, 6f), 8f)); On(5, () => Cam.Ride(Ptf, new Vector3(-9f, 3f, 24f), new Vector3(-5f, 3f, 18f), Ptf, 5f, 1f)); Cue(t, () => { Fx.Explosion(h, 90f); Destroy(hull); Go(1, true); }); break;
                }
                case 1:
                    Fly(new Vector3(-700f, 520f, -700f), -10f); Fight(""); AddWingmen(("Varga", new Vector3(48f, 6f, -40f)), ("Drenn", new Vector3(-55f, 10f, -10f))); if (Mate("Drenn") != null) Mate("Drenn").transform.position = Ahead(1200f, 0f, 60f); Pack(CraftKind.Mimic, "COPY", 6, Ahead(1500f, 0f, 60f), 340f, 34f, 700f); TargetsReady(); Talk((Drenn, "Six behind me. They are wearing my own squadron's voices."), (Valkyrie, "Marshal, we're home. Marshal, we're home."), (Drenn, "Do not listen to it, cargo pilot. I am trying not to.")); break;
                case 2: Fight(""); Shuttle(); _hp = 4; _cut = 0; _nextArm = 5f; Talk((Drenn, "That is the freighter. Doctor Vale is aboard, and forty technicians who said no."), (Vale, "Hello? Is this on? The arms come up from below. Shoot the bright joint, the joint is the only honest part!")); break;
                case 3:
                {
                    Cut("OREN VALE"); OnCleanup(); ClearTargets(); foreach (var w in Wingmen) if (w != null) w.enabled = true; if (_shuttle == null) Shuttle(); Cam.Orbit(_shuttle.transform, new Vector3(40f, 90f, 16f), new Vector3(110f, 66f, 10f), 14f, 48f, 40f, Wipe.Dissolve, 1.2f); Score.Play(Mood.Grief);
                    float t = Talk((Vale, "Thank you. I have not seen a morning in nineteen days."), (Vale, "I will say the hard part first. Zero four, one seven does not repair the Lattice. It ends it. No beams, no grid. Not for us, not for Korrin. Not ever."), (Pip, "But then everyone is just... cold. Everyone. For good."), (Drenn, "We were cold before. We were cold separately. That was the worst part of it."), (Noor, "We have candles! And Mrs. Adeyemi knows how to make a stove out of a bin. She did it in the Freeze."), (Vale, "...That child just solved what I could not solve in twelve years."));
                    On(2, () => Cam.Orbit(Ptf, new Vector3(-30f, 40f, 6f), new Vector3(-90f, 28f, 6f), 10f)); On(4, () => { Score.Play(Mood.Home); Cam.Move(new Vector3(-700f, 200f, -900f), new Vector3(-600f, 150f, -500f), new Vector3(-300f, 60f, 1500f), new Vector3(0f, 90f, 1700f), 13f, 50f, 40f); }); Cue(t, () => Go(4)); break;
                }
                case 4:
                {
                    Cut("TEO'S BADGE"); Vector3 b = new(24f, World.RunwayY, -1503f); Fly(new Vector3(-4f, World.RunwayY + 1.95f, -1530f), 0f, 0f); foreach (var w in Wingmen) if (w != null) Destroy(w.gameObject); Wingmen.Clear(); Lamp(LampSpot); var hers = Prop("Squadron_Fighter", new Vector3(-6f, World.RunwayY + 1.6f, -1492f), 25f, Livery.Korrin); Person(b, 270f, "#6A4B2C", "#1C1614", "#5C3A26"); Person(b + new Vector3(-2.4f, 0f, 0f), 90f, "#E6E9EC", "#C8B27A", "#E2B79A"); Cam.Move(b + new Vector3(1.6f, 2.1f, -6.4f), b + new Vector3(.2f, 1.8f, -4.4f), b + new Vector3(-1.2f, 1.4f, 0f), b + new Vector3(-1.2f, 1.45f, 0f), 13f, 46f, 34f, Wipe.Black, 1.5f); Score.Play(Mood.Silence);
                    float t = 1.8f; Cue(t, () =>
                    {
                        float e = Talk((Anvil, "They said to stay in bed. I said I would stand up when I met you, so I could hit you."), (Drenn, "You may. First, this is yours."), (Anvil, "...This is his badge."), (Drenn, "Teo Okoro. He fixed the heaters in Halvet with a soup spoon. My mother is warm because of him. He was alive on Sunday."), (Anvil, "Where."), (Drenn, "At the core. He would not leave the others. He told me to look for a man with a lamp."), (Varga, "Then that is where we are going. Tomorrow. Everyone who can fly, theirs and ours."), (Varga, "I have never once said this to a crew. You are all coming home. I promise."));
                        On(2, () => { Score.Play(Mood.Grief); Cam.Move(b + new Vector3(-3.6f, 1.8f, -1.5f), b + new Vector3(-3.4f, 1.75f, -1.3f), b + Vector3.up * 1.55f, b + Vector3.up * 1.55f, 5f, 42f, 38f); }); Vector3 d = b + new Vector3(-2.4f, 1.55f, 0f); On(3, () => Cam.Move(b + new Vector3(1.2f, 1.8f, -1.5f), b + new Vector3(.9f, 1.75f, -1.3f), d, d, 10f, 42f, 34f)); On(5, () => Cam.Move(LampSpot + new Vector3(3.4f, .9f, -4f), LampSpot + new Vector3(2.4f, .7f, -2.8f), LampSpot + Vector3.up * .5f, LampSpot + Vector3.up * .6f, 7f, 46f, 36f)); On(6, () => { Score.Play(Mood.Home); Cam.Move(new Vector3(-26f, 11f, -1545f), new Vector3(-44f, 40f, -1600f), new Vector3(10f, 8f, -1500f), new Vector3(10f, 30f, -1400f), 12f, 48f, 56f); }); Cue(e + .8f, () => Complete($"CHAPTER 8 COMPLETE: THE DEFECTOR\nTeo is alive.   Arms cut: {_cut}.\nThe commander who never promises just made a promise."));
                    }); break;
                }
            }
        }

        private void Shuttle() { _shuttle = Prop("Freighter", Path[0], 180f, Livery.Korrin); _leg = 1; if (Vector3.Distance(Ptf.position, Path[0]) > 2600f) Fly(Path[0] + new Vector3(500f, 90f, 900f), 200f); if (Mate("Drenn") == null) AddWingmen(("Varga", new Vector3(48f, 6f, -40f)), ("Drenn", new Vector3(-55f, 10f, -10f))); }

        private void Reach()
        {
            Vector3 f = _shuttle.transform.forward; float side = Random.value < .5f ? -1f : 1f; Vector3 root = _shuttle.transform.position + f * 520f + Vector3.Cross(Vector3.up, f) * (side * 210f); root.y = World.Surface(root); var a = new Arm { Root = root, Side = side, Joint = Add(CraftKind.Node, "ARM JOINT", root, 85f) }; a.Joint.Resize(15f); var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            for (int i = 0; i < 16; i++) a.Bits.Add(Models.AddMesh(null, "ArmBlock", cube, Models.Mat(i % 4 == 0 ? "EmCyan" : i % 2 == 0 ? "Paint" : "Paint2", Livery.Korrin), root, Vector3.one * Mathf.Lerp(30f, 13f, i / 15f), true).transform); _arms.Add(a); Fx.Energy(root + Vector3.up * 20f, 30f); if (Pl.CurrentTarget == null) TargetsReady();
        }

        protected override void Run(int beat, float t)
        {
            float dt = Time.deltaTime; int left = Alive(); if (beat == 1) { Seq.SetObjective($"Get the copies off Drenn   |   {left} left"); if (left == 0) Go(2, true); return; }
            if (beat is not (2 or 3) || _shuttle == null) return; var s = _shuttle.transform; Vector3 to = Path[_leg] - s.position; if (to.magnitude < 160f && _leg < Path.Length - 1) _leg++; s.rotation = Quaternion.RotateTowards(s.rotation, Quaternion.LookRotation(to), 9f * dt); s.position += s.forward * (66f * dt); if (beat == 3) return;
            for (int i = _arms.Count - 1; i >= 0; i--)
            {
                var a = _arms[i]; a.Grip += dt / 21f; Vector3 grab = s.TransformPoint(a.Side * 9f, -3f, 0f), tip = Vector3.Lerp(a.Root + Vector3.up * 60f, grab, Mathf.SmoothStep(0f, 1f, a.Grip * 1.15f)), mid = Vector3.Lerp(a.Root, tip, .5f) + Vector3.up * 70f + Vector3.Cross(Vector3.up, s.forward) * (a.Side * 130f);
                Vector3 On(float k) => Vector3.Lerp(Vector3.Lerp(a.Root, mid, k), Vector3.Lerp(mid, tip, k), k); for (int k = 0; k < a.Bits.Count; k++) { float u = k / (a.Bits.Count - 1f); a.Bits[k].position = On(u); a.Bits[k].rotation = Quaternion.LookRotation(On(Mathf.Min(1f, u + .05f)) - On(u - .05f)); }
                a.Joint.transform.position = On(.72f); bool dead = !a.Joint.IsAlive, got = a.Grip >= 1f; if (!dead && !got) continue; foreach (var b in a.Bits) { Fx.Blocks(b.position, 6, 4f, Vector3.zero, new Color(.24f, .26f, .3f), 26f); Destroy(b.gameObject); } _arms.RemoveAt(i);
                if (dead) { _cut++; if (_cut == 1) Radio.ClearAndPlay(Vale, "Yes! Like that! Oh, I built it so well, I am so sorry I built it so well.", 4f); else if (_cut == 4) Radio.ClearAndPlay(Drenn, "Good shooting. In another year I would have liked to fly with you, not at you.", 4.2f); }
                else { _hp--; a.Joint.Withdraw(); Fx.Explosion(s.position, 16f); Gm.Shake(.4f); Radio.ClearAndPlay(Vale, _hp > 1 ? "It has torn a piece off us! People are holding hands back here!" : "We cannot take another one like that!", 3.4f); if (_hp <= 0) { Fx.Explosion(s.position, 40f); Fail("THE FREIGHTER IS LOST\nForty-one more names."); return; } }
            }
            float way = Mathf.Clamp01(1f - (Vector3.Distance(s.position, Path[_leg]) / 1900f + (Path.Length - 1 - _leg)) / (Path.Length - 1f)); bool last = _leg == Path.Length - 1 && to.magnitude < 500f; if ((_nextArm -= dt) <= 0f && !last && _arms.Count < 2) { _nextArm = way > .55f ? 9f : 12f; Reach(); }
            if (Step == 0 && way > .45f) { Step = 1; foreach (var e in Pack(CraftKind.Mimic, "COPY", 3, s.position + Vector3.up * 200f, 500f, 30f, 500f)) e.IsSide = true; Talk((Valkyrie, "We're home. We're home."), (Varga, "Those are my pilots' voices. Shoot them down, Kite. Please. Let them rest.")); }
            Seq.SetObjective($"Protect Vale's freighter. Shoot the bright joints   |   HULL {_hp}/4   |   {way * 100f:0}% home"); if (last) Go(3, false);
        }

        public override void CollectMarkers(List<Marker> m) { if (Beat == 2 && _shuttle != null) { m.Add(new Marker(_shuttle.transform.position + Vector3.up * 10f, new Color(.6f, 1f, .7f), "DR. VALE", Vector3.Distance(_shuttle.transform.position, Ptf.position) > 1500f)); foreach (var a in _arms) if (a.Joint != null) m.Add(new Marker(a.Joint.transform.position, Palette.LatticeCore, $"GRABS IN {21f * (1f - a.Grip):0}")); } }
    }
}
