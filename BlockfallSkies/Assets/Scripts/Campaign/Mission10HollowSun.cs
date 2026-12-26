using System.Collections.Generic;
using UnityEngine;
using static BlockfallSkies.SpeakerId;

namespace BlockfallSkies
{
    /// <summary>Chapter 10: into the core, out again, and home to a city with no lights except the ones people lit by hand.</summary>
    public class Mission10HollowSun : StoryMission
    {
        private const float Y = 2600f, Z = 1600f, Mouth = -5000f, Exit = 4800f, Hollow = 820f, Bore = 112f; private static readonly Vector3 Heart = new(-200f, Y, Z); private static readonly float[] LockX = { -4050f, -3250f, -2450f, -1650f };
        private readonly List<AssemblyWall> _walls = new(); private readonly List<EnemyCraft> _locks = new(), _sinks = new(); private EnemyCraft _core; private GameObject _sun, _candles; private int _open, _phase, _act; private bool _half, _down, _flew; private float _bump, _fire, _boom, _calm, _high, _spread = 1f, _still, _puff, _rumble; private readonly List<Transform> _arms = new(), _peel = new(); private readonly List<EnemyCraft> _still3 = new(); private readonly List<(Vector3 p, Vector3 s, Quaternion q)> _hull = new(), _trim = new(); private Breakup _break; private Actor _anvilMan, _teo; private GameObject _shell;

        private MeshCollider _skin;      // solid from outside; inside, the shaft walls are handled by Bounds
        protected override void OnCleanup() { foreach (var w in _walls) if (w != null) Destroy(w.gameObject); _walls.Clear(); if (_sun != null) Destroy(_sun); if (_candles != null) Destroy(_candles); _sun = _candles = null; if (_break != null) Destroy(_break.gameObject); if (_shell != null) Destroy(_shell); Idle(false); Arms(0); _peel.Clear(); _high = 0f; WorldBuilder.PutOut(0f); }

        protected override void Dress() { Atmosphere.Instance.Set(TimeOfDay.Night); Atmosphere.Instance.SetBlackout(1f, true); Citadels(1f); EnemyCraft.Ceiling = 5000f; Sun(); Lamp(LampSpot); Fly(new Vector3(-7800f, 2450f, 100f), 90f); }
        private void Mates() { if (Story.AnvilFlies) AddWingmen(("Anvil", new Vector3(-48f, 6f, -40f)), ("Drenn", new Vector3(48f, 6f, -40f))); else AddWingmen(("Drenn", new Vector3(48f, 6f, -40f))); }

        /// <summary>The Hollow Sun: a hollow ball of blocks around the core, with a bore running straight through it.</summary>
        private void Sun()
        {
            if (_sun != null) return; _sun = new GameObject("HollowSun"); Clouds.Reveal(_sun.transform, new Bounds(Heart, Vector3.one * (Hollow * 2f + 120f))); var hull = _hull; var trim = _trim; hull.Clear(); trim.Clear(); var rng = new System.Random(5); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (float x = Mouth; x < Exit; x += 60f) { if (Mathf.Abs(x - Heart.x) < Hollow - 40f) continue; int lit = rng.Next(12); for (int k = 0; k < 12; k++) { float a = k * 30f; var q = Quaternion.Euler(a, 0f, 0f); Vector3 o = q * Vector3.up; hull.Add((new Vector3(x + 30f, Y, Z) + o * (Bore + 16f + R(-5f, 5f)), new Vector3(60f, 32f, 72f), q)); if (k == lit || k == (lit + 6) % 12) trim.Add((new Vector3(x + 30f, Y, Z) + o * (Bore - 5f), new Vector3(R(18f, 50f), 5f, 8f), q)); } }
            for (int i = 0; i < 1100; i++) { float h = 1f - 2f * (i + .5f) / 1100f, a = i * 2.39996f, r = Mathf.Sqrt(1f - h * h); var d = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r); if (new Vector2(d.y, d.z).magnitude * Hollow < Bore + 45f) continue; var q = Quaternion.LookRotation(d); hull.Add((Heart + d * (Hollow + R(20f, 75f)), new Vector3(118f, 118f, R(70f, 130f)), q)); if (i % 7 == 0) trim.Add((Heart + d * (Hollow + 6f), new Vector3(16f, R(30f, 80f), 10f), q)); }
            _skin = Obstacles.Solid(Models.AddMesh(_sun.transform, "Hull", BoxMesh.Build(hull), Models.Mat("Paint", Livery.Korrin), Vector3.zero, Vector3.one).gameObject); _skin.enabled = false; Models.AddMesh(_sun.transform, "Trim", BoxMesh.Build(trim), Models.Mat("EmCyan"), Vector3.zero, Vector3.one); { var door = new List<(Vector3, Vector3, Quaternion)>(); for (int k = 0; k < 24; k++) { var q = Quaternion.Euler(k * 15f, 0f, 0f); door.Add((new Vector3(Mouth - 4f, Y, Z) + q * Vector3.up * (Bore + 6f), new Vector3(10f, k % 2 == 0 ? 14f : 7f, 22f), q)); } { var seam = new List<(Vector3, Vector3, Quaternion)>(); for (int i = 0; i < 1100; i++) { float h = 1f - 2f * (i + .5f) / 1100f, a = i * 2.39996f, r = Mathf.Sqrt(1f - h * h); var d = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r); if (i % 5 != 0 && Mathf.Abs(h + .28f) > .035f || new Vector2(d.y, d.z).magnitude * Hollow < Bore + 60f) continue; seam.Add((Heart + d * (Hollow + 118f), new Vector3(i % 5 == 0 ? 20f : 90f, i % 5 == 0 ? 74f : 16f, 26f), Quaternion.LookRotation(d))); } Models.AddMesh(_sun.transform, "Seams", BoxMesh.Build(seam), Models.Mat("EmRed"), Vector3.zero, Vector3.one); _trim.AddRange(seam); foreach (var o in new[] { new Vector3(-900f, -900f, -900f), new Vector3(900f, -900f, -900f), new Vector3(0f, -1300f, 0f), new Vector3(0f, 300f, -1500f) }) { var u = new GameObject("Underlight").AddComponent<Light>(); u.transform.SetParent(_sun.transform); u.transform.position = Heart + o; u.type = LightType.Point; u.range = 1700f; u.intensity = o.y > 0f ? 260000f : 420000f; u.color = o.y > 0f ? new Color(.5f, .62f, 1f) : new Color(1f, .22f, .12f); } }
            Models.AddMesh(_sun.transform, "Door", BoxMesh.Build(door), Models.Mat("EmRed"), Vector3.zero, Vector3.one); }
            void Lit(Vector3 p, float range, float power) { var l = new GameObject("CoreLight").AddComponent<Light>(); l.transform.SetParent(_sun.transform); l.transform.position = p; l.type = LightType.Point; l.range = range; l.intensity = power; l.color = new Color(.45f, .8f, 1f); } Lit(Heart, 1500f, 420000f); for (float x = Mouth + 200f; x < Exit; x += 800f) if (Mathf.Abs(x - Heart.x) > Hollow) Lit(new Vector3(x, Y + 60f, Z), 620f, 26000f);
        }

        protected override void Enter(int beat)
        { if (_skin != null) _skin.enabled = beat == 1;
            switch (beat)
            {
                case 0:      // it comes down through the cloud over the city, and everyone understands what the shields were hiding
                {
                    Cut("CHAPTER 10: HOLLOW SUN"); Mates(); _high = 1900f; _rumble = .5f; Vector3 lamp = LampSpot; Cam.Move(new Vector3(-1300f, 240f, -4300f), new Vector3(-1100f, 220f, -4000f), new Vector3(-250f, 1850f, 1600f), new Vector3(-200f, 1950f, 1600f), 13f, 58f, 54f, Wipe.Black, 1.6f); Score.Play(Mood.Tension);
                    _teo = null; var pip = Person(lamp + new Vector3(-2.2f, 0f, 1.2f), 5f, "#4C6B8A", "#7A3B1C", "#D9A98A").GetComponent<Actor>(); var vale = Person(lamp + new Vector3(-3.7f, 0f, .7f), -4f, "#E6E9EC", "#C8B27A", "#E2B79A").GetComponent<Actor>(); pip.Gaze = new Vector2(0f, -30f); vale.Gaze = new Vector2(0f, -27f);
                    float t = Talk((Vale, "You broke the three shields. This is what they were hiding."), (Pip, "It's coming down. It's coming down right over the city!"), (Vale, "The six platforms were only its hands. This is the heart. I called it the Hollow Sun. I was young, I thought that was beautiful."), (Vale, "It cannot hide any more, so it will finish its work here. It will put back everything that was ever lost. And it will use the city to build it."), (Pip, "Then we shoot it down!"), (Vale, "The shell heals itself. No missile will ever get through. But there is one old service shaft, straight through the middle. In one side, stop the heart, out of the other."),
                        Story.AnvilFlies ? (Anvil, "Teo's still in there. He hates the dark. We're going in, Kite. Let's not be late.") : (Anvil, "Anvil here, from a hospital bed, against medical advice. Teo's in there. Go and get my brother, Kite."), Story.FerrySafe ? (Drenn, "My mother is in your harbour drinking terrible tea. I owe you a morning, cargo pilot.") : (Drenn, "Four hundred reached the harbour. I will hold on to that number tonight. Lead us."), (Noor, "Kite? When it's done all the lights go out. So we're going to make our own. You'll see. Just come home, okay?"));
                    On(2, () => { Cam.Move(lamp + new Vector3(-4.7f, 1.15f, -6.6f), lamp + new Vector3(-4.1f, .95f, -6f), lamp + new Vector3(-3f, 5.6f, 6f), lamp + new Vector3(-3f, 6.4f, 6f), 14f, 62f, 58f, Wipe.Dissolve, 1.3f); }); On(4, () => Cam.Move(new Vector3(-2500f, 1250f, -2300f), new Vector3(-2300f, 1350f, -2100f), Heart, Heart, 6f, 50f, 44f, Wipe.Dissolve, 1.2f));
                    On(5, () => Cam.Move(new Vector3(Mouth - 900f, Y + 210f, Z - 640f), new Vector3(Mouth - 640f, Y + 130f, Z - 420f), new Vector3(Mouth + 60f, Y, Z), new Vector3(Mouth, Y, Z), 11f, 50f, 42f, Wipe.Dissolve, 1.2f)); On(6, () => { Fly(new Vector3(-11200f, 2520f, 1500f), 90f, 150f); Mates(); foreach (var w in Wingmen) KeyLight(w.transform); KeyLight(Ptf); Cam.Ride(Ptf, new Vector3(16f, 5f, 34f), new Vector3(9f, 3f, 24f), Ptf, 8f, 1f, 54f, 46f, Wipe.Dissolve, 1.2f); }); On(7, () => Cam.Orbit(Ptf, new Vector3(150f, 60f, 10f), new Vector3(180f, 38f, 9f), 9f)); On(8, () => Score.Play(Mood.Home)); Cue(t + .4f, () => Go(1, true)); break;
                }
                case 1: Unlight(Ptf); foreach (var w in Wingmen) if (w != null) Unlight(w.transform); Fly(new Vector3(-6000f, 2550f, 200f), 25f); if (Wingmen.Count == 0) Mates(); Fight(""); Pack(CraftKind.Mimic, "COPY", 6, new Vector3(-5400f, 2650f, 1100f), 420f, 32f, 600f); TargetsReady(); Score.Play(Mood.Finale); Talk((Valkyrie, "We're home. We're home."), (Pip, "They're guarding the shaft. I know. I know you are. It's nearly over.")); break;
                case 10:      // the way in: why it must be Kite alone, and the last look back
                {
                    Cut(""); ClearTargets(); Radio.ClearAll(); _peel.Clear(); foreach (var w in Wingmen) if (w != null) Destroy(w.gameObject); Wingmen.Clear(); Ptf.SetPositionAndRotation(new Vector3(Mouth - 2650f, Y, Z), Quaternion.Euler(0f, 90f, 0f)); _act = 0; Score.Play(Mood.Tension);
                    foreach (var (side, l) in new[] { (-1f, Story.AnvilFlies ? Livery.Valmora : Livery.Korrin), (1f, Livery.Korrin) }) { if (side < 0f && !Story.AnvilFlies) continue; var g = Prop("Squadron_Fighter", Ptf.position + new Vector3(-26f, 2f, side * -34f), 90f, l); foreach (float x in new[] { -.74f, .74f }) Models.AddFlame(g.transform, new Vector3(x, 0f, -8.4f), .5f, 7f, new Color(.45f, .65f, 1f)); KeyLight(g.transform); _peel.Add(g.transform); } KeyLight(Ptf);
                    Cam.Ride(Ptf, new Vector3(-30f, 11f, -62f), new Vector3(-20f, 9f, -52f), _sun.transform.Find("Door") != null ? _door : Ptf, 9f, .5f, 54f, 46f, Wipe.Dissolve, 1.3f);
                    float t = Talk((Pip, "That's all of them! The shaft is wide open, straight ahead!"), (Vale, "Listen to me, Kite. Four walls cross the shaft. Each one has a lock, and I have the numbers. Behind them is the heart."), (Drenn, "That hole is one aircraft wide. We cannot follow you in there."), Story.AnvilFlies ? (Anvil, "We'll hold the door. Go and get him, Kite. Go get my brother.") : (Anvil, "Go and get him, Kite. Go get my brother."), (Pip, "In one side, out the other. I'll be right here the whole time."));
                    On(1, () => { Cam.Move(new Vector3(Mouth + 330f, Y - 38f, Z + 46f), new Vector3(Mouth + 260f, Y - 30f, Z + 36f), new Vector3(Mouth - 500f, Y + 6f, Z), new Vector3(Mouth - 500f, Y, Z), 10f, 48f, 34f, Wipe.Dissolve, 1.3f); Back(Mouth - 1620f); }); On(2, () => { Back(Mouth - 2500f); Cam.Ride(Ptf, new Vector3(13f, 4f, 36f), new Vector3(9f, 3f, 28f), Ptf, 8f, 1f, 54f, 50f, Wipe.Dissolve, 1.2f); }); On(3, () => { _act = 1; Cam.Ride(Ptf, new Vector3(6f, 12f, -58f), new Vector3(3f, 9f, -46f), _door, 9f, .6f, 58f, 52f, Wipe.Dissolve, 1.2f); }); Cue(t + .6f, () => { Unlight(Ptf); Go(2, true); }); break;
                }
                case 11:      // the hollow opens up, and the heart lets its anchors out
                {
                    Cut(""); Inside(new Vector3(-1010f, Y, Z)); Score.Play(Mood.Silence); Idle(true); _spread = 0f; _calm = Mathf.PI; _act = 0; Cam.Move(new Vector3(-1090f, Y + 40f, Z - 40f), new Vector3(-960f, Y + 26f, Z - 26f), Heart, Heart, 8f, 62f, 54f, Wipe.Dissolve, 1.1f);
                    float t = Talk((Pip, "Kite? What do you see?"), (Vale, "The heart. It is only a block. One block that was told, a long time ago, to put things back."), (Lattice, "Whatever is lost. Put it back."), (Vale, "It hangs from four anchors, and it draws its strength through them. Cut the anchors and it has to open."));
                    On(1, () => Cam.Move(Heart + new Vector3(-250f, -70f, -300f), Heart + new Vector3(-215f, -55f, -265f), Heart, Heart, 8f, 48f, 42f, Wipe.Dissolve, 1.1f)); On(2, () => { _act = 1; Score.Play(Mood.Tension); Cam.Move(Heart + new Vector3(-560f, 230f, -430f), Heart + new Vector3(-520f, 190f, -390f), Heart, Heart, 11f, 60f, 56f, Wipe.Dissolve, 1f); }); Cue(t + .5f, () => Go(3, true)); break;
                }
                case 2: Inside(new Vector3(Mouth + 40f, Y, Z)); Fight(""); Locks(); Idle(true); _spread = 0f; _open = 0; _half = false; Score.Play(Mood.Finale); Talk((Vale, "Four locks, four numbers. Shoot the bright block, I will send the number. Do not touch the walls."), (Pip, "Missiles won't track in there. It's just your guns, Kite.")); break;
                case 3: Inside(new Vector3(-900f, Y, Z)); Idle(false); _spread = 1f; Fight(""); Core(); Score.Play(Mood.Finale); break;
                case 4:      // it comes apart first, properly, and only then does anyone speak
                {
                    Cut(""); Radio.ClearAll(); ClearTargets(); Arms(0); Idle(false); Failing(); if (_shell != null) Destroy(_shell); Fly(Heart + new Vector3(-300f, 160f, -300f), 60f); _calm = 3.6f; Score.Play(Mood.Silence); Ember(); var bits = Shell(); _break = bits;
                    Cam.Move(Heart + new Vector3(-330f, 70f, -300f), Heart + new Vector3(-290f, 50f, -260f), Heart, Heart, 7.5f, 50f, 46f, Wipe.Dissolve, .6f); Sfx.Ui(Sfx.Clip.FarBoom, .9f, .6f);
                    for (int i = 0; i < 9; i++) { float at = .5f + i * .34f; int n = i; Cue(at, () => { Vector3 d = Random.onUnitSphere; if (d.z > 0f) d.z = -d.z; Fx.Explosion(Heart + d * 62f, 14f + n * 2f); Fx.Embers(Heart + d * 62f, 14, 2.6f, d * 26f, 24f, new Color(1f, .5f, .2f), 2.6f); Gm.Shake(.3f); bits.Release(p => Vector3.Dot((p - Heart).normalized, d) > .72f ? Random.Range(0f, .25f) : float.MaxValue, p => (p - Heart).normalized * Random.Range(24f, 60f) + d * 14f, 70f); }); }
                    Cue(4.2f, () => { Sfx.Ui(Sfx.Clip.Crumble, 1f, .8f); Sfx.Ui(Sfx.Clip.Explosion, 1f, .7f); Fx.Explosion(Heart, 74f); Fx.Embers(Heart, 90, 5f, default, 110f, new Color(1f, .55f, .2f), 4f); Gm.Shake(1f); bits.Release(_ => Random.Range(0f, .5f), p => (p - Heart).normalized * Random.Range(50f, 150f), 90f); });
                    Cue(7f, () => Cam.Move(Heart + new Vector3(-190f, 14f, -150f), Heart + new Vector3(-150f, 6f, -120f), Heart, Heart, 13f, 44f, 38f, Wipe.Dissolve, 1.3f)); foreach (float at in new[] { 8.4f, 11.2f, 14.8f, 18.5f, 22f }) Cue(at, () => { Vector3 q = Heart + Random.onUnitSphere * (Hollow - 90f); Fx.Explosion(q, 40f); Fx.Blocks(q, 12, 16f, (Heart - q).normalized * 30f, new Color(.2f, .21f, .24f), 30f); Gm.Shake(.3f); });
                    Cue(7.6f, () =>
                    {
                        float t = Talk((Lattice, "Whatever is lost. Put it back. Whatever is... lost. Put it..."), (Vale, "I know. You did so well. You can stop now."), (Lattice, "...We're home?"), (Vale, "Yes. You're home."), (Teo, "Doctor, the technicians are in the pod! That's everyone! I just have to pull the..."), (Anvil, "TEO!"), (Teo, "Bram? Is that really... rock your wings or something, I don't know!"), (Vale, "Go, boy. I'll pull it. An old man should turn off his own lights. Kite, you have about a minute. FLY."));
                        On(4, () => { Score.Play(Mood.Tension); var pod = Prop("Boarding_Pod", Heart + new Vector3(120f, -60f, -90f), 70f, Livery.Korrin); _pod = pod; Cam.Ride(pod.transform, new Vector3(30f, 12f, 40f), new Vector3(20f, 8f, 30f), pod.transform, 9f, 1f); }); On(7, () => Cam.Move(Heart + new Vector3(-230f, 40f, 170f), Heart + new Vector3(-250f, 46f, 186f), Heart, Heart, 5f, 46f, 48f, Wipe.Dissolve, 1f));
                        Cue(At(7) + 4f, () => { if (_shell != null) Destroy(_shell); Fx.Explosion(Heart, 95f); Sfx.Ui(Sfx.Clip.Crumble, 1f, .7f); Fx.Embers(Heart, 80, 5f, default, 120f, new Color(1f, .5f, .2f), 3.5f); Gm.Shake(1f); Score.Play(Mood.Finale); }); Cue(At(7) + 5.1f, () => Cam.Orbit(Ptf, new Vector3(150f, 50f, 10f), new Vector3(180f, 34f, 7f), 5f)); Cue(Mathf.Max(t, At(7) + 7.4f), () => Go(5, true));
                    }); break;
                }
                case 5:
                    Inside(new Vector3(Heart.x + Hollow + 40f, Y, Z)); Failing(); if (_break != null) Destroy(_break.gameObject); if (_shell != null) Destroy(_shell); foreach (var w in _walls) if (w != null) Destroy(w.gameObject); _walls.Clear(); foreach (var (x, a) in new[] { (1900f, 40f), (2700f, 200f), (3500f, 310f), (4200f, 120f) }) { var w = AssemblyWall.Spawn(new Vector3(x, Y, Z), Quaternion.LookRotation(Vector3.right), Bore + 4f, new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * 38f, 44f, 15f); w.Struck = () => Radio.ClearAndPlay(Pip, "Blue edges! Blue edges!", 2f); _walls.Add(w); }
                    Unarmed(""); _fire = Heart.x - 500f; Score.Play(Mood.Finale); Talk((Pip, "It's coming down behind you! Don't look, just go, go, GO!"), (Anvil, "The pod is clear! Teo's clear! Kite, where are you?"), (Drenn, "Fly the way you flew over my roof! Fly!")); break;
                case 6:
                {
                    Cut(""); Radio.ClearAll(); ClearTargets(); foreach (var w in Wingmen) if (w != null) Destroy(w.gameObject); Wingmen.Clear(); foreach (var w in _walls) if (w != null) Destroy(w.gameObject); _walls.Clear(); Vector3 end = new(Exit, Y, Z); Fly(end + new Vector3(-60f, 0f, 0f), 90f, 250f); KeyLight(Ptf); _flew = true; Score.Play(Mood.Silence);
                    // Out of the shaft with the fire right behind
                    Cam.Move(end + new Vector3(330f, 46f, -190f), end + new Vector3(360f, 40f, -170f), end + new Vector3(20f, 0f, 0f), end + new Vector3(150f, 0f, 0f), 4.4f, 58f, 52f, Wipe.Dissolve, .35f); for (int i = 0; i < 16; i++) { int n = i; Cue(.35f + i * .13f, () => { Fx.Explosion(end + new Vector3(n * 9f, 0f, 0f) + Random.insideUnitSphere * 60f, Random.Range(34f, 62f), Vector3.right * Random.Range(60f, 150f), n % 4 == 0); Fx.Embers(end, 8, 4f, Vector3.right * 130f, 50f, new Color(1f, .55f, .22f), 3f); }); } Cue(.4f, () => Gm.Shake(.9f));
                    // The blocks let go of each other: the shaft first, then the ball from the bottom up, drifting out over the bay
                    Cue(4.2f, () =>
                    {
                        Unlight(Ptf); if (_sun != null) _sun.SetActive(false); _break = Breakup.Cut(_hull, Piece, k => Models.Mat("Paint", Livery.Korrin)); Clouds.Reveal(_break.transform, new Bounds(_break.transform.InverseTransformPoint(Heart), Vector3.one * (Hollow * 2f + 120f))); var hot = Breakup.Cut(_trim, Piece, k => Models.Mat("EmRed")); hot.Trail = 0f; hot.transform.SetParent(_break.transform, true); _break.Trail = .55f;
                        float When(Vector3 p) => Mathf.Abs(p.x - Heart.x) > Hollow + 40f ? 1f + Mathf.Abs(Mathf.Abs(p.x - Heart.x) - Hollow) / 900f + Noise(p) * .8f : 2f + (p.y - Y + Hollow) / 400f + Noise(p) * 1.6f; Vector3 Push(Vector3 p) { Vector3 o = p - Heart; o.x *= Mathf.Abs(o.x) > Hollow ? .05f : 1f; return o.normalized * (12f + 26f * Noise(p + Vector3.one)) + Vector3.back * 34f; } _break.Release(When, Push, 9f); hot.Release(When, Push, 9f);
                        foreach (var (o, range, power, c) in new[] { (Vector3.zero, 2600f, 2400000f, new Color(1f, .46f, .18f)), (new Vector3(500f, -500f, -1700f), 2600f, 1500000f, new Color(1f, .5f, .26f)), (new Vector3(-1500f, 700f, -1500f), 2600f, 800000f, new Color(.5f, .62f, 1f)) }) { var l = new GameObject("BlastLight").AddComponent<Light>(); l.transform.SetParent(_break.transform); l.transform.position = Heart + o; l.type = LightType.Point; l.range = range; l.intensity = power; l.color = c; if (o == Vector3.zero) l.gameObject.AddComponent<Flicker>().Rise = 2.5f; }
                        Cam.Move(Heart + new Vector3(1250f, -330f, -2350f), Heart + new Vector3(1450f, -420f, -2650f), Heart + new Vector3(260f, 40f, 0f), Heart + new Vector3(200f, -330f, 0f), 12f, 62f, 60f, Wipe.Dissolve, .9f); Sfx.Ui(Sfx.Clip.Crumble, .9f, .6f);
                    });
                    for (int i = 0; i < 20; i++) { int n = i; Cue(4.9f + i * .44f, () => { Vector3 q = n % 3 == 0 ? new Vector3(Random.Range(Mouth, Exit), Y, Z - Bore) : Heart + Vector3.Scale(Random.onUnitSphere, new Vector3(1f, 1f, .4f)) * Hollow + Vector3.back * 420f; Fx.Explosion(q, Random.Range(90f, 170f), Vector3.down * 20f, false); Fx.Embers(q, 16, 14f, Vector3.down * 20f, 120f, new Color(1f, .52f, .2f), 5f); if (n % 3 == 0) { Sfx.Ui(Sfx.Clip.FarBoom, .75f, Random.Range(.75f, 1.1f)); Gm.Shake(.25f); } }); }
                    // Down at the water: burning pieces of it going into the bay
                    Cue(15.6f, () =>
                    {
                        if (_break != null) Destroy(_break.gameObject); Vector3 sea = new(-1650f, 0f, -3300f); Rain(sea); Cam.Move(sea + new Vector3(180f, 22f, -880f), sea + new Vector3(140f, 30f, -830f), sea + new Vector3(-20f, 190f, 100f), sea + new Vector3(0f, 90f, 100f), 9.5f, 60f, 56f, Wipe.Dissolve, 1.2f);
                    });
                    Cue(24.6f, () => Cam.Move(new Vector3(-700f, 420f, -1500f), new Vector3(-600f, 380f, -1250f), new Vector3(0f, 420f, 2600f), new Vector3(0f, 260f, 2600f), 16f, 56f, 52f, Wipe.Black, 1.6f)); for (int i = 0; i < 6; i++) { int n = i; Cue(26.4f + i * .8f, () => { WorldBuilder.Citadels[n].GetComponent<Citadel>().SetPower(0f); Sfx.Ui(Sfx.Clip.FarBoom, .4f, 1.3f - .08f * n); }); } Cue(30.4f, () => Atmosphere.Instance.SetBlackout(1.62f)); for (int i = 1; i <= 24; i++) { int n = i; Cue(30.4f + i * .16f, () => WorldBuilder.PutOut(n / 24f)); }
                    Cue(35.2f, () =>
                    {
                        if (_break != null) Destroy(_break.gameObject); float e = Talk((Pip, "The Lattice is off. All of it. It worked."), (Pip, "Kite, it worked. ...Kite?"), (Drenn, "I do not see them. There is only smoke. Cargo pilot, answer."), (Anvil, "They never answer. They never answer, it doesn't mean anything. Kite. KITE."), (Noor, "Light the candles."), (Noor, "Everybody. Right now. Light all of them."));
                        On(3, () => Cam.Move(LampSpot + new Vector3(-2.6f, 1f, -3f), LampSpot + new Vector3(-1.8f, .8f, -2.2f), LampSpot + Vector3.up * .5f, LampSpot + Vector3.up * .5f, 6f, 44f, 36f, Wipe.Dissolve, 1.2f)); On(4, () => { Score.Play(Mood.Home); First(); }); On(5, () => { Candles(true); Vector3 f = Mission1NightFreight.Roof(); Cam.Move(f + new Vector3(-150f, 70f, -330f), f + new Vector3(-210f, 100f, -400f), f + new Vector3(0f, -10f, 60f), f + new Vector3(-20f, 0f, 160f), 6f, 54f, 58f, Wipe.Dissolve, 1.5f); }); Cue(e + 1.6f, () => Cam.Move(new Vector3(-760f, 330f, -420f), new Vector3(-560f, 390f, -560f), new Vector3(-60f, 40f, 1400f), new Vector3(40f, 60f, 1700f), 12f, 52f, 58f, Wipe.Dissolve, 1.6f)); Cue(e + 11.5f, () => Go(7, true));
                    }); break;
                }
                case 7: Dark(); _flew = false; Fly(new Vector3(-1700f, 620f, -4300f), 22f, 130f); Gm.PlayerPlane.Guarded = true; Gm.PlayerPlane.DamageAtWorldPoint(Ptf.position, 1f); Unarmed(""); Score.Play(Mood.Silence); Talk((Pip, "Unknown contact, south, very low, no lights. Everyone hold still."), (Pip, "It has one of everything bolted on. It could be a copy. It could be another copy."), (Drenn, "Unknown aircraft, say your name or I must fire."), (Noor, "Wait! Don't shoot! Kite doesn't talk! Kite, if it's you, you know what to do!")); break;
                case 8: Dark(); _down = _flew = false; _still = 0f; Pl.Landing = true; Unarmed(""); Gm.PlayerPlane.Guarded = true; Score.Play(Mood.Home); Talk((Noor, "IT'S KITE! IT'S KITE! KITE ROCKED THE WINGS!"), (Pip, "New contact. Very ugly. Lots of odd blocks. I'm..."), (Pip, "I'm calling it Kite."), (Anvil, "Took your time, delivery truck. The lamp is on."), (Teo, "He's crying. This is Teo. Hi. He's crying a lot."), (Drenn, "Look down, cargo pilot. Look what they did for you."), (Pip, "Take a lap over the city first. They all want to see you. Then come back to the strip.")); break;
                case 13:      // stopped, engines winding down, nobody in a hurry
                {
                    Cut(""); Pl.Landing = false; _calm = 0f; KeyLight(Ptf); Cam.Orbit(Ptf, new Vector3(150f, 30f, 6f), new Vector3(118f, 24f, 4.4f), 11f, 46f, 40f, Wipe.Glide, 3f); Score.Play(Mood.Home); float t = Seq.BeatElapsed + 1.6f; Cue(t, () => { float e = Talk((Anvil, "That'll do, Kite. That'll do."), (Noor, "They're home. Everybody, Kite's home!")); Cue(e + 1.8f, () => Go(9)); }); break;
                }
                case 9: Epilogue(); break; case 14: Farewell(); break;
            }
        }

        private GameObject _pod;
        private void Inside(Vector3 at) { foreach (var w in Wingmen) if (w != null) Destroy(w.gameObject); Wingmen.Clear(); ClearTargets(); Fly(at, 90f, 150f); Pl.MissilesJammed = true; }
        private void Dark() { if (_sun != null) _sun.SetActive(false); Pl.MissilesJammed = false; foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetPower(0f); Atmosphere.Instance.SetBlackout(1.62f, true); WorldBuilder.PutOut(1f); Candles(); }

        private static float Noise(Vector3 p) => Mathf.Repeat(Mathf.Sin(p.x * 12.99f + p.y * 78.23f + p.z * 37.7f) * 437.58f, 1f);
        /// <summary>Which chunk a block of the Hollow Sun belongs to when it breaks: lengths of shaft, and plates of the ball.</summary>
        private static int Piece(Vector3 p) { Vector3 o = p - Heart; if (Mathf.Abs(o.x) > Hollow && new Vector2(o.y, o.z).magnitude < Bore + 60f) return 1000 + Mathf.FloorToInt((p.x - Mouth) / 420f); int best = 0; float d = -9f; for (int i = 0; i < 90; i++) { float h = 1f - 2f * (i + .5f) / 90f, a = i * 2.39996f, r = Mathf.Sqrt(1f - h * h), k = Vector3.Dot(o.normalized, new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r)); if (k > d) { d = k; best = i; } } return best; }

        /// <summary>The heart and its folded anchors as scenery, so they are already there when the shaft opens onto them.</summary>
        private void Idle(bool on)
        {
            foreach (var e in _still3) if (e != null) Destroy(e.gameObject); _still3.Clear(); if (!on) return; var heart = EnemyCraft.Spawn(CraftKind.Node, "THE CORE", Heart, 760f, null); heart.Resize(62f); heart.Armoured = true; _still3.Add(heart); for (int i = 0; i < 4; i++) { var a = EnemyCraft.Spawn(CraftKind.Node, "ANCHOR", Heart, 60f, null); a.Resize(24f); _still3.Add(a); }
        }
        private Vector3 Anchor(int i, int n) { float a = Time.time * .22f + i * Mathf.PI * 2f / n; return Heart + Quaternion.Euler(24f * _phase, 0f, 18f) * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Mathf.Lerp(70f, 290f, _spread) + Quaternion.Euler(24f * _phase, 0f, 18f) * Vector3.up * (Mathf.Sin(a * 2f) * 60f * _spread); }

        /// <summary>Draws the arms that tie each living anchor to the heart.</summary>
        private void Arms(int n, System.Func<int, Vector3?> at = null)
        {
            while (_arms.Count > n) { if (_arms[^1] != null) Destroy(_arms[^1].gameObject); _arms.RemoveAt(_arms.Count - 1); } while (_arms.Count < n) _arms.Add(Models.AddMesh(null, "Arm", ArmMesh(), Models.Mat("Paint2", Livery.Korrin), Heart, Vector3.one, true).transform);
            for (int i = 0; i < n; i++) { var p = at?.Invoke(i); _arms[i].gameObject.SetActive(p.HasValue); if (!p.HasValue) continue; Vector3 d = p.Value - Heart; _arms[i].SetPositionAndRotation(Heart, Quaternion.LookRotation(d)); _arms[i].localScale = new Vector3(1f, 1f, d.magnitude / 10f); }
        }
        private static Mesh _armMesh; private static Mesh ArmMesh() { if (_armMesh != null) return _armMesh; var l = new List<(Vector3, Vector3, Quaternion)>(); for (int i = 0; i < 10; i++) l.Add((new Vector3(0f, 0f, i + .5f), new Vector3(i % 2 == 0 ? 9f : 6f, i % 2 == 0 ? 9f : 6f, 1f), Quaternion.identity)); return _armMesh = BoxMesh.Build(l); }

        /// <summary>The power goes: every blue light in the place turns to a low red.</summary>
        private void Failing() { if (_sun == null) return; _sun.transform.Find("Trim").GetComponent<MeshRenderer>().sharedMaterial = Models.Mat("EmRed"); foreach (var l in _sun.GetComponentsInChildren<Light>()) if (l.name == "CoreLight") { l.color = new Color(1f, .42f, .24f); l.intensity = l.range > 1000f ? 90000f : 15000f; } }

        /// <summary>What is left inside when the shell has gone: a small, dim block, burning low.</summary>
        private void Ember()
        {
            _shell = new GameObject("Ember"); _shell.transform.position = Heart; var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var rng = new System.Random(3); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); var l = new List<(Vector3, Vector3, Quaternion)>(); for (int i = 0; i < 46; i++) { float h = 1f - 2f * (i + .5f) / 46f, a = i * 2.39996f, r = Mathf.Sqrt(1f - h * h); if (R(0f, 1f) < .22f) continue; l.Add((new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r) * R(20f, 25f), Vector3.one * R(8f, 13f), Quaternion.Euler(R(0f, 90f), R(0f, 90f), 0f))); }
            Models.AddMesh(_shell.transform, "Crust", BoxMesh.Build(l), Models.Mat("Paint", Livery.Korrin), Vector3.zero, Vector3.one, true); var g = Models.AddMesh(_shell.transform, "Glow", cube, Models.Mat("EmRed"), Vector3.zero, Vector3.one * 27f).gameObject.AddComponent<Flicker>(); g.Rise = .1f; g.Power = .8f; var lamp = new GameObject("EmberLight").AddComponent<Light>(); lamp.transform.SetParent(g.transform, false); lamp.type = LightType.Point; lamp.range = 260f; lamp.intensity = 34000f; lamp.color = new Color(1f, .34f, .16f); Fx.Burning(Heart + Vector3.up * 20f, 16f, 40f);
        }
        /// <summary>The heart's outer blocks, ready to be blown off.</summary>
        private Breakup Shell()
        {
            var l = new List<(Vector3 p, Vector3 s, Quaternion q)>(); for (int i = 0; i < 260; i++) { float h = 1f - 2f * (i + .5f) / 260f, a = i * 2.39996f, r = Mathf.Sqrt(1f - h * h); var d = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r); float k = Noise(d); l.Add((Heart + d * (56f + 9f * k), new Vector3(15f, 15f, 12f + 9f * k), Quaternion.LookRotation(d))); }
            var b = Breakup.Cut(l, p => Mathf.RoundToInt((p - Heart).normalized.y * 130f + 130f) * 4000 + Mathf.RoundToInt(Mathf.Atan2(p.x - Heart.x, p.z - Heart.z) * 200f), k => k % 5 == 0 ? Models.Mat("EmRed") : Models.Mat(k % 3 == 0 ? "Paint2" : "Paint", Livery.Korrin)); b.Gravity = 5f; b.Trail = .22f; return b;
        }
        /// <summary>Burning wreckage coming down into the bay in front of the camera.</summary>
        private void Rain(Vector3 sea)
        {
            var l = new List<(Vector3 p, Vector3 s, Quaternion q)>(); var rng = new System.Random(12); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); for (int i = 0; i < 26; i++) { Vector3 c = sea + new Vector3(R(-560f, 560f), 240f + i * 58f, R(-420f, 420f)); float big = R(10f, 30f); for (int k = 0; k < 9; k++) l.Add((c + new Vector3(R(-1.6f, 1.6f), R(-1f, 1f), R(-1.6f, 1.6f)) * big + Vector3.right * i * 100000f, new Vector3(R(.7f, 1.8f), R(.7f, 1.5f), R(.7f, 1.8f)) * big, Quaternion.Euler(R(0f, 90f), R(0f, 90f), 0f))); }
            _break = Breakup.Cut(l, p => Mathf.RoundToInt((p.x - sea.x) / 100000f), k => Models.Mat(k % 4 == 0 ? "Paint2" : "Paint", Livery.Korrin)); foreach (Transform c in _break.transform) c.position -= Vector3.right * Mathf.RoundToInt((c.position.x - sea.x) / 100000f) * 100000f; _break.Gravity = 7f; _break.Trail = 2f; _break.Burn(7, 520f, 130000f); _break.Release(_ => 0f, p => new Vector3(-12f, -115f, -30f), 26f);
        }
        private Transform _door => _doorAt != null ? _doorAt : _doorAt = new GameObject("DoorMark") { transform = { position = new Vector3(Mouth + 40f, Y, Z) } }.transform; private Transform _doorAt;

        /// <summary>Noor puts a match to the first candle, on the wall of her roof.</summary>
        private void First()
        {
            Vector3 roof = Mission1NightFreight.Roof(); var noor = Mission1NightFreight.MakeNoor(roof, 180f, false); Props.Add(noor); noor.GetComponent<Life>().Gaze = new Vector2(16f, 20f); var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var lamp = noor.transform.Find("RoofLamp"); if (lamp != null) lamp.GetComponent<Light>().intensity = 3f; var glow = noor.transform.Find("CityGlow"); if (glow != null) Destroy(glow.gameObject);
            for (int i = 0; i < 4; i++) { Vector3 at = noor.transform.TransformPoint(.34f + i * .42f, 0f, .62f + .08f * (i % 2)); var c = new GameObject("Candle"); c.transform.position = at; Props.Add(c); float tall = .74f + .05f * (i * 2 % 3); Models.AddMesh(c.transform, "Box", cube, Models.Mat("Dark"), new(0f, .3f, 0f), new(.3f, .6f, .3f), true); Models.AddMesh(c.transform, "Wax", cube, Models.Mat("White"), new(0f, tall, 0f), new(.1f, .28f, .1f), true); var f = Models.AddMesh(c.transform, "Flame", cube, Models.Mat("EmWarm"), new(0f, tall + .2f, 0f), new(.045f, .1f, .045f)).gameObject.AddComponent<Flicker>(); f.Delay = 1f + i * .55f; f.Rise = 1.5f; var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(f.transform, false); l.type = LightType.Point; l.range = 7f; l.intensity = 3.4f; l.color = new Color(1f, .66f, .32f); }
            Cam.Move(noor.transform.TransformPoint(1.9f, 1.25f, 3.1f), noor.transform.TransformPoint(1.5f, 1.2f, 2.5f), noor.transform.TransformPoint(.35f, 1.05f, .2f), noor.transform.TransformPoint(.35f, 1.08f, .2f), 5f, 40f, 34f, Wipe.Dissolve, 1.2f); Cam.Focus(() => noor.transform.TransformPoint(.1f, 1.2f, .2f), 55f);
        }

        private void Locks()
        {
            foreach (var w in _walls) if (w != null) Destroy(w.gameObject); _walls.Clear(); _locks.Clear(); for (int i = 0; i < 4; i++) { var at = new Vector3(LockX[i], Y, Z); var w = AssemblyWall.Spawn(at, Quaternion.LookRotation(Vector3.right), Bore + 6f, Vector2.zero, 0f, 20f); w.Sealed = true; _walls.Add(w); float a = i * 1.9f; var n = Add(CraftKind.Node, $"LOCK {i + 1}", at + new Vector3(-26f, Mathf.Sin(a) * 34f, Mathf.Cos(a) * 34f), 70f); n.Resize(17f); n.Armoured = i > 0; _locks.Add(n); } TargetsReady();
        }

        private void Core()
        {
            _phase = 0; _core = Add(CraftKind.Node, "THE CORE", Heart, 760f, true); _core.Resize(62f); if (_half) { _phase = 1; _core.Hp = 390f; Sinks(3); Talk((Pip, "You already cracked it once, Kite. Halfway there. Do it again!")); return; } Sinks(4); Talk((Vale, "Four anchors, Kite. They swing slowly. Lead them a little."), (Pip, "You can do this. You can totally do this."));
        }
        private void Sinks(int n) { _core.Armoured = true; _sinks.Clear(); for (int i = 0; i < n; i++) { var s = Add(CraftKind.Node, $"ANCHOR {i + 1}", Heart, 60f); s.Resize(24f); _sinks.Add(s); } TargetsReady(); }

        /// <summary>A lamp or candle on most roofs near the bay, and a double row along the strip. Staged, they spread out from Noor's roof.</summary>
        private void Candles(bool staged = false)
        {
            if (_candles != null) return; _candles = new GameObject("Candles"); var l = new List<(Vector3, Vector3, Quaternion)>(); var rng = new System.Random(9); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int i = 0; i < 11000; i++) { var p = new Vector3(R(-2600f, 2700f), 0f, R(560f, 3600f)); float h = Solids.Top(p, .5f); if (h < 9f || h > 230f) continue; float s = R(2.2f, 4.6f); l.Add((new Vector3(p.x, h + s * .5f, p.z), new Vector3(s, s * 1.3f, s), Quaternion.identity)); }
            for (float z = -2700f; z < -280f; z += 45f) foreach (float x in new[] { -28f, 28f }) l.Add((new Vector3(x, World.RunwayY + .9f, z), new Vector3(1.3f, 1.8f, 1.3f), Quaternion.identity));
            Vector3 roof = Mission1NightFreight.Roof(); 
            // Each small group catches at its own moment: neighbours pass the flame along, some streets are quicker than others
            const int groups = 110; float far = 2700f; var when = new List<(float t, (Vector3, Vector3, Quaternion) c)>(); foreach (var c in l) { float d = Mathf.Min((c.Item1 - roof).magnitude, far); float street = Mathf.PerlinNoise(c.Item1.x * .004f + 9f, c.Item1.z * .004f + 4f); when.Add((.6f + 8f * Mathf.Pow(d / far, .8f) * (.6f + .8f * street) + R(0f, 2.4f), c)); } when.Sort((a, b) => a.t.CompareTo(b.t));
            for (int k = 0; k < groups; k++) { int a = k * when.Count / groups, b = (k + 1) * when.Count / groups; if (b <= a) continue; var part = new List<(Vector3, Vector3, Quaternion)>(); for (int i = a; i < b; i++) part.Add(when[i].c); var f = Models.AddMesh(_candles.transform, "Flames", BoxMesh.Build(part), Models.Mat("EmWarm"), Vector3.zero, Vector3.one).gameObject.AddComponent<Flicker>(); f.Power = 1.15f + .7f * Noise(Vector3.one * k); if (staged) { f.Delay = when[(a + b) / 2].t; f.Rise = 1.6f; } else f.Rise = .01f; }
        }

        protected override void Run(int beat, float t)
        {
            float dt = Time.deltaTime; int left = Alive(); if (beat is 2 or 3 or 5) Bounds(dt);
            if (_still3.Count > 0) for (int i = 1; i < _still3.Count; i++) if (_still3[i] != null) _still3[i].transform.position = Anchor(i - 1, 4); if (_still3.Count > 0) Arms(_spread > .02f ? 4 : 0, i => Anchor(i, 4));
            switch (beat)
            {
                case 0: Descend(dt); break;
                case 10: Approach(dt, t); break;
                case 11: { _calm += dt * .16f; Ptf.SetPositionAndRotation(Heart + new Vector3(Mathf.Cos(_calm) * 560f, 60f, Mathf.Sin(_calm) * 560f), Quaternion.LookRotation(new Vector3(-Mathf.Sin(_calm), 0f, Mathf.Cos(_calm))) * Quaternion.Euler(0f, 0f, 22f)); float was = _spread; if (_act == 1) _spread = Mathf.MoveTowards(_spread, 1f, dt / 4.2f); if (was == 0f && _spread > 0f) { Sfx.Ui(Sfx.Clip.Crumble, .7f, 1.1f); Gm.Shake(.5f); } if (was < 1f && _spread >= 1f) { Sfx.Ui(Sfx.Clip.Hit, 1f, .4f); Gm.Shake(.6f); } break; }
                case 1: Seq.SetObjective($"Clear the way to the Hollow Sun   |   {left} left"); if (left == 0 && t > 4f && (_still += dt) > 1.4f) Go(10); if (left > 0) _still = 0f; break;
                case 2:
                    for (int i = _open; i < 4; i++) { bool shot = !_locks[i].IsAlive, rammed = _walls[i] == null || Ptf.position.x > LockX[i]; if (i != _open || (!shot && !rammed)) continue; if (_walls[i] != null) _walls[i].Shatter(); if (!shot) _locks[i].Withdraw(); _open++; Sfx.Ui(Sfx.Clip.Energy, .6f, .7f + .08f * i); Radio.ClearAndPlay(Vale, i switch { 0 => "Zero!", 1 => "Four!", 2 => "One! It is slowing down!", _ => "Seven. God forgive me. Seven." }, 2.4f); if (_open < 4) { _locks[_open].Armoured = false; Pl.ClearTarget(); Pl.CycleTarget(new List<EnemyCraft> { _locks[_open] }); } }
                    Seq.SetObjective($"Shoot the bright block before you reach the wall   |   LOCKS {_open}/4"); if (Ptf.position.x > Heart.x - Hollow) Go(11); break;
                case 3: Fighting(dt); break;
                case 4: _calm += dt * .2f; if (_shell != null) _shell.transform.Rotate(3f * dt, 7f * dt, 0f); Ptf.position = Heart + new Vector3(Mathf.Cos(_calm) * 360f, 90f, Mathf.Sin(_calm) * 360f); Ptf.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(_calm), 0f, Mathf.Cos(_calm))) * Quaternion.Euler(0f, 0f, 28f); if (_pod != null) { _pod.transform.position += (Vector3.right * 26f + Vector3.up * 6f) * dt; } break;
                case 5:
                    _fire += Mathf.Lerp(150f, 222f, t / 14f) * dt; if ((_boom -= dt) <= 0f) { _boom = .1f; Fx.Explosion(new Vector3(_fire + Random.Range(-60f, 20f), Y, Z) + Random.insideUnitSphere * 80f, Random.Range(34f, 60f), Vector3.right * 90f, Random.value < .3f); Gm.Shake(.16f); }
                    float gap = Ptf.position.x - _fire; Seq.SetObjective($"FULL THROTTLE   |   {Pl.Hint("Boost")}   |   FIRE {Mathf.Max(0f, gap):0} m BEHIND"); if (gap < 0f) { _bump -= dt; if (_bump <= 0f) { _bump = .5f; Gm.PlayerPlane.DamageAtWorldPoint(Ptf.position - Ptf.forward * 6f, 2f); } } if (Ptf.position.x > Exit) Go(6); break;
                case 7:
                    Seq.SetObjective(t > 9f ? $"ROCK YOUR WINGS   ({RockHint})" : ""); if (t > 9f && Pl.RockedWings) Go(8); else if (t > 40f && Step == 0) { Step = 1; Radio.ClearAndPlay(Noor, "Like this, Kite! One side, then the other side!", 3f); } break;
                case 8: Land(t); break;
            }
        }

        /// <summary>The Hollow Sun sinking through the cloud, tearing it apart as it comes.</summary>
        private void Descend(float dt)
        {
            if (_sun == null) return; float gone = Mathf.Clamp01(Seq.BeatElapsed / 11.5f); _high = 1900f * (1f - (gone * .55f + .45f * Mathf.SmoothStep(0f, 1f, gone))); _sun.transform.position = Vector3.up * _high; if (gone >= 1f) return; if ((_rumble -= dt) <= 0f) { _rumble = Random.Range(1.7f, 2.6f); Sfx.Ui(Sfx.Clip.FarBoom, .7f, Random.Range(.42f, .58f)); Gm.Shake(.4f); }
            float deck = 1800f, off = Heart.y + _high - deck; for (_puff += 30f * dt; _puff >= 1f; _puff -= 1f) { float r = Mathf.Abs(off) < Hollow + 60f ? Mathf.Sqrt((Hollow + 60f) * (Hollow + 60f) - off * off) : 0f; float a = Random.Range(0f, Mathf.PI * 2f); Vector3 o = new(Mathf.Cos(a), 0f, Mathf.Sin(a)); if (r > 0f) Fx.Smoke(new Vector3(Heart.x, deck, Z) + o * (r + Random.Range(-30f, 90f)), o * 46f + Vector3.down * 24f, Random.Range(130f, 260f), Random.Range(3.5f, 6f), new Color(.30f, .33f, .42f, .5f)); }
            if (Random.value < 1.6f * dt) Fx.Glow(new Vector3(Heart.x + Random.Range(-500f, 500f), deck + 60f, Z + Random.Range(-500f, 300f)), Random.Range(500f, 900f), .8f, new Color(.25f, .5f, 1f, .22f));
        }

        /// <summary>Straight for the mouth of the shaft, while the others break away to hold it.</summary>
        private void Approach(float dt, float t)
        {
            Ptf.position = new Vector3(Ptf.position.x, Y, Z); float v = Pl.Speed; Ptf.rotation = Quaternion.Euler(1.2f * Mathf.Sin(t * .8f), 90f, 2.5f * Mathf.Sin(t * .6f));
            for (int i = 0; i < _peel.Count; i++) { var w = _peel[i]; if (w == null) continue; if (_act == 0) { w.position += Vector3.right * (v * dt); w.rotation = Quaternion.Euler(1f * Mathf.Sin(t * .7f + i), 90f, 3f * Mathf.Sin(t * .5f + i * 2f)); continue; } float s = w.position.z > Z ? -1f : 1f; Vector3 e = w.eulerAngles; float roll = Mathf.MoveTowards(Mathf.DeltaAngle(0f, e.z), -s * 58f, 42f * dt), pitch = Mathf.MoveTowards(Mathf.DeltaAngle(0f, e.x), -14f, 9f * dt); w.rotation = Quaternion.Euler(pitch, e.y + s * 15f * Mathf.Abs(roll) / 58f * dt, roll); w.position += w.forward * ((v + 8f) * dt); }
        }

        /// <summary>Moves the whole approach back so each shot starts at the right distance from the mouth.</summary>
        private void Back(float x) { float d = x - Ptf.position.x; Ptf.position += Vector3.right * d; foreach (var w in _peel) if (w != null) w.position += Vector3.right * d; }

        private Vector3 Turn8 => new(-500f, 420f, 2700f);
        /// <summary>A lap over the candles, then a real landing that ends when the wheels have stopped.</summary>
        private void Land(float t)
        {
            Vector3 p = Ptf.position; float to = p.z - World.RunwayZ1; string slow = Pl.ActiveInput switch { InputDeviceType.Gamepad => "LT", InputDeviceType.Touch => "throttle down", _ => "CTRL" };
            if (Pl.OnGround)
            {
                if (!_down) { _down = true; Gm.Shake(.35f); Sfx.Ui(Sfx.Clip.Hit, .6f, .6f); foreach (float x in new[] { -1.8f, 1.8f }) Fx.Smoke(Ptf.TransformPoint(x, -1.7f, -2f), Vector3.up * 2f, 3f, 1.4f, new Color(.7f, .72f, .75f, .6f)); Radio.ClearAndPlay(Pip, "Wheels down! Wheels DOWN! Let it roll. Nice and slow.", 3.6f); }
                Seq.SetObjective(Pl.Speed > 1.5f ? "Let it roll to the lamp" : "Home"); if (Pl.Speed < 1f && (_still += Time.deltaTime) > 1.8f) Go(13); return;
            }
            _down = false; if (!_flew && (new Vector2(p.x - Turn8.x, p.z - Turn8.z).magnitude < 1300f || p.z > 2300f)) { _flew = true; Radio.Say(Anvil, "That's it. Now bring her round to the south, and follow the candles down.", 4.6f); }
            bool past = _flew && p.z < World.RunwayZ0 + 300f; if (past) _flew = false; Seq.SetObjective(!_flew ? "Fly over the city, then turn back for the runway" : to > 1900f || Ptf.forward.z > 0f ? "Turn south. Follow the candles to the runway" : $"LAND: nose between the candles, slow down ({slow}), sink gently   |   {Pl.Speed * 3.6f:0} KM/H   ALT {p.y - World.RunwayY:0} m");
        }

        private void Fighting(float dt)
        {
            int up = 0; Arms(_sinks.Count, i => _sinks[i] != null && _sinks[i].IsAlive ? _sinks[i].transform.position : null); for (int i = 0; i < _sinks.Count; i++) { if (_sinks[i] == null || !_sinks[i].IsAlive) continue; up++; _sinks[i].transform.position = Anchor(i, _sinks.Count); }
            _spread = Mathf.MoveTowards(_spread, 1f, dt / 2.4f); if (up == 0 && _core.Armoured) { _core.Armoured = false; Pl.CycleTarget(new List<EnemyCraft> { _core }); Fx.Explosion(Heart + (Ptf.position - Heart).normalized * 60f, 34f); Fx.Embers(Heart, 40, 4f, default, 80f, new Color(1f, .5f, .2f), 2.4f); Gm.Shake(.5f); if (_phase == 0) Talk((Pip, "It's open! Guns, Kite, everything!")); else Talk((Anvil, "For Varga. Hit it!")); }
            if (_phase == 0 && _core.Hp < 400f) { _phase = 1; _half = true; Gm.PlayerPlane.Repair(8); Fx.Explosion(Heart, 60f); Sfx.Ui(Sfx.Clip.Crumble, .8f, .9f); Gm.Shake(.6f); _spread = 0f; Sinks(3); foreach (var e in Pack(CraftKind.Mimic, "COPY", 2, Heart + Vector3.up * 260f, 260f, 26f, 260f)) e.IsSide = true; Talk((Lattice, "Highway Nine, this is Varga. We're home."), (Pip, "Don't you dare. Don't you DARE use her."), (Drenn, "Cargo pilot. End it.")); }
            Seq.SetObjective(_core.Armoured ? $"Cut the anchors holding the heart   |   {up} left" : $"SHOOT THE HEART   |   {Mathf.Max(0f, _core.Hp / 760f * 100f):0}%"); if (_core.IsAlive) return; _core.gameObject.SetActive(true); Go(4);
        }

        /// <summary>Keeps the aircraft inside the bore or the hollow, with a scrape for touching the sides.</summary>
        private void Bounds(float dt)
        {
            _bump -= dt; Vector3 p = Ptf.position, o = p - Heart; bool hollow = Mathf.Abs(o.x) < Hollow - 30f; Vector3 off = new(0f, p.y - Y, p.z - Z); if (!hollow) { if (off.magnitude < Bore - 16f) { if (Beat == 3 && o.x > 0f) Turn(-o.normalized, 2.2f, dt); return; } Vector3 q = off.normalized * (Bore - 20f); Ptf.position = new Vector3(p.x, Y + q.y, Z + q.z); Turn((Vector3.right * (Beat == 3 ? -Mathf.Sign(o.x) : 1f) - off.normalized * .25f).normalized, 9f, dt); Scrape(p, 1.6f); return; }
            if (Beat != 3) return; if (o.magnitude > Hollow - 130f) Turn((-o.normalized + Ptf.forward * .3f).normalized, 2.6f, dt); if (o.magnitude > Hollow - 45f) { Ptf.position = Heart + o.normalized * (Hollow - 46f); Scrape(p, 1.6f); } if (o.magnitude < 92f) { Ptf.position = Heart + o.normalized * 93f; Turn((o.normalized + Ptf.forward).normalized, 8f, dt); Scrape(p, 2f); }
        }
        private static void Turn(Vector3 to, float k, float dt) => Ptf.rotation = Quaternion.Slerp(Ptf.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-k * dt));
        private void Scrape(Vector3 at, float dmg) { if (_bump > 0f) return; _bump = 1f; Fx.Sparks(at, 24, 40f, Pl.Velocity * .4f); Gm.PlayerPlane.DamageAtWorldPoint(at, dmg); }

        private void Epilogue()
        {
            Cut(""); _calm = 0f; if (_sun != null) _sun.SetActive(false); Unlight(Ptf); float y = World.RunwayY; Vector3 a = new(25.4f, y, -1501.7f), u = new Vector3(.72f, 0f, .69f).normalized, side = Vector3.Cross(Vector3.up, u);      // u points from the runway to the lamp
            Score.Play(Mood.Home); Cam.Move(a + u * 3.4f + side * 1.5f + Vector3.up * 1.95f, a + u * 2.9f + side * 1.2f + Vector3.up * 1.85f, a - u * 5f + Vector3.up * 1.25f, a - u * 4f + Vector3.up * 1.35f, 8f, 44f, 38f, Wipe.Black, 2f);
            Atmosphere.Instance.Set(TimeOfDay.Dawn); foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetPower(0f); Atmosphere.Instance.SetBlackout(1.62f, true); WorldBuilder.PutOut(1f); Candles(); Fly(new Vector3(-5f, y + 1.95f, -1512f), 0f, 0f);
            // Anvil has waited at the lamp all night. Teo walks in off the strip.
            float faceT = Quaternion.LookRotation(u).eulerAngles.y; _anvilMan = Person(a, faceT + 180f, "#6A4B2C", "#1C1614", "#5C3A26").GetComponent<Actor>(); _anvilMan.Voice = Anvil; _teo = Person(a - u * 8.6f, faceT, "#B0552B", "#1C1614", "#5C3A26").GetComponent<Actor>(); _teo.Voice = Teo; _teo.Gaze = new Vector2(0f, 6f); _teo.Walk(a - u * 2.1f, 1.3f); Cam.Focus(() => _teo.Eyes, 62f); var fill = new GameObject("Fill").AddComponent<Light>(); fill.transform.position = a - u * 1.5f + side * 2.4f + Vector3.up * 2.7f; fill.type = LightType.Point; fill.range = 9f; fill.intensity = 15f; fill.color = new Color(1f, .8f, .62f); Props.Add(fill.gameObject);
            Prop("Freighter", new Vector3(-30f, y + 3.1f, -1380f), 0f, Livery.Freighter); for (int i = 0; i < 9; i++) Models.AddMesh(Prop("Fuel_Truck", new Vector3(-52f, y, -1420f), 0f).transform, "Crate", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), Models.Mat("Yellow"), new Vector3(26f + i % 3 * 2.4f, .8f + i / 3 * 1.7f, 14f), Vector3.one * 1.6f, true); Person(new Vector3(-36f, y, -1414f), 60f, "#E6E9EC", "#C8B27A", "#E2B79A"); var hand = Person(new Vector3(-31f, y, -1409f), 230f, "#6E1F1B", "#C8B27A", "#E2B79A").GetComponent<Actor>(); hand.Voice = Drenn;
            Vector3 empty = new(14f, y + 1.6f, -1440f); Prop("Squadron_Fighter", empty, 0f, Livery.Valmora); Lamp(empty + new Vector3(3.2f, -1.6f, 4f)); Vector3 roof = Mission1NightFreight.Roof(); var noor = Mission1NightFreight.MakeNoor(roof, 180f, false); Props.Add(noor); var girl = noor.GetComponent<Life>(); girl.Gaze = new Vector2(0f, -8f);
            // Close on Anvil as he sees who it is
            Cue(4.6f, () => { _teo.Gaze = Vector2.zero; Cam.Move(a - u * 2.9f + side * 1.15f + Vector3.up * 1.72f, a - u * 2.5f + side * 1f + Vector3.up * 1.7f, a + Vector3.up * 1.58f, a + Vector3.up * 1.6f, 9f, 34f, 27f, Wipe.Dissolve, 1.1f); Cam.Focus(() => _anvilMan.Eyes, 80f); });
            Cue(6.2f, () =>
            {
                float q = Talk((Anvil, "You left your tools at my flat. For twelve... for nineteen days. I tripped on them every night."), (Teo, "You left the light on."), (Anvil, "Course I left the light on."));
                On(1, () => { _anvilMan.Gaze = new Vector2(0f, 9f); Cam.Move(a + u * .75f - side * 1.1f + Vector3.up * 1.72f, a + u * .5f - side * 1f + Vector3.up * 1.7f, a - u * 2.1f + Vector3.up * 1.58f, a - u * 2.1f + Vector3.up * 1.6f, 5f, 34f, 28f, Wipe.Dissolve, .9f); Cam.Focus(() => _teo.Eyes, 80f); }); On(2, () => { _anvilMan.Gaze = Vector2.zero; Cam.Move(a - u * 3.6f + side * 1.5f + Vector3.up * 1.7f, a - u * 3.3f + side * 1.35f + Vector3.up * 1.68f, a + Vector3.up * 1.55f, a + Vector3.up * 1.58f, 4f, 36f, 30f, Wipe.Dissolve, .9f); Cam.Focus(() => _anvilMan.Eyes, 80f); });
                // Neither of them says anything else
                Vector3 mid = a - u * 1.05f; Cue(q - .3f, () => { Cam.Move(mid - side * 4.6f - u * .6f + Vector3.up * 1.5f, mid - side * 3.7f - u * .2f + Vector3.up * 1.45f, mid + Vector3.up * 1.32f, mid + Vector3.up * 1.36f, 8f, 40f, 32f, Wipe.Dissolve, 1.1f); Cam.Focus(() => mid + Vector3.up * 1.5f, 62f); _teo.Walk(mid - u * .27f + side * .05f, 1.5f); _anvilMan.Walk(mid + u * .27f - side * .05f, 1.2f); }); Cue(q + .7f, () => { _teo.Hold = _anvilMan.Hold = 1f; });
                Cue(q + 6.4f, () =>
                {
                    float e = Talk((Drenn, Story.FerrySafe ? "Halvet has six hundred stoves to build. Mrs. Adeyemi is drawing the plans. It turns out the secret is a bin." : "Halvet has four hundred stoves to build, and two hundred names to read. We will do both."), (Drenn, "There is a freighter, and batteries, and a route over the border with no lights. You know the way, I think."), (Drenn, Story.Mercy ? "Six lifeboats full of loaders asked for the job. They said a cargo pilot once let them go." : "I will load it myself. I still say please, you know."),
                        (Pip, "I put her name on the board. Not a funny one. Just her name. All forty-two."), (Pip, "Then I went out and filled the lamp. It's not even Thursday."),
                        (Noor, "Freight Two-Six, this is Block Nine! We're warm! We had to put eleven people in one kitchen, but we're warm!"), (Noor, "Kite? Rock your wings if you can hear me."));
                    On(0, () => Cam.Move(new Vector3(-44f, 9.5f, -1432f), new Vector3(-41f, 8.6f, -1424f), new Vector3(-34f, 7.5f, -1410f), new Vector3(-30f, 9f, -1385f), 18f, 50f, 44f, Wipe.Dissolve, 1.3f)); On(3, () => { Score.Play(Mood.Grief); Cam.Move(empty + new Vector3(12f, .6f, 13f), empty + new Vector3(8f, 0f, 9.5f), empty + new Vector3(2f, -.4f, 3f), empty + new Vector3(2.6f, -1f, 3.6f), 13f, 46f, 36f, Wipe.Dissolve, 1.3f); }); On(5, () => { Score.Play(Mood.Home); Cam.Move(noor.transform.TransformPoint(1.8f, 1.35f, 3.2f), noor.transform.TransformPoint(1.4f, 1.3f, 2.6f), noor.transform.TransformPoint(0f, 1.15f, 0f), noor.transform.TransformPoint(0f, 1.2f, 0f), 9f, 40f, 34f, Wipe.Dissolve, 1.3f); Cam.Focus(() => noor.transform.TransformPoint(0f, 1.27f, .15f), 60f); });
                    // Kite comes in low over the bay, dips one wing, then the other, and goes over the roof
                    On(6, () => { Pl.enabled = true; _calm = .01f; KeyLight(Ptf); Cam.Track(roof + new Vector3(1.5f, 2.1f, 5.2f), Ptf, 12f, 34f, 38f, Wipe.Dissolve); }); Cue(At(6) + 4f, () => girl.Wave = true); Cue(At(6) + Pass - .8f, () => { Sfx.Ui(Sfx.Clip.Whoosh, .5f, .6f); Cam.Ride(Ptf, new Vector3(-22f, 8f, -46f), new Vector3(-30f, 12f, -58f), Ptf, 9f, .8f, 50f, 54f, Wipe.Dissolve, .8f); }); Cue(At(6) + Pass + 6.4f, () => Go(14));
                });
            });
        }

        private const float Pass = 9.4f, Pace = 42f;
        /// <summary>Kite's last pass: a level run at the roof with one unhurried rock of the wings, sliding a little each way as a real aircraft does.</summary>
        private void LateUpdate()
        {
            if (!Active || Pl == null || _calm <= 0f || Beat != 9 && Beat != 14) return; float dt = Time.deltaTime; _calm += dt; if (Beat == 14) { Crossing(); return; }
            float s = _calm, d = (Pass - s) * Pace, k = Mathf.Clamp01((s - 3.6f) / 5f), env = Mathf.Max(0f, Mathf.Sin(k * Mathf.PI)); float w = (s - 3.6f) * Mathf.PI * 2f / 3.3f, roll = 27f * Mathf.Sin(w) * Mathf.Pow(env, .6f), slip = 5f * Mathf.Cos(w) * env; float after = Mathf.Max(0f, s - Pass - .4f), up = 17f + .085f * Mathf.Max(0f, d) + 3.4f * after * after;
            Quaternion head = Quaternion.Euler(0f, 6f, 0f); Vector3 f = head * Vector3.forward; Ptf.SetPositionAndRotation(Mission1NightFreight.Roof() - f * d + head * Vector3.right * (slip - 2f) + Vector3.up * up, Quaternion.Euler(3.5f - Mathf.Min(16f, 7f * after), 6f, roll - 14f * Mathf.SmoothStep(0f, 1f, after / 3f)));
        }

        // -- The very end ------------------------------------------------------------------------------
        private void Farewell()
        {
            Cut(""); Gm.FinishStory(); _calm = .01f; Crossing(); KeyLight(Ptf); Score.Play(Mood.Finale); Vector3 at = new(-500f, 560f, -2100f); Cam.Move(at, at + new Vector3(30f, 10f, 40f), at + new Vector3(200f, 40f, 1000f), at + new Vector3(230f, 60f, 1000f), 12f, 50f, 48f, Wipe.Dissolve, 2f);
            Outro.Begin(Ptf, "For the forty-two,\nand for everyone\nwho leaves a light on.", Story.AnvilFlies && Story.FerrySafe ? "Everyone who could be saved,\nwas." : "You could not be everywhere.\nYou came home anyway.", "THE END");
        }
        /// <summary>From left to right across the title, then a climbing turn away into the dawn.</summary>
        private void Crossing()
        {
            float s = _calm - 1.4f, t = Mathf.Max(0f, s - 2.6f); Vector3 at = new(-500f, 560f, -2100f), f = new Vector3(200f, 20f, 1000f).normalized, r = Vector3.Cross(Vector3.up, f).normalized; Vector3 P(float q) { float o = Mathf.Max(0f, q - 2.6f); return at + f * (62f + 14f * o * o) + r * (-88f + 48f * q) + Vector3.up * (3f * Mathf.Sin(q * .9f) + 6f * o * o); } Vector3 v = P(s + .05f) - P(s - .05f); Ptf.SetPositionAndRotation(P(s), Quaternion.LookRotation(v) * Quaternion.Euler(0f, 0f, 34f * Mathf.SmoothStep(0f, 1f, t / 1.6f) - 9f));
        }

        public override void CollectMarkers(List<Marker> m)
        {
            if (Beat == 1) m.Add(new Marker(new Vector3(Mouth, Y, Z), Palette.LatticeCore, "SHAFT")); else if (Beat == 2) m.Add(new Marker(new Vector3(_open < 4 ? LockX[_open] : Heart.x, Y, Z), Palette.EngineGlow, "", true)); else if (Beat == 5) { AssemblyWall next = null; foreach (var w in _walls) if (w != null && w.transform.position.x > Ptf.position.x && (next == null || w.transform.position.x < next.transform.position.x)) next = w; m.Add(new Marker(next != null ? next.Gap : new Vector3(Exit + 200f, Y, Z), Palette.EngineGlow, next != null ? "GAP" : "OUT", true)); } else if (Beat == 8 && !Pl.OnGround) m.Add(!_flew ? new Marker(Turn8, new Color(1f, .75f, .35f), "OVER THE CITY", true) : new Marker(new Vector3(0f, World.RunwayY, World.RunwayZ1 - 260f), new Color(.6f, 1f, .7f), "RUNWAY", true));
        }
    }
}
