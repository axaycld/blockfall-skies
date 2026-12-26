using System.Collections.Generic;
using UnityEngine;
using static BlockfallSkies.SpeakerId;

namespace BlockfallSkies
{
    /// <summary>Chapter 7: the lost squadron comes home. It is not the squadron.</summary>
    public class Mission7FriendlyVoices : StoryMission
    {
        // The forty-one: these turn on the player at once, six hide among the harbour patrol, the rest go for the tug
        private const int Wing = 41, Turned = 19, Hunting = 8; private readonly List<EnemyCraft> _leaving = new();
        private const int Waves = 3; private static readonly Vector3 Gather = new(500f, 640f, -1700f), Plant = new(1500f, 170f, 700f), Splash = new(900f, 0f, -300f), Quay = new(1300f, 0f, 420f);
        private readonly List<EnemyCraft> _wing = new(); private int _wave, _hits, _wrong, _home; private float _next, _boatHp, _tick, _waveAt; private int _told; private readonly Dictionary<EnemyCraft, float> _seen = new(); private GameObject _boat;

        protected override void Dress() { Atmosphere.Instance.Set(TimeOfDay.Night); Atmosphere.Instance.SetBlackout(1f, true); Citadels(1f); _wing.Clear(); Fly(new Vector3(900f, 480f, 900f), 190f); AddWingmen(("Anvil", new Vector3(-48f, 6f, -40f))); }

        protected override void Enter(int beat)
        {
            switch (beat)
            {
                case 0:
                {
                    Cut("CHAPTER 7: FRIENDLY VOICES"); Formation(); Cam.Move(new Vector3(1250f, 60f, 1150f), new Vector3(1050f, 110f, 950f), Gather, Gather + Vector3.up * 60f, 9f, 46f, 36f, Wipe.Black, 1.2f); Score.Play(Mood.Home);
                    float t = Talk((Pip, "Commander, contacts from the south. A lot of contacts. They are squawking Valmoran codes."), (Valkyrie, "Highway Nine, this is Valkyrie Lead. We're home."), (Varga, "...Say again. Valkyrie Lead, say again."), (Valkyrie, "Highway Nine, this is Valkyrie Lead. We're home."), (Varga, "Forty-one. It is all forty-one of them. Turn on every light we have. Turn on everything!"), (Pip, "Is she crying? Commander, are you crying?"), (Varga, "Kite, Anvil, go up and bring them in. Please."));
                    On(1, () => Cam.Ride(_wing[0].transform, new Vector3(60f, 14f, 90f), new Vector3(24f, 8f, 60f), _wing[2].transform, 8f, .6f, 50f, 42f)); On(4, () => Cam.Move(new Vector3(60f, 12f, -1560f), new Vector3(40f, 9f, -1530f), new Vector3(27f, 7f, -1500f), new Vector3(10f, 40f, -1400f), 7f)); On(5, () => Cam.Orbit(Ptf, new Vector3(150f, 36f, 6f), new Vector3(200f, 26f, 7f), 6f)); Cue(t, () => Go(1, true)); break;
                }
                case 1: Fly(new Vector3(850f, 560f, 2500f), 185f); Formation(); Unarmed("Fly out to meet Valkyrie Wing"); Score.Play(Mood.Home); Talk((Anvil, "Forty-one stubborn idiots. First round is on me. Every round is on me."), (Pip, "Valkyrie Lead, welcome home! Rock your wings so the harbour can see you!"), (Valkyrie, "Highway Nine, this is Valkyrie Lead. We're home.")); break;
                case 2: { if (_wing.Count == 0 || _wing[0] == null) Formation(); Fight(""); Turn(); Talk((Pip, "They're shooting! Why are they shooting?!"), (Pip, "Nineteen of them are turning on you! The rest are breaking away south!"), (Valkyrie, "We're home. We're home. We're home."), (Anvil, "There is nobody in the cockpit. Kite, I looked right in. There is nobody in there."), (Varga, "It ate them. It ate my pilots, and it kept their voices.")); break; }
                case 3: ClearTargets(); _wave = _hits = _wrong = _home = _told = 0; _seen.Clear(); _next = 11f; Fight(""); Talk((Pip, "More coming for the generator ship! But some of these are real. The harbour patrol is up there too!"), (Noor, "Kite! The bad ones don't rock their wings! I'm watching from the roof! The real ones wobble when they see you!"), (Varga, "Look first, Kite. Put your nose on each one and watch the wings. You have time.")); break;
                case 4:
                {
                    Cut("ONE MORE VOICE"); ClearTargets(); var a = Mate("Anvil"); if (a != null) Destroy(a.gameObject); var jet = Prop("Squadron_Fighter", Ahead(130f, -30f, 5f), Ptf.eulerAngles.y, Livery.Valmora); var fake = Prop("Squadron_Fighter", Ahead(-170f, -30f, 22f), Ptf.eulerAngles.y, Livery.Valmora); _jet = jet; _fake = fake; KeyLight(jet.transform); KeyLight(fake.transform); Score.Play(Mood.Silence); Cam.Ride(jet.transform, new Vector3(-14f, 4f, 28f), new Vector3(-7f, 3f, 18f), jet.transform, 10f, 1f, 50f, 42f);
                    float t = Talk((Teo, "Bram? Bram, it's me. It's Teo. It's dark in here."), (Anvil, "...Teo?"), (Teo, "It's dark in here. Did you leave the light on?"), (Pip, "Anvil, that is not him! He is not rocking his wings! ANVIL!"), (Anvil, "Teo, I'm right here. I'm turning around. I left it on, I left it on every ni"));
                    On(3, () => Cam.Ride(jet.transform, new Vector3(-6f, 3.5f, 18f), new Vector3(-16f, 7f, 48f), jet.transform, 9.5f, 1f, 46f, 44f)); Cue(t - .4f, () => { Fx.Explosion(jet.transform.position, 24f, Pl.Velocity); Fx.Blocks(jet.transform.position, 60, .7f, Pl.Velocity * .7f, new Color(.5f, .53f, .56f), 34f); Gm.Shake(.9f); Radio.ClearAll(); _down = true; }); Cue(t + 1.1f, () => { Chute(); Cam.Move(Splash + new Vector3(60f, 70f, -70f), Splash + new Vector3(26f, 9f, -34f), Splash + Vector3.up * 80f, Splash + Vector3.up * 7f, 9f, 46f, 38f); });
                    Cue(t + 4.4f, () => { float e = Talk((Pip, "Anvil. Anvil, answer me. Bram. Please."), (Pip, "...Parachute! There's a parachute! He's in the water!"), (Varga, "Harbour tug Marigold is going out for him. Kite, nothing touches that boat.")); Cue(e, () => Go(5, true)); }); break;
                }
                case 5: ClearTargets(); if (Mate("Anvil") != null) Destroy(Mate("Anvil").gameObject); _boatHp = 100f; _tick = 0f; Fly(new Vector3(500f, 420f, -1300f), 30f); _boat = Prop("Container_Ship", Quay, 215f, Livery.Civil, .22f); Lamp(Splash + new Vector3(0f, .4f, 0f)); Fight(""); Score.Play(Mood.Battle); Hunters(); Talk((Valkyrie, "We're home. We're home."), (Pip, "They are turning on the tug!"), (Noor, "I can see the little light on his jacket. It's blinking. He's still blinking, Kite.")); break;
                case 6:
                {
                    Cut("THE NAME BOARD"); ClearTargets(); Vector3 b = new(300f, World.RunwayY, -900f); Person(b, 180f, "#4C6B8A", "#7A3B1C", "#D9A98A"); Person(b + new Vector3(2.6f, 0f, -.6f), 205f, "#39424E", "#B9B4AA", "#C49A7C", true); Cam.Move(b + new Vector3(-5f, 2.4f, -7f), b + new Vector3(-2.4f, 1.9f, -4.6f), b + new Vector3(.8f, 1.4f, 0f), b + new Vector3(1.4f, 1.4f, 0f), 16f, 46f, 36f, Wipe.Black, 1.6f); Score.Play(Mood.Grief);
                    float t = 2f; Cue(t, () =>
                    {
                        float e = Talk((Pip, "He's got four broken ribs and he's asking for soup. He's okay. He's okay."), (Pip, "I wiped the board. Gerald, Barnaby, all of them. I gave them funny names so they wouldn't be people."), (Varga, "Someone in Korrin warned me, two hours before. They said: move your pilots, or they burn on the ground. So I signed. I sent forty-one people south to keep them safe."), (Varga, "I sent them right underneath a platform. It took them all before midnight. I have carried the list ever since."), (Noor, "Kite? It has everybody's voice. But it doesn't have yours, because you never talk. So that's how I'll know."), (Noor, "If you rock your wings, it's you."));
                        Vector3 v = b + new Vector3(2.6f, 0f, -.6f); On(2, () => Cam.Move(v + new Vector3(-1.6f, 1.75f, -3.6f), v + new Vector3(-.9f, 1.65f, -2.2f), v + Vector3.up * 1.4f, v + Vector3.up * 1.5f, 17f, 40f, 32f, Wipe.Dissolve, 1.3f));
                        On(4, () => { Score.Play(Mood.Home); Vector3 r = Mission1NightFreight.Roof(); Props.Add(Figure.Spawn(r, 180f, "#D9A32B", "#1C1614", "#8A5A3C", true)); Cam.Move(r + new Vector3(4f, 2.2f, -5f), r + new Vector3(6f, 4f, -9f), r + new Vector3(0f, 1.3f, 0f), r + new Vector3(-6f, 3f, 30f), 14f, 46f, 52f); }); Cue(e + .8f, () => Complete($"CHAPTER 7 COMPLETE: FRIENDLY VOICES\nHarbour patrol brought home: {_home}.   Anvil is alive.\nThe Lattice remembers every voice it takes. It has never heard yours."));
                    }); break;
                }
            }
        }

        private GameObject _jet, _fake; private bool _down;
        private void Formation()
        {
            ClearTargets(); _wing.Clear(); for (int i = 0; i < Wing; i++) { int row = (i + 1) / 2; var e = Add(CraftKind.Contact, $"VALKYRIE {i + 1}", Gather + new Vector3((i % 2 == 0 ? 1f : -1f) * row * 42f, 0f, -row * 42f), 34f); e.Destination = e.transform.position + new Vector3(0f, 0f, 20000f); e.Cruise = .25f; e.transform.rotation = Quaternion.identity; e.IsSide = true; _wing.Add(e); }
        }
        /// <summary>The formation the player flew out to meet breaks up in front of them: the front ranks attack, the others leave.</summary>
        private void Turn()
        {
            _leaving.Clear(); for (int i = 0; i < _wing.Count; i++) { var e = _wing[i]; if (e == null || !e.IsAlive) continue; if (i < Turned) { e.Hp = 28f; e.Home = new Vector3(700f, 480f, -500f); e.Roam = 900f; e.Reveal(i * .35f); } else { Gm.Targets.Remove(e); Props.Add(e.gameObject); e.Cruise = 1.5f; _leaving.Add(e); } }
            _wing.Clear(); TargetsReady();
        }

        private void Leave(float dt)
        {
            foreach (var e in _leaving) { if (e == null || !e.IsAlive) continue; Vector3 f = Vector3.RotateTowards(e.transform.forward, new Vector3(.25f, .05f, -1f).normalized, .6f * dt, 0f); e.Destination = e.transform.position + f * 1000f; if (Vector3.Distance(e.transform.position, Ptf.position) > 5500f) e.Withdraw(); }
        }

        private void Hunters() { Pack(CraftKind.Mimic, "VALKYRIE", Hunting, new Vector3(1000f, 380f, -500f), 700f, 34f, 500f); TargetsReady(); }

        private GameObject _chute;
        private void Chute()
        {
            _chute = new GameObject("Parachute"); _chute.transform.position = Splash + Vector3.up * 75f; Props.Add(_chute); KeyLight(_chute.transform); var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            for (int x = -3; x <= 3; x++) for (int z = -3; z <= 3; z++) { float r = new Vector2(x, z).magnitude; if (r > 3.4f) continue; Models.AddMesh(_chute.transform, "Canopy", cube, Models.Mat((x + z & 1) == 0 ? "White" : "RedPaint"), new Vector3(x * 1.6f, 11f - r * .7f, z * 1.6f), new Vector3(1.6f, .7f, 1.6f), true); }
            foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) }) { var l = Models.AddMesh(_chute.transform, "Line", cube, Models.Mat("Dark"), new Vector3(x * 1.9f, 5.4f, z * 1.9f), new Vector3(.1f, 8.6f, .1f)); l.transform.localRotation = Quaternion.Euler(z * 22f, 0f, -x * 22f); }
            var man = Figure.Spawn(_chute.transform.position, 20f, "#6A4B2C", "#1C1614", "#5C3A26", false); man.transform.SetParent(_chute.transform, true); Models.AddMesh(_chute.transform, "Blinker", cube, Models.Mat("EmWarm"), new Vector3(0f, 1.3f, .3f), Vector3.one * .3f);
        }

        protected override void Run(int beat, float t)
        {
            float dt = Time.deltaTime; int left = Alive();
            switch (beat)
            {
                case 1:
                    if (_wing.Count == 0 || Vector3.Distance(Ptf.position, _wing[0].transform.position) > 1200f || Step > 0) break; Step = 1; Score.Play(Mood.Silence); float e = Talk((Pip, "Valkyrie Lead, rock your wings, please."), (Valkyrie, "Highway Nine, this is Valkyrie Lead. We're home."), (Noor, "Kite? They're not rocking their wings.")); Cue(e, () => Go(2, true)); break;
                case 2: Leave(dt); Seq.SetObjective($"Destroy the copies   |   {left} here   |   {left + Wing - Turned} of {Wing} still flying"); if (left == 0) Go(3, true); break;
                case 3: Sort(dt); Scope(Beat == 3); break;
                case 4:
                    if (_chute != null && _chute.transform.position.y > 3f) { _chute.transform.position += Vector3.down * (8.5f * dt); _chute.transform.rotation = Quaternion.Euler(6f * Mathf.Sin(Time.time), 20f, 5f * Mathf.Cos(Time.time * .8f)); }
                    if (_jet == null || _fake == null) break; Vector3 v = Pl.Velocity * dt; _fake.transform.position += v + _jet.transform.TransformDirection(0f, -.5f, 14f) * dt; if (!_down) { _jet.transform.position += v; break; }
                    _jet.transform.position += v * .7f + Vector3.down * (40f * dt); _jet.transform.Rotate(30f * dt, 0f, 160f * dt); Fx.Fire(_jet.transform.position, Vector3.zero, 6f, .5f); Fx.Smoke(_jet.transform.position, Vector3.up * 6f, 7f, 3f, new Color(.1f, .1f, .1f, .7f)); if (_jet.transform.position.y < 0f) { Fx.Splash(_jet.transform.position, 40f); Destroy(_jet); } break;
                case 5:
                    Vector3 goal = _tick < 1f ? Splash : Quay, to = goal - _boat.transform.position; to.y = 0f; if (to.magnitude > 14f) { _boat.transform.position += to.normalized * (26f * dt); _boat.transform.rotation = Quaternion.Slerp(_boat.transform.rotation, Quaternion.LookRotation(to), dt); }
                    else if (_tick < 1f) { _tick += dt / 4f; if (_tick >= 1f) { Hunters(); Talk((Pip, "They have him! He's aboard! Get them home!"), (Anvil, "Tell Kite... tell Kite that wasn't my brother."), (Anvil, "Tell Kite I know.")); } } else if (Step == 0) { Step = 1; if (left > 0) Radio.Say(Pip, "The Marigold is tied up! Anvil is safe! Finish the rest of them, Kite!", 3.6f); }
                    if (Step == 1 && left == 0) { Step = 2; Score.Play(Mood.Silence); float end = Talk((Pip, "That's all of them. All forty-one."), (Varga, "Sky is clear. Come home, Kite. Slowly.")); Cue(end + 1f, () => Go(6)); }
                    if (Step > 0) { Seq.SetObjective(Step == 1 ? $"Anvil is safe. Clear the sky   |   {left} left" : "The sky is clear"); break; }
                    float threat = 0f; foreach (var x in Gm.Targets) if (x != null && x.IsAlive && Vector3.Distance(x.transform.position, _boat.transform.position) < 1300f) threat++; _boatHp -= threat * .2f * dt / (1f + .4f * Seq.Retries); if (threat > 0 && Random.value < .5f * dt) Fx.Splash(_boat.transform.position + new Vector3(Random.Range(-50f, 50f), 0f, Random.Range(-50f, 50f)), 14f);
                    Seq.SetObjective($"Protect the tug Marigold   |   HULL {Mathf.Max(0f, _boatHp):0}%   |   {left + (_tick < 1f ? Hunting : 0)} attackers left"); if (_boatHp <= 0f) { Fx.Explosion(_boat.transform.position, 40f); Fail("THE MARIGOLD IS GONE\nShe went out in the dark for Anvil."); } break;
            }
        }

        /// <summary>Copies fly dead straight. Real pilots rock their wings when they see you.</summary>
        private Camera _scope;
        protected override void OnCleanup() { base.OnCleanup(); Scope(false); }

        /// <summary>A long lens on whoever is being checked, always from the front, so level or rocking wings read at any range.</summary>
        private void Scope(bool on)
        {
            EnemyCraft e = on ? Pl.CurrentTarget as EnemyCraft : null; if (on && (e == null || !e.IsAlive || e.Kind != CraftKind.Contact)) { e = null; float best = 40f; foreach (var x in Gm.Targets) if (x != null && x.IsAlive && x.Kind == CraftKind.Contact) { float a = Vector3.Angle(Ptf.forward, x.transform.position - Ptf.position); if (a < best) { best = a; e = x; } } }
            if (e == null) { if (_scope != null) Destroy(_scope.gameObject); _scope = null; return; }
            if (_scope == null)
            {
                _scope = new GameObject("ScopeCam").AddComponent<Camera>(); _scope.rect = new Rect(.745f, .57f, .235f, .235f); _scope.fieldOfView = 23f; _scope.nearClipPlane = 1f; _scope.farClipPlane = 6000f; _scope.depth = Cam.Cam.depth + 1f; _scope.allowMSAA = false; UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(_scope).renderShadows = false;
                var l = new GameObject("ScopeLight").AddComponent<Light>(); l.transform.SetParent(_scope.transform, false); l.transform.localPosition = new Vector3(6f, 7f, 8f); l.type = LightType.Point; l.range = 70f; l.intensity = 1500f; l.color = new Color(.85f, .92f, 1f); l.shadows = LightShadows.None;
            }
            Vector3 f = Vector3.ProjectOnPlane(e.transform.forward, Vector3.up).normalized; _scope.transform.position = e.transform.position + f * 31f + Vector3.up * 6f; _scope.transform.LookAt(e.transform.position);
        }

        private void Sort(float dt)
        {
            _next -= dt; if (_wave < Waves && _next <= 0f)
            {
                _wave++; _next = 80f; _waveAt = Time.time; int n = _wave == 1 ? 3 : 4, real = _wave == 1 ? 1 : 2, first = Random.Range(0, n); float a = (_wave - 2f) * 32f; for (int i = 0; i < n; i++) { bool r = (i + n - first) % n < real; Vector3 from = Plant + Quaternion.Euler(0f, 180f + a + (i - 1.5f) * 9f, 0f) * Vector3.forward * (4300f + i * 260f) + Vector3.up * (300f + i * 55f); var e = Add(CraftKind.Contact, $"CONTACT {_wave}-{i + 1}: WHO?", from, 30f); e.Weaves = r; e.Home = Plant + new Vector3(-500f, 330f, -500f); e.Destination = Plant + Vector3.up * (r ? 420f : 0f); e.Cruise = .62f; } TargetsReady();
                Radio.ClearAndPlay(Pip, _wave == 1 ? "Three contacts, four kilometres out and coming slow. Go and take a look at their wings." : _wave == 2 ? "Four more, from the south. Two of them are ours, I think. Check every one." : "Last four! Same again, Kite. Look first, then shoot.", 4.4f);
            }
            // Holding one in view close enough to see its wings settles who it is
            foreach (var e in Gm.Targets)
            {
                if (e == null || !e.IsAlive || e.Kind != CraftKind.Contact) continue; Vector3 to = e.transform.position - Ptf.position; _seen.TryGetValue(e, out float w); if (w >= 1.6f) continue; if (to.magnitude < 1900f && Vector3.Angle(Ptf.forward, to) < 17f) _seen[e] = w += dt; if (w < 1.6f) continue;
                e.Label = e.Weaves ? "REAL PILOT: LET HIM PASS" : "COPY: SHOOT"; e.IsSide = e.Weaves; int bit = e.Weaves ? 1 : 2; if ((_told & bit) == 0) { _told |= bit; Radio.Say(Pip, e.Weaves ? "He's rocking his wings! That one's real. Leave him be!" : "Dead straight. Not even a wobble. That's a copy, take it!", 3f); } else Sfx.Ui(Sfx.Clip.Click, .5f, e.Weaves ? 1.2f : .7f); if (e.Weaves && Pl.CurrentTarget == e) Pl.CycleTarget(Gm.Targets.FindAll(x => x != null && x.IsAlive && !x.IsSide));
            }
            int live = 0, flying = 0; foreach (var e in Gm.Targets.ToArray())
            {
                if (e == null) continue; if (e.Weaves && !e.IsAlive && e.Label != "HOME") { e.Label = "HOME"; if (e.gameObject.activeSelf || e.Hp <= 0f) { _wrong++; Radio.ClearAndPlay(Pip, _wrong == 1 ? "No! That was one of ours! He was rocking his wings, Kite!" : "Stop! Stop, that was another real one!", 3.6f); if (_wrong >= 3) { Fail("FRIENDLY FIRE\nThree of our own. Real pilots rock their wings."); return; } } continue; }
                if (!e.IsAlive) continue; if (e.Kind == CraftKind.Contact && e.Destination.HasValue && Vector3.Distance(e.transform.position, e.Destination.Value) < 150f) { if (e.Weaves) { _home++; e.Label = "HOME"; e.Withdraw(); Radio.Say(Pip, "That one is real, and he is home. Thank you, thank you.", 2.6f); } else { _hits++; Fx.Explosion(e.transform.position, 40f); Destruction.Blast(e.transform.position, 30f, 60f); e.Withdraw(); Radio.ClearAndPlay(Varga, "One got through! The generator ship is burning!", 3f); if (_hits >= 4) { Fail("THE HARBOUR IS DARK\nToo many copies reached the generator ship."); return; } } continue; } if (!e.Weaves) live++; else flying++;
            }
            if (_wave > 0 && _wave < Waves && live == 0 && Time.time - _waveAt > 4f) _next = Mathf.Min(_next, 7f);
            Seq.SetObjective($"Point at a contact, check the small screen: REAL PILOTS ROCK THEIR WINGS   |   wave {_wave}/{Waves}   |   leaks {_hits}/4"); if (_wave >= Waves && Time.time - _waveAt > 5f && live == 0 && Step == 0)
            {
                // The sky goes quiet first, so the next scene is not a cut out of a fight
                Step = 1; Score.Play(Mood.Silence); float end = Talk((Pip, "That's the last one. Nothing else moving. You got them, Kite."), (Anvil, "Forming up on you. Let's go home."), (Pip, "Wait. There's one more. Right behind Anvil. It's... it's calling him.")); Cue(end + .4f, () => { Scope(false); Go(4); });
            }
            if (Step > 0) Seq.SetObjective("Form up with Anvil");
        }

        public override void CollectMarkers(List<Marker> m)
        {
            if (Beat == 1 && _wing.Count > 0) m.Add(new Marker(_wing[0].transform.position, new Color(.6f, 1f, .7f), "VALKYRIE WING", true)); else if (Beat == 3) { m.Add(new Marker(Plant, Palette.EngineGlow, "GENERATOR SHIP")); foreach (var e in Gm.Targets) if (e != null && e.IsAlive && e.Kind == CraftKind.Contact && _seen.TryGetValue(e, out float w) && w >= 1.6f) m.Add(new Marker(e.transform.position + Vector3.up * 14f, e.Weaves ? new Color(.45f, 1f, .6f) : new Color(1f, .3f, .2f), e.Weaves ? "REAL" : "COPY")); } else if (Beat == 5 && _boat != null) { m.Add(new Marker(_boat.transform.position + Vector3.up * 12f, Palette.EngineGlow, "MARIGOLD")); if (_tick < 1f) m.Add(new Marker(Splash + Vector3.up * 5f, new Color(1f, .75f, .35f), "ANVIL")); }
        }
    }
}
