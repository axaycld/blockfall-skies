using System.Collections.Generic;
using UnityEngine;
using static BlockfallSkies.SpeakerId;

namespace BlockfallSkies
{
    /// <summary>Chapter 5: alone and low through the gorge to hear a tape, then out again while the canyon closes.</summary>
    public class Mission5CanyonSignal : StoryMission
    {
        private const float Ceiling = 150f; private static readonly Vector3 Relay = new(-5450f, 0f, 1700f);
        private static readonly Vector3[] In = { new(-1300f, 80f, -900f), new(-2300f, 80f, -950f), new(-3050f, 75f, -200f), new(-3150f, 70f, 900f), new(-3420f, 65f, 1780f), new(-4050f, 45f, 1870f), new(-4700f, 60f, 1870f) }, Out = { new(-4500f, 55f, 1870f), new(-4050f, 45f, 1870f), new(-3500f, 70f, 1850f), new(-3150f, 110f, 1000f), new(-2900f, 160f, -100f), new(-2100f, 220f, -1100f) };
        private readonly List<GameObject> _walls = new(); private Vector3[] _path = In; private int _next; private float _listen, _far; private Vector3 _mast; private GameObject _glass;

        protected override void OnCleanup() { foreach (var w in _walls) if (w != null) Destroy(w); _walls.Clear(); }

        protected override void Dress()
        {
            Atmosphere.Instance.Set(TimeOfDay.Dawn); Atmosphere.Instance.SetBlackout(1f, true); Citadels(1f); Fly(new Vector3(-250f, 110f, -1500f), -60f); _mast = new Vector3(Relay.x, World.Height(Relay.x, Relay.z), Relay.z);
            // An old relay tower of stacked blocks on the canyon's lip
            var g = new GameObject("Relay"); g.transform.position = _mast; Props.Add(g); var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); for (int i = 0; i < 9; i++) { float w = 15f - i * 1.3f; Models.AddMesh(g.transform, "Block", cube, Models.Mat(i % 3 == 2 ? "Paint2" : "Concrete"), new Vector3(0f, 6f + i * 11f, 0f), new Vector3(w, 11f, w), true); } Models.AddMesh(g.transform, "Dish", cube, Models.Mat("White"), new Vector3(0f, 74f, 9f), new Vector3(22f, 22f, 3f), true); Models.AddMesh(g.transform, "Light", cube, Models.Mat("EmWarm"), new Vector3(0f, 106f, 0f), Vector3.one * 5f);
        }

        protected override void Enter(int beat)
        {
            switch (beat)
            {
                case 0:
                {
                    Cut("CHAPTER 5: CANYON SIGNAL"); Lamp(LampSpot); Person(LampSpot + new Vector3(1.2f, 0f, .2f), 200f, "#6A4B2C"); Cam.Move(LampSpot + new Vector3(-3.5f, 1.4f, -4.5f), LampSpot + new Vector3(-2.2f, 1.7f, -3.2f), LampSpot + new Vector3(.5f, 1.1f, 0f), LampSpot + new Vector3(.8f, 1.3f, 0f), 9f, 46f, 38f, Wipe.Black, 1.2f); Score.Play(Mood.Home);
                    float t = Talk((Anvil, "My brother Teo fixed Lattice platforms. Night one, he stayed behind so his crew could leave."), (Anvil, "He was scared of the dark, growing up. So I leave a light on. Stupid, isn't it?"), (Pip, "Not stupid. Um. Kite, that number your wing keeps humming, zero four one seven? It is not noise. It is an address."), (Pip, "There is an old relay up the northern canyon still talking to it. Someone left us a message."), (Varga, "One plane, under the radar, no wingmen. If they see you, I cannot reach you."), (Anvil, "Follow the river. And if you lose your way back, look for the lamp."));
                    On(2, () => { Score.Play(Mood.Tension); Cam.Orbit(Ptf, new Vector3(140f, 34f, 5f), new Vector3(190f, 24f, 6f), 8f, 48f, 42f); }); On(4, () => Cam.Move(new Vector3(-3500f, 130f, 1500f), new Vector3(-3750f, 90f, 1830f), new Vector3(-4050f, 80f, 1870f), new Vector3(-4400f, 60f, 1870f), 9f, 54f, 48f)); Cue(t, () => Go(1, true)); break;
                }
                case 1: Fly(new Vector3(-250f, 110f, -1500f), -60f); Unarmed(""); _path = In; _next = 0; Talk((Pip, "Radio silence from here. I will do the talking. I am nervous, so there will be a lot of it.")); break;
                case 2:
                    Fight(""); _listen = 0f; _far = 0f; Pack(CraftKind.Drone, "SEARCH DRONE", 3, _mast + new Vector3(300f, 260f, 500f), 300f, 28f, 600f).ForEach(d => d.IsSide = true); TargetsReady(); Score.Play(Mood.Grief); break;
                case 3:
                {
                    Cut("IT HEARD THE TAPE"); ClearTargets(); Vector3 c = new(-4700f, 60f, 1870f); Cam.Move(c + new Vector3(500f, 60f, 0f), c + new Vector3(360f, 30f, 0f), c, c + Vector3.up * 20f, 6f, 54f, 46f); Walls(); Score.Play(Mood.Battle); for (int i = 0; i < 6; i++) Cue(.6f + i * .5f, () => { Fx.Energy(c + new Vector3(Random.Range(-250f, 250f), Random.Range(0f, 80f), Random.Range(-60f, 60f)), 14f); Gm.Shake(.4f); });
                    float t = Talk((Pip, "Kite, the canyon is moving. The actual canyon. The Lattice is pulling blocks out of the cliffs!"), (Anvil, "I do not care about radio silence. Get out of there! Fly to the lamp!")); Cue(t, () => Go(4, true)); break;
                }
                case 4: Fly(new Vector3(-5250f, 130f, 1850f), 90f, 150f); if (_walls.Count == 0 || _walls[0] == null) Walls(); Unarmed(""); _path = Out; _next = 0; Score.Play(Mood.Battle); break;
                case 5:
                {
                    Cut("SOMEONE IS WATCHING"); _glass = Prop("Squadron_Fighter", Ahead(300f, 90f, 40f), Ptf.eulerAngles.y, Livery.Korrin); foreach (float s in new[] { -.74f, .74f }) Models.AddFlame(_glass.transform, new Vector3(s, 0f, -8.4f), .5f, 6f, new Color(.5f, .9f, 1f)); Cam.Ride(Ptf, new Vector3(-24f, 6f, -30f), new Vector3(-14f, 5f, -18f), _glass.transform, 8f, .8f); Score.Play(Mood.Tension);
                    float t = Talk((Pip, "New contact, right beside you! Where did that come from?!"), (Drenn, "Be still, cargo pilot. If I wanted you in the sea, you would be in it."), (Drenn, Story.Mercy ? "You let my boats go. So today I did not see you in that canyon." : "You shot at my boats. Today I am too tired to hate you. Next time I will not be."), (Drenn, "But I know how you fly. I have seen those hands before, a long time ago, from a roof."), (Varga, "Kite, come home. Whatever that tape said, we are playing it to everyone."), (Vale, "...if you can hear this, I built it to keep you warm. I am so sorry."));
                    On(2, () => Cam.Ride(_glass.transform, new Vector3(16f, 4f, 30f), new Vector3(8f, 3f, 20f), _glass.transform, 9f, 1f, 48f, 36f)); On(4, () => Cam.Orbit(Ptf, new Vector3(30f, 40f, 7f), new Vector3(95f, 32f, 9f), 6f)); On(5, () => { Score.Play(Mood.Grief); Cam.Move(new Vector3(300f, 420f, 300f), new Vector3(100f, 520f, 700f), WorldBuilder.Citadels[0].transform.position, WorldBuilder.Citadels[0].transform.position + Vector3.up * 40f, 7f, 50f, 40f); }); Cue(t + .8f, () => Complete("CHAPTER 5 COMPLETE: CANYON SIGNAL\nThe Lattice was never hijacked. It was hungry, and it was locked from the inside.\n04-17 turns it off.")); break;
                }
            }
        }

        private void Walls()
        {
            OnCleanup(); var east = Quaternion.LookRotation(Vector3.right); foreach (var (x, gx, gy) in new[] { (-4900f, 20f, 10f), (-4450f, -25f, 0f), (-3800f, 22f, 20f) }) { var w = AssemblyWall.Spawn(new Vector3(x, 65f, 1870f), east, 84f, new Vector2(gx, gy), 34f, 14f, false); w.Struck = Struck; _walls.Add(w.gameObject); }
        }
        private static void Struck() => Radio.ClearAndPlay(Pip, "You went THROUGH it! Look for the blue edges, Kite, the blue edges!", 3.2f);

        protected override void Run(int beat, float t)
        {
            if (beat == 5 && _glass != null) { Vector3 g = Ahead(26f, 24f, 4f); _glass.transform.position = Vector3.Lerp(_glass.transform.position, g, 1f - Mathf.Exp(-1.4f * Time.deltaTime)) + Pl.Velocity * (Time.deltaTime * .6f); _glass.transform.rotation = Quaternion.Slerp(_glass.transform.rotation, Ptf.rotation, 2f * Time.deltaTime); }
            if (beat is 1 or 4) Follow(beat); if (beat != 2) return;
            bool near = Vector3.Distance(Ptf.position, _mast + Vector3.up * 90f) < 850f; if (near) _listen += Time.deltaTime; else _far += Time.deltaTime;
            // The tape only runs while the aircraft stays close enough to hear it
            void Tape(int step, float at, SpeakerId who, string text, float len) { if (Step != step || _listen < at) return; Step++; Radio.ClearAndPlay(who, text, len); }
            Tape(0, 1f, Pip, "You have the signal. Circle the tower. There is a voice on it.", 3.6f); Tape(1, 5f, Vale, "This is Oren Vale. If you are hearing this, I am locked inside my own machine.", 5.2f); Tape(2, 11f, Vale, "Twelve winters ago the lines froze, and on the seventeenth of April we finished counting. Three thousand and six.", 6.4f); Tape(3, 18f, Vale, "So I built a thing that could not break. I told it: whatever is lost, put it back. I never told it when to stop.", 6.6f);
            Tape(4, 25.4f, Vale, "It rebuilds with whatever is near. Ships. Bridges. Soon it will not ask whose.", 5f); Tape(5, 31f, Teo, "Doctor, they are at the door. Tell them the numbers!", 3.6f); Tape(6, 35f, Anvil, "...That is Teo. Pip. That is my brother's voice.", 4f); Tape(7, 39.5f, Vale, "Zero four, one seven. The day I failed. It is the only thing it will still listen to.", 4.6f);
            Seq.SetObjective(near ? $"Stay close to the relay and listen   |   {Mathf.Min(100f, _listen / 44f * 100f):0}%" : "Too far, the tape is fading! Get back to the tower"); if (_listen >= 44f) Go(3);
        }

        private void Follow(int beat)
        {
            Vector3 g = _path[_next]; Vector3 d = g - Ptf.position; d.y *= .5f; Vector3 along = _next + 1 < _path.Length ? _path[_next + 1] - g : g - _path[_next - 1]; if (d.magnitude < 190f || (d.magnitude < 600f && Vector3.Dot(-d, along) > 0f)) { _next++; Sfx.Ui(Sfx.Clip.Kill, .35f); }
            if (_next >= _path.Length) { Gm.RadarDetectionPct = 0f; Go(beat == 1 ? 2 : 5, beat == 1); return; }
            if (beat == 4) { Seq.SetObjective("GET OUT! Fly through the gaps with blue edges   |   " + Pl.Hint("Boost")); return; }
            bool high = Pl.Altitude > Ceiling && Seq.BeatElapsed > 7f; Seq.SetObjective(high ? $"TOO HIGH! Drop below {Ceiling:0} m" : $"Stay below {Ceiling:0} m and follow the river   |   {_next}/{_path.Length}"); Gm.RadarDetectionPct = Mathf.Clamp(Gm.RadarDetectionPct + (high ? 20f : -30f) * Time.deltaTime, 0f, 100f);
            if (Gm.RadarDetectionPct >= 100f) { Gm.RadarDetectionPct = 40f; Vector3 p = Ptf.position + Ptf.right * (Random.value < .5f ? -10f : 10f); Fx.Explosion(p, 9f); Gm.PlayerPlane.DamageAtWorldPoint(p, 2.5f); Radio.ClearAndPlay(Pip, "They saw you! Flak! Get back down in the dirt!", 3f); }
            if (Step == 0 && _next >= 2) { Step = 1; Talk((Pip, "My mum was a radio operator. She said silence is just someone deciding what to say."), (Pip, "You decide a lot, Kite.")); }
            if (Step == 1 && _next >= 5) { Step = 2; Talk((Pip, "Bridge ahead. You are not going to go under it. You are going under it. Okay.")); }
        }

        public override void CollectMarkers(List<Marker> m)
        {
            if (Beat is 1 or 4 && _next < _path.Length) { GameObject wall = null; if (Beat == 4) foreach (var w in _walls) if (w != null && w.transform.position.x > Ptf.position.x && (wall == null || w.transform.position.x < wall.transform.position.x)) wall = w; if (wall != null) { m.Add(new Marker(wall.GetComponent<AssemblyWall>().Gap, Palette.EngineGlow, "GAP", true)); return; } m.Add(new Marker(_path[_next], Palette.EngineGlow, "RIVER", true)); if (_next + 1 < _path.Length) m.Add(new Marker(_path[_next + 1], Palette.EngineGlow)); } else if (Beat == 2) m.Add(new Marker(_mast + Vector3.up * 100f, Palette.EngineGlow, "RELAY", _listen < 1f || Vector3.Distance(Ptf.position, _mast) > 800f));
        }
    }
}
