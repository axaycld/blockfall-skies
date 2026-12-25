using System.Collections.Generic;
using UnityEngine;
using static BlockfallSkies.SpeakerId;

namespace BlockfallSkies
{
    /// <summary>Chapter 10: into the core, out again, and home to a city with no lights except the ones people lit by hand.</summary>
    public class Mission10HollowSun : StoryMission
    {
        private const float Y = 2600f, Z = 1600f, Mouth = -5000f, Exit = 4800f, Hollow = 820f, Bore = 112f; private static readonly Vector3 Heart = new(-200f, Y, Z); private static readonly float[] LockX = { -4050f, -3250f, -2450f, -1650f };
        private readonly List<AssemblyWall> _walls = new(); private readonly List<EnemyCraft> _locks = new(), _sinks = new(); private EnemyCraft _core; private GameObject _sun, _candles; private int _open, _phase; private bool _half; private float _bump, _fire, _boom, _calm;

        protected override void OnCleanup() { foreach (var w in _walls) if (w != null) Destroy(w.gameObject); _walls.Clear(); if (_sun != null) Destroy(_sun); if (_candles != null) Destroy(_candles); _sun = _candles = null; }

        protected override void Dress() { Atmosphere.Instance.Set(TimeOfDay.Night); Atmosphere.Instance.SetBlackout(1f, true); Citadels(1f); EnemyCraft.Ceiling = 5000f; Sun(); Lamp(LampSpot); Fly(new Vector3(-7800f, 2450f, 100f), 90f); }
        private void Mates() { if (Story.AnvilFlies) AddWingmen(("Anvil", new Vector3(-48f, 6f, -40f)), ("Drenn", new Vector3(48f, 6f, -40f))); else AddWingmen(("Drenn", new Vector3(48f, 6f, -40f))); }

        /// <summary>The Hollow Sun: a hollow ball of blocks around the core, with a bore running straight through it.</summary>
        private void Sun()
        {
            if (_sun != null) return; _sun = new GameObject("HollowSun"); var hull = new List<(Vector3, Vector3, Quaternion)>(); var trim = new List<(Vector3, Vector3, Quaternion)>(); var rng = new System.Random(5); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (float x = Mouth; x < Exit; x += 60f) { if (Mathf.Abs(x - Heart.x) < Hollow - 40f) continue; int lit = rng.Next(12); for (int k = 0; k < 12; k++) { float a = k * 30f; var q = Quaternion.Euler(a, 0f, 0f); Vector3 o = q * Vector3.up; hull.Add((new Vector3(x + 30f, Y, Z) + o * (Bore + 16f + R(-5f, 5f)), new Vector3(60f, 32f, 72f), q)); if (k == lit || k == (lit + 6) % 12) trim.Add((new Vector3(x + 30f, Y, Z) + o * (Bore - 5f), new Vector3(R(18f, 50f), 5f, 8f), q)); } }
            for (int i = 0; i < 1100; i++) { float h = 1f - 2f * (i + .5f) / 1100f, a = i * 2.39996f, r = Mathf.Sqrt(1f - h * h); var d = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r); if (new Vector2(d.y, d.z).magnitude * Hollow < Bore + 45f) continue; var q = Quaternion.LookRotation(d); hull.Add((Heart + d * (Hollow + R(20f, 75f)), new Vector3(118f, 118f, R(70f, 130f)), q)); if (i % 7 == 0) trim.Add((Heart + d * (Hollow + 6f), new Vector3(16f, R(30f, 80f), 10f), q)); }
            Models.AddMesh(_sun.transform, "Hull", BoxMesh.Build(hull), Models.Mat("Paint", Livery.Korrin), Vector3.zero, Vector3.one); Models.AddMesh(_sun.transform, "Trim", BoxMesh.Build(trim), Models.Mat("EmCyan"), Vector3.zero, Vector3.one);
            void Lit(Vector3 p, float range, float power) { var l = new GameObject("CoreLight").AddComponent<Light>(); l.transform.SetParent(_sun.transform); l.transform.position = p; l.type = LightType.Point; l.range = range; l.intensity = power; l.color = new Color(.45f, .8f, 1f); } Lit(Heart, 1500f, 420000f); for (float x = Mouth + 200f; x < Exit; x += 800f) if (Mathf.Abs(x - Heart.x) > Hollow) Lit(new Vector3(x, Y + 60f, Z), 620f, 26000f);
        }

        protected override void Enter(int beat)
        {
            switch (beat)
            {
                case 0:
                {
                    Cut("CHAPTER 10: HOLLOW SUN"); Mates(); Cam.Orbit(_sun.transform, new Vector3(0f, 1f, 0f), new Vector3(0f, 1f, 0f), 1f); Cam.Move(new Vector3(-7600f, 2300f, -1700f), new Vector3(-7000f, 2700f, -1200f), Heart, Heart, 11f, 46f, 38f, Wipe.Black, 1.4f); Score.Play(Mood.Tension);
                    float t = Talk((Vale, "There it is. I called it the Hollow Sun, because I was young and I thought that was beautiful."), (Pip, "This is Highway Nine. I'm, um. I'm the tower now. I filled the lamp. It's Thursday."), Story.AnvilFlies ? (Anvil, "On your left, Kite. Teo's in there. He hates the dark. Let's not be late.") : (Anvil, "Anvil here, from a hospital bed, against medical advice. Go and get my brother, Kite."), Story.FerrySafe ? (Drenn, "My mother is in your harbour drinking terrible tea. I owe you a morning, cargo pilot.") : (Drenn, "Four hundred reached the harbour. I will hold on to that number tonight. Lead us."), (Noor, "Kite? When it's done all the lights go out. So we're going to make our own. You'll see. Just come home, okay?"));
                    On(1, () => Cam.Orbit(Ptf, new Vector3(150f, 60f, 10f), new Vector3(195f, 38f, 9f), 8f)); On(2, () => Cam.Ride(Ptf, new Vector3(16f, 5f, 34f), new Vector3(9f, 3f, 24f), Ptf, 8f, 1f)); On(4, () => { Score.Play(Mood.Home); Cam.Move(new Vector3(-6400f, 2500f, Z + 260f), new Vector3(-5900f, 2580f, Z + 60f), new Vector3(-5000f, Y, Z), Heart, 9f, 52f, 44f); }); Cue(t, () => Go(1, true)); break;
                }
                case 1: Fly(new Vector3(-6000f, 2550f, 200f), 25f); if (Wingmen.Count == 0) Mates(); Fight(""); Pack(CraftKind.Mimic, "COPY", 6, new Vector3(-5400f, 2650f, 1100f), 420f, 32f, 600f); TargetsReady(); Score.Play(Mood.Finale); Talk((Valkyrie, "We're home. We're home."), (Pip, "I know. I know you are. It's nearly over.")); break;
                case 2: Inside(new Vector3(Mouth + 40f, Y, Z)); Fight(""); Locks(); _open = 0; _half = false; Score.Play(Mood.Finale); Talk((Vale, "Four locks, four numbers. Shoot the bright block, I will send the number. Do not touch the walls."), (Pip, "Missiles won't track in there. It's just your guns, Kite.")); break;
                case 3: Inside(new Vector3(-900f, Y, Z)); Fight(""); Core(); Score.Play(Mood.Finale); break;
                case 4:
                {
                    Cut("ZERO FOUR, ONE SEVEN"); ClearTargets(); Fly(Heart + new Vector3(-300f, 160f, -300f), 60f); _core = Add(CraftKind.Node, "THE CORE", Heart, 760f, true); _core.Resize(62f); Score.Play(Mood.Silence); Cam.Move(Heart + new Vector3(-420f, 60f, -340f), Heart + new Vector3(-190f, 20f, -150f), Heart, Heart, 12f, 50f, 44f); _calm = 0f;
                    for (int i = 0; i < 7; i++) Cue(i * 1.7f, () => { Fx.Energy(Heart + Random.onUnitSphere * 95f, 15f); Gm.Shake(.25f); });
                    float t = Talk((Lattice, "Whatever is lost. Put it back. Whatever is lost. Put it back."), (Vale, "I know. You did so well. You can stop now."), (Lattice, "...We're home?"), (Vale, "Yes. You're home."), (Teo, "Doctor, the technicians are in the pod! That's everyone! I just have to pull the..."), (Anvil, "TEO!"), (Teo, "Bram? Is that really... rock your wings or something, I don't know!"), (Vale, "Go, boy. I'll pull it. An old man should turn off his own lights. Kite, you have about a minute. FLY."));
                    On(4, () => { Score.Play(Mood.Tension); var pod = Prop("Boarding_Pod", Heart + new Vector3(120f, -60f, -90f), 70f, Livery.Korrin); _pod = pod; Cam.Ride(pod.transform, new Vector3(30f, 12f, 40f), new Vector3(20f, 8f, 30f), pod.transform, 9f, 1f); }); On(7, () => Cam.Move(Heart + new Vector3(-230f, 40f, 170f), Heart + new Vector3(-270f, 50f, 200f), Heart, Heart, 4f, 46f, 48f)); Cue(At(7) + 3f, () => { _core.Withdraw(); Fx.Energy(Heart, 120f); Gm.Shake(.5f); Score.Play(Mood.Finale); Cam.Orbit(Ptf, new Vector3(150f, 50f, 10f), new Vector3(180f, 34f, 7f), 7f); }); Cue(t, () => Go(5, true)); break;
                }
                case 5:
                    Inside(new Vector3(Heart.x + Hollow + 40f, Y, Z)); foreach (var w in _walls) if (w != null) Destroy(w.gameObject); _walls.Clear(); foreach (var (x, a) in new[] { (1900f, 40f), (2700f, 200f), (3500f, 310f), (4200f, 120f) }) { var w = AssemblyWall.Spawn(new Vector3(x, Y, Z), Quaternion.LookRotation(Vector3.right), Bore + 4f, new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * 38f, 44f, 15f); w.Struck = () => Radio.ClearAndPlay(Pip, "Blue edges! Blue edges!", 2f); _walls.Add(w); }
                    Unarmed(""); _fire = Heart.x - 500f; Score.Play(Mood.Finale); Talk((Pip, "It's coming down behind you! Don't look, just go, go, GO!"), (Anvil, "The pod is clear! Teo's clear! Kite, where are you?"), (Drenn, "Fly the way you flew over my roof! Fly!")); break;
                case 6:
                {
                    Cut(""); ClearTargets(); foreach (var w in Wingmen) if (w != null) Destroy(w.gameObject); Wingmen.Clear(); Fly(new Vector3(Exit + 500f, Y - 60f, Z), 100f, 250f); Cam.Move(new Vector3(6800f, 2500f, -1500f), new Vector3(7000f, 2700f, -1700f), new Vector3(1800f, Y, Z), new Vector3(1500f, Y, Z), 12f, 52f, 60f, Wipe.Dissolve, .5f); Score.Play(Mood.Silence);
                    for (int i = 0; i < 30; i++) { float x = Mathf.Lerp(Heart.x, Exit, i / 29f); Cue(.2f + i * .11f, () => Fx.Explosion(new Vector3(x, Y, Z) + Random.insideUnitSphere * 160f, Random.Range(90f, 190f), default, x > 3000f)); } Cue(3.2f, () => { Fx.Energy(Heart, 320f); Fx.Glow(Heart, 7000f, 2.4f, new Color(.8f, .95f, 1f, 1f)); Gm.Shake(1f); if (_sun != null) _sun.SetActive(false); });
                    for (int i = 0; i < 6; i++) { int n = i; Cue(8f + i * .9f, () => { WorldBuilder.Citadels[n].GetComponent<Citadel>().SetPower(0f); Sfx.Ui(Sfx.Clip.Click, .7f, .4f); }); } Cue(7f, () => Cam.Move(new Vector3(-700f, 420f, -1500f), new Vector3(-600f, 380f, -1250f), new Vector3(0f, 420f, 2600f), new Vector3(0f, 260f, 2600f), 16f, 56f, 52f, Wipe.Black, 1.6f)); Cue(12.5f, () => Atmosphere.Instance.SetBlackout(1.62f));
                    Cue(17f, () => { float e = Talk((Pip, "The Lattice is off. All of it. It worked."), (Pip, "Kite, it worked. ...Kite?"), (Drenn, "I do not see them. There is only smoke. Cargo pilot, answer."), (Anvil, "They never answer. They never answer, it doesn't mean anything. Kite. KITE."), (Noor, "Light the candles."), (Noor, "Everybody. Right now. Light all of them.")); On(3, () => Cam.Move(LampSpot + new Vector3(-2.6f, 1f, -3f), LampSpot + new Vector3(-1.8f, .8f, -2.2f), LampSpot + Vector3.up * .5f, LampSpot + Vector3.up * .5f, 6f, 44f, 36f)); On(4, () => { Score.Play(Mood.Home); Candles(true); Cam.Move(new Vector3(-500f, 210f, 350f), new Vector3(-200f, 260f, 500f), new Vector3(-200f, 30f, 1300f), new Vector3(100f, 60f, 1900f), 12f, 50f, 56f, Wipe.Dissolve, 1.4f); }); Cue(e + 5.5f, () => Go(7, true)); }); break;
                }
                case 7: Dark(); Fly(new Vector3(-1700f, 620f, -4300f), 22f, 130f); Gm.PlayerPlane.Guarded = true; Gm.PlayerPlane.DamageAtWorldPoint(Ptf.position, 1f); Unarmed(""); Score.Play(Mood.Silence); Talk((Pip, "Unknown contact, south, very low, no lights. Everyone hold still."), (Pip, "It has one of everything bolted on. It could be a copy. It could be another copy."), (Drenn, "Unknown aircraft, say your name or I must fire."), (Noor, "Wait! Don't shoot! Kite doesn't talk! Kite, if it's you, you know what to do!")); break;
                case 8: Dark(); Unarmed(""); Gm.PlayerPlane.Guarded = true; Score.Play(Mood.Home); Talk((Noor, "IT'S KITE! IT'S KITE! KITE ROCKED THE WINGS!"), (Pip, "New contact. Very ugly. Lots of odd blocks. I'm..."), (Pip, "I'm calling it Kite."), (Anvil, "Took your time, delivery truck. The lamp is on."), (Teo, "He's crying. This is Teo. Hi. He's crying a lot."), (Drenn, "Look down, cargo pilot. Look what they did for you.")); break;
                case 9: Epilogue(); break;
            }
        }

        private GameObject _pod;
        private void Inside(Vector3 at) { foreach (var w in Wingmen) if (w != null) Destroy(w.gameObject); Wingmen.Clear(); ClearTargets(); Fly(at, 90f, 150f); Pl.MissilesJammed = true; }
        private void Dark() { if (_sun != null) _sun.SetActive(false); Pl.MissilesJammed = false; foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetPower(0f); Atmosphere.Instance.SetBlackout(1.62f, true); Candles(); }

        private void Locks()
        {
            foreach (var w in _walls) if (w != null) Destroy(w.gameObject); _walls.Clear(); _locks.Clear(); for (int i = 0; i < 4; i++) { var at = new Vector3(LockX[i], Y, Z); var w = AssemblyWall.Spawn(at, Quaternion.LookRotation(Vector3.right), Bore + 6f, Vector2.zero, 0f, 20f); w.Sealed = true; _walls.Add(w); float a = i * 1.9f; var n = Add(CraftKind.Node, $"LOCK {i + 1}", at + new Vector3(-26f, Mathf.Sin(a) * 34f, Mathf.Cos(a) * 34f), 70f); n.Resize(17f); n.Armoured = i > 0; _locks.Add(n); } TargetsReady();
        }

        private void Core()
        {
            _phase = 0; _core = Add(CraftKind.Node, "THE CORE", Heart, 760f, true); _core.Resize(62f); if (_half) { _phase = 1; _core.Hp = 390f; Sinks(3); Talk((Pip, "You already cracked it once, Kite. Halfway there. Do it again!")); return; } Sinks(4); Talk((Vale, "That is it. That is all it ever was. Break the cooling blocks and it has to open."), (Lattice, "Whatever is lost. Put it back."));
        }
        private void Sinks(int n) { _core.Armoured = true; _sinks.Clear(); for (int i = 0; i < n; i++) { var s = Add(CraftKind.Node, $"COOLING BLOCK {i + 1}", Heart, 60f); s.Resize(24f); _sinks.Add(s); } TargetsReady(); }

        /// <summary>A lamp or candle on most roofs near the bay, and a double row along the strip. Staged, they spread out from Noor's roof.</summary>
        private void Candles(bool staged = false)
        {
            if (_candles != null) return; _candles = new GameObject("Candles"); var l = new List<(Vector3, Vector3, Quaternion)>(); var rng = new System.Random(9); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int i = 0; i < 11000; i++) { var p = new Vector3(R(-2600f, 2700f), 0f, R(560f, 3600f)); float h = Solids.Top(p, .5f); if (h < 9f || h > 230f) continue; float s = R(2.2f, 4.6f); l.Add((new Vector3(p.x, h + s * .5f, p.z), new Vector3(s, s * 1.3f, s), Quaternion.identity)); }
            for (float z = -2700f; z < -280f; z += 45f) foreach (float x in new[] { -28f, 28f }) l.Add((new Vector3(x, World.RunwayY + .9f, z), new Vector3(1.3f, 1.8f, 1.3f), Quaternion.identity));
            Vector3 roof = Mission1NightFreight.Roof(); l.Sort((a, b) => (a.Item1 - roof).sqrMagnitude.CompareTo((b.Item1 - roof).sqrMagnitude)); int from = 0;
            for (int k = 1; k <= 8; k++) { int to = Mathf.RoundToInt(l.Count * k * k / 64f); if (to <= from) continue; var g = Models.AddMesh(_candles.transform, "Flames", BoxMesh.Build(l.GetRange(from, to - from)), Models.Mat("EmWarm"), Vector3.zero, Vector3.one).gameObject; from = to; if (!staged) continue; g.SetActive(false); Cue(Seq.BeatElapsed + .5f + k * .7f, () => { if (g != null) g.SetActive(true); }); }
        }

        protected override void Run(int beat, float t)
        {
            float dt = Time.deltaTime; int left = Alive(); if (beat is 2 or 3 or 5) Bounds(dt);
            switch (beat)
            {
                case 1: Seq.SetObjective($"Clear the way to the Hollow Sun   |   {left} left"); if (left == 0) Go(2, true); break;
                case 2:
                    for (int i = _open; i < 4; i++) { bool shot = !_locks[i].IsAlive, rammed = _walls[i] == null || Ptf.position.x > LockX[i]; if (i != _open || (!shot && !rammed)) continue; if (_walls[i] != null) _walls[i].Shatter(); if (!shot) _locks[i].Withdraw(); _open++; Sfx.Ui(Sfx.Clip.Kill, .7f, .6f + .15f * i); Radio.ClearAndPlay(Vale, i switch { 0 => "Zero!", 1 => "Four!", 2 => "One! It is slowing down!", _ => "Seven. God forgive me. Seven." }, 2.4f); if (_open < 4) { _locks[_open].Armoured = false; Pl.ClearTarget(); Pl.CycleTarget(new List<EnemyCraft> { _locks[_open] }); } }
                    Seq.SetObjective($"Shoot the bright block before you reach the wall   |   LOCKS {_open}/4"); if (Ptf.position.x > Heart.x - Hollow) Go(3, true); break;
                case 3: Fighting(dt); break;
                case 4: _calm += dt * .32f; Ptf.position = Heart + new Vector3(Mathf.Cos(_calm) * 360f, 90f, Mathf.Sin(_calm) * 360f); Ptf.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(_calm), 0f, Mathf.Cos(_calm))) * Quaternion.Euler(0f, 0f, 28f); if (_pod != null) { _pod.transform.position += (Vector3.right * 26f + Vector3.up * 6f) * dt; } break;
                case 5:
                    _fire += Mathf.Lerp(150f, 222f, t / 14f) * dt; if ((_boom -= dt) <= 0f) { _boom = .1f; Fx.Explosion(new Vector3(_fire + Random.Range(-60f, 20f), Y, Z) + Random.insideUnitSphere * 80f, Random.Range(34f, 60f), Vector3.right * 90f, Random.value < .3f); Gm.Shake(.16f); }
                    float gap = Ptf.position.x - _fire; Seq.SetObjective($"FULL THROTTLE   |   {Pl.Hint("Boost")}   |   FIRE {Mathf.Max(0f, gap):0} m BEHIND"); if (gap < 0f) { _bump -= dt; if (_bump <= 0f) { _bump = .5f; Gm.PlayerPlane.DamageAtWorldPoint(Ptf.position - Ptf.forward * 6f, 2f); } } if (Ptf.position.x > Exit) Go(6); break;
                case 7:
                    Seq.SetObjective(t > 9f ? $"ROCK YOUR WINGS   ({RockHint})" : ""); if (t > 9f && Pl.RockedWings) Go(8); else if (t > 40f && Step == 0) { Step = 1; Radio.ClearAndPlay(Noor, "Like this, Kite! One side, then the other side!", 3f); } break;
                case 8: { Vector3 d = LampSpot - Ptf.position; float dist = new Vector2(d.x, d.z).magnitude; Seq.SetObjective($"Go home   |   {dist / 1000f:0.0} km"); if (t > 20f && dist < 700f) Go(9); break; }
            }
        }

        private void Fighting(float dt)
        {
            float w = Time.time * .22f; int up = 0; for (int i = 0; i < _sinks.Count; i++) { if (_sinks[i] == null || !_sinks[i].IsAlive) continue; up++; float a = w + i * Mathf.PI * 2f / _sinks.Count; _sinks[i].transform.position = Heart + Quaternion.Euler(24f * _phase, 0f, 18f) * new Vector3(Mathf.Cos(a) * 290f, Mathf.Sin(a * 2f) * 60f, Mathf.Sin(a) * 290f); }
            if (up == 0 && _core.Armoured) { _core.Armoured = false; Pl.CycleTarget(new List<EnemyCraft> { _core }); Fx.Energy(Heart, 70f); if (_phase == 0) Talk((Pip, "It's open! Guns, Kite, everything!")); else Talk((Anvil, "For Varga. Hit it!")); }
            if (_phase == 0 && _core.Hp < 400f) { _phase = 1; _half = true; Gm.PlayerPlane.Repair(8); Fx.Energy(Heart, 90f); Gm.Shake(.6f); Sinks(3); foreach (var e in Pack(CraftKind.Mimic, "COPY", 2, Heart + Vector3.up * 260f, 260f, 26f, 260f)) e.IsSide = true; Talk((Lattice, "Highway Nine, this is Varga. We're home."), (Pip, "Don't you dare. Don't you DARE use her."), (Drenn, "Cargo pilot. End it.")); }
            Seq.SetObjective(_core.Armoured ? $"Break the cooling blocks   |   {up} left" : $"SHOOT THE CORE   |   {Mathf.Max(0f, _core.Hp / 760f * 100f):0}%"); if (_core.IsAlive) return; _core.gameObject.SetActive(true); Go(4);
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
            Cut(""); _calm = 0f; Atmosphere.Instance.Set(TimeOfDay.Dawn); foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetPower(0f); Atmosphere.Instance.SetBlackout(1.62f, true); Candles(); float y = World.RunwayY; Fly(new Vector3(-5f, y + 1.95f, -1512f), 0f, 0f); Score.Play(Mood.Home); Vector3 b = new(26.5f, y, -1501.4f);
            Person(b, 90f, "#6A4B2C", "#1C1614", "#5C3A26"); Person(b + new Vector3(.95f, 0f, 0f), 270f, "#B0552B", "#1C1614", "#5C3A26"); Person(b + new Vector3(-4f, 0f, 2f), 130f, "#4C6B8A", "#7A3B1C", "#D9A98A"); Prop("Freighter", new Vector3(-30f, y + 3.1f, -1380f), 0f, Livery.Freighter); for (int i = 0; i < 9; i++) Models.AddMesh(Prop("Fuel_Truck", new Vector3(-52f, y, -1420f), 0f).transform, "Crate", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), Models.Mat("Yellow"), new Vector3(26f + i % 3 * 2.4f, .8f + i / 3 * 1.7f, 14f), Vector3.one * 1.6f, true); Person(new Vector3(-36f, y, -1414f), 60f, "#E6E9EC", "#C8B27A", "#E2B79A");
            Vector3 empty = new(14f, y + 1.6f, -1440f); Prop("Squadron_Fighter", empty, 0f, Livery.Valmora); Lamp(empty + new Vector3(3.2f, -1.6f, 4f)); Vector3 roof = Mission1NightFreight.Roof(); Person(roof, 180f, "#D9A32B", "#1C1614", "#8A5A3C", true);
            Cam.Move(b + new Vector3(4.6f, 1.4f, 6.6f), b + new Vector3(2.9f, 1.1f, 4.6f), b + new Vector3(.55f, 1.15f, 0f), b + new Vector3(.5f, 1.2f, 0f), 15f, 46f, 40f, Wipe.Black, 2f); float t = 2.4f; Cue(t, () =>
            {
                float e = Talk((Anvil, "You left your tools at my flat. For twelve... for nineteen days. I tripped on them every night."), (Teo, "You left the light on."), (Anvil, "Course I left the light on."),
                    (Drenn, Story.FerrySafe ? "Halvet has six hundred stoves to build. Mrs. Adeyemi is drawing the plans. It turns out the secret is a bin." : "Halvet has four hundred stoves to build, and two hundred names to read. We will do both."), (Drenn, "There is a freighter, and batteries, and a route over the border with no lights. You know the way, I think."), (Drenn, Story.Mercy ? "Six lifeboats full of loaders asked for the job. They said a cargo pilot once let them go." : "I will load it myself. I still say please, you know."),
                    (Pip, "I put her name on the board. Not a funny one. Just her name. All forty-two."), (Pip, "Then I went out and filled the lamp. It's not even Thursday."),
                    (Noor, "Freight Two-Six, this is Block Nine! We're warm! We had to put eleven people in one kitchen, but we're warm!"), (Noor, "Kite? Rock your wings if you can hear me."));
                On(3, () => Cam.Move(new Vector3(-44f, 9.5f, -1432f), new Vector3(-41f, 8.6f, -1424f), new Vector3(-34f, 7.5f, -1410f), new Vector3(-30f, 9f, -1385f), 18f, 50f, 44f, Wipe.Dissolve, 1.3f)); On(6, () => { Score.Play(Mood.Grief); Cam.Move(empty + new Vector3(12f, .6f, 13f), empty + new Vector3(8f, 0f, 9.5f), empty + new Vector3(2f, -.4f, 3f), empty + new Vector3(2.6f, -1f, 3.6f), 13f, 46f, 36f, Wipe.Dissolve, 1.3f); }); On(8, () => { Score.Play(Mood.Home); Cam.Move(roof + new Vector3(3.6f, 2.2f, 8f), roof + new Vector3(2.4f, 1.6f, 6f), roof + new Vector3(-1f, 3f, -20f), roof + new Vector3(-3f, 6f, -40f), 16f, 46f, 42f, Wipe.Dissolve, 1.3f); });
                Cue(At(9) + .6f, () => { Pl.enabled = true; _calm = .01f; }); Cue(e + 6.5f, () => Complete($"BLOCKFALL SKIES\nFor the forty-two, and for everyone who leaves a light on.\n{(Story.AnvilFlies && Story.FerrySafe ? "Everyone who could be saved, was." : "You could not be everywhere. You came home anyway.")}"));
            });
        }

        private void LateUpdate() { if (Active && Beat == 9 && _calm > 0f && Pl != null) { _calm += Time.deltaTime; float s = Mathf.Min(_calm, 9.4f), d = 45f + 380f * Mathf.Exp(-.55f * s) + 14f * (9.4f - s); Ptf.SetPositionAndRotation(Mission1NightFreight.Roof() + new Vector3(2.4f - .185f * d, 1.6f + .2f * d, 6f - d), Quaternion.Euler(8f, 10.5f, 34f * Mathf.Sin(Mathf.Max(0f, _calm - 4.6f) * 3f))); } }

        public override void CollectMarkers(List<Marker> m)
        {
            if (Beat == 1) m.Add(new Marker(new Vector3(Mouth, Y, Z), Palette.LatticeCore, "HOLLOW SUN")); else if (Beat == 2) m.Add(new Marker(new Vector3(_open < 4 ? LockX[_open] : Heart.x, Y, Z), Palette.EngineGlow, "", true)); else if (Beat == 5) { AssemblyWall next = null; foreach (var w in _walls) if (w != null && w.transform.position.x > Ptf.position.x && (next == null || w.transform.position.x < next.transform.position.x)) next = w; m.Add(new Marker(next != null ? next.Gap : new Vector3(Exit + 200f, Y, Z), Palette.EngineGlow, next != null ? "GAP" : "OUT", true)); } else if (Beat == 8) m.Add(new Marker(LampSpot + Vector3.up * 30f, new Color(1f, .75f, .35f), "THE LAMP", true));
        }
    }
}
