using System.Collections.Generic;
using UnityEngine;
using static BlockfallSkies.SpeakerId;

namespace BlockfallSkies
{
    /// <summary>Chapter 9: forty-one names, three shields, two calls for help, and one promise that has to be paid for.</summary>
    public class Mission9EveryWing : StoryMission
    {
        private const string Names = "ABARA  ·  ADLER  ·  ANSAH  ·  BASTIEN  ·  BECK  ·  CALDER  ·  CASTELL  ·  CHO  ·  DACRE  ·  DIALLO  ·  EKBERG  ·  FARROW  ·  FENN  ·  GANT  ·  HALE  ·  HOLLIS  ·  IBE  ·  IVERSEN  ·  JANSKY  ·  KADE  ·  KESSLER  ·  LARK  ·  LINDQVIST  ·  MARCH  ·  MBEKI  ·  MORROW  ·  NAKAI  ·  NORTH  ·  OAKES  ·  ORLOV  ·  PELL  ·  QUILL  ·  RAINER  ·  ROOK  ·  SABLE  ·  SORENSEN  ·  TAMM  ·  THORNE  ·  VANCE  ·  WREN  ·  YATES";
        private static readonly Vector3 AnvilAt = new(-2300f, 420f, -500f), FerryAt = new(1250f, 0f, -900f);
        private readonly List<EnemyCraft> _nodes = new(), _onAnvil = new(), _onFerry = new(); private GameObject _anvil, _ferry, _shield, _ship, _varga; private float _anvilHp, _ferryHp; private int _a, _f;

        protected override void Dress() { Atmosphere.Instance.Set(TimeOfDay.Dusk); Atmosphere.Instance.SetBlackout(1f, true); Citadels(1f); Fly(new Vector3(200f, 520f, -900f), 10f); }
        private void Wing() => AddWingmen(("Anvil", new Vector3(-48f, 6f, -40f)), ("Varga", new Vector3(48f, 6f, -40f)), ("Drenn", new Vector3(-96f, 14f, -80f)));

        protected override void Enter(int beat)
        {
            switch (beat)
            {
                case 0:
                {
                    Vector3 v = new(22f, World.RunwayY, -1504f); Cut(Names); Fly(new Vector3(0f, World.RunwayY + 1.95f, -1500f), 0f, 0f); Lamp(LampSpot); Person(v, 270f, "#39424E", "#B9B4AA", "#C49A7C"); foreach (var (x, z, l) in new[] { (-14f, -1512f, Livery.Valmora), (14f, -1526f, Livery.Valmora), (-14f, -1540f, Livery.Korrin), (14f, -1554f, Livery.Korrin) }) Prop("Squadron_Fighter", new Vector3(x, World.RunwayY + 1.6f, z), 0f, l); Person(new Vector3(8f, World.RunwayY, -1503f), 80f, "#6A4B2C", "#1C1614", "#5C3A26"); Person(new Vector3(-8f, World.RunwayY, -1520f), 60f, "#E6E9EC", "#C8B27A", "#E2B79A"); Cam.Move(v + new Vector3(-6f, 2f, -5f), v + new Vector3(-3.4f, 1.8f, -2.6f), v + Vector3.up * 1.5f, v + Vector3.up * 1.55f, 12f, 46f, 34f, Wipe.Black, 1.4f); Score.Play(Mood.Grief);
                    float t = Talk((Varga, "Abara. Adler. Ansah. Bastien. Beck. ..."), (Pip, "She is reading all of them. She does not have the list out. She has never needed the list."), (Varga, "...Thorne. Vance. Wren. Yates. Forty-one. I sent them, and I say their names every night, and it is not enough."), (Varga, "Three shields hold the way to the core. We break them tonight. Vale does the rest with four little numbers."), (Anvil, "Doctor says I can't fly with four broken ribs. I said that leaves twenty good ones."), (Drenn, "My pilots are painting over our flags. They ran out of grey, so some of us are orange."), (Varga, "Patchwork Squadron. Every wing we have. Let's go and get your brother."));
                    On(1, () => Cam.Move(new Vector3(30f, 9f, -1580f), new Vector3(26f, 14f, -1560f), new Vector3(0f, 8f, -1530f), new Vector3(0f, 8f, -1500f), 7f)); On(3, () => { Seq.SetObjective("CHAPTER 9: EVERY WING"); Cam.Move(LampSpot + new Vector3(-6f, 1.4f, 6f), LampSpot + new Vector3(-9f, 3f, 9f), LampSpot + new Vector3(-10f, 1.6f, -10f), LampSpot + new Vector3(-18f, 3f, -30f), 14f, 50f, 46f); }); On(6, () => { Fly(new Vector3(200f, 520f, -900f), 10f); Wing(); KeyLight(Ptf); Cue(Seq.BeatElapsed + 9f, () => { var k = Ptf.Find("KeyLight"); if (k != null) Destroy(k.gameObject); }); Score.Play(Mood.Finale); Cam.Orbit(Ptf, new Vector3(20f, 120f, 20f), new Vector3(80f, 90f, 10f), 7f, 52f, 46f, Wipe.Black); }); Cue(t + 1f, () => Go(1, true)); break;
                }
                case 1: { var key = Ptf.Find("KeyLight"); if (key != null) Destroy(key.gameObject); } if (Wingmen.Count == 0) Wing(); Fight(""); Shield(0, 3, 110f); Pack(CraftKind.Mimic, "COPY", 5, WorldBuilder.Citadels[0].transform.position + new Vector3(0f, 160f, -900f), 400f, 32f, 800f).ForEach(e => e.IsSide = true); TargetsReady(); Talk((Vale, "The shield hangs on three bright blocks around the rim. Break all three and it lets go."), (Valkyrie, "We're home. We're home."), (Varga, "Not yet. But you will be.")); break;
                case 2:
                {
                    if (Wingmen.Count == 0) Wing(); Fight(""); Shield(1, 3, 120f); Vector3 c = WorldBuilder.Citadels[1].transform.position; _ship = Prop("Siege_Cruiser", c + new Vector3(500f, 60f, -600f), 60f, Livery.Korrin, .62f); foreach (var (x, z, i) in new[] { (-10f, 60f, 1), (10f, -53f, 2) }) Add(CraftKind.ShipPart, $"TURRET {i}", new Vector3(x, 12f, z), 60f, false, _ship.transform); TargetsReady(); Talk((Anvil, "I know that gunship. We killed that gunship at the hospital!"), (Vale, "It keeps the shape of everything it has ever lost."), (Drenn, "Then it is only a memory. Shoot the memory.")); break;
                }
                case 3:
                {
                    ClearTargets(); if (_ship != null) Destroy(_ship); if (_shield != null) Destroy(_shield); WorldBuilder.Citadels[0].GetComponent<Citadel>().SetAlert(0f); WorldBuilder.Citadels[1].GetComponent<Citadel>().SetAlert(0f); Wing(); Destroy(Mate("Anvil").gameObject); Fight(""); _anvilHp = _ferryHp = 100f; _a = _f = 0; Fly(new Vector3(-500f, 520f, -300f), 180f);
                    _anvil = Prop("Squadron_Fighter", AnvilAt, 0f, Livery.Valmora); _ferry = Prop("Container_Ship", FerryAt, 200f, Livery.Civil, .6f); _onAnvil.Clear(); _onFerry.Clear(); _onAnvil.AddRange(Pack(CraftKind.Drone, "HUNTER", 4, AnvilAt + Vector3.up * 40f, 420f, 28f, 480f)); _onFerry.AddRange(Pack(CraftKind.Drone, "RAIDER", 4, FerryAt + Vector3.up * 330f, 420f, 28f, 480f)); TargetsReady(); Score.Play(Mood.Battle);
                    Talk((Anvil, "I'm hit. Four on me, out west. It's fine. It's fine. It's not fine."), (Drenn, "The ferry from Halvet is in the bay. Six hundred people. Children. They came to you because I told them it was safe."), (Pip, "Kite, you can't be in both places. I'm so sorry. I can't pick for you. I can't.")); break;
                }
                case 4:
                    ClearTargets(); if (_anvil != null) Destroy(_anvil); if (_ferry != null && !Story.FerrySafe) Destroy(_ferry); for (int i = 0; i < 2; i++) WorldBuilder.Citadels[i].GetComponent<Citadel>().SetAlert(0f); if (Story.AnvilFlies) Wing(); else AddWingmen(("Varga", new Vector3(48f, 6f, -40f)), ("Drenn", new Vector3(-96f, 14f, -80f))); if (Vector3.Distance(Ptf.position, WorldBuilder.Citadels[3].transform.position) > 3500f) Fly(new Vector3(1500f, 700f, 500f), 20f); Fight(""); Shield(3, 3, 9999f); foreach (var n in _nodes) n.Armoured = true;
                    Pack(CraftKind.Mimic, "COPY", 6, WorldBuilder.Citadels[3].transform.position + new Vector3(0f, 200f, -900f), 500f, 32f, 900f).ForEach(e => e.IsSide = true); TargetsReady(); Score.Play(Mood.Finale); Talk((Varga, "Last shield. Finish it and the road to the core is open."), (Pip, "Your shots aren't doing anything. It's healing faster than you can hurt it!"), (Vale, "It has learned. Someone would have to hold the breaker open from inside the beam. And nobody could... no. Forget I spoke."), (Varga, "How long would they have to hold it?"), (Vale, "Commander, it was only arithmetic."), (Varga, "How long, Doctor.")); break;
                case 5:
                {
                    Cut(""); ClearNodes(false); var w = Mate("Varga"); Vector3 c = WorldBuilder.Citadels[3].transform.position; if (w != null) Destroy(w.gameObject); _varga = Prop("Squadron_Fighter", c + new Vector3(-1550f, 420f, -2550f), 0f, Livery.Valmora); KeyLight(_varga.transform); foreach (float s in new[] { -.74f, .74f }) Models.AddFlame(_varga.transform, new Vector3(s, 0f, -8.4f), .5f, 8f, new Color(.45f, .65f, 1f)); _varga.transform.LookAt(c); Cam.Ride(_varga.transform, new Vector3(18f, 5f, 32f), new Vector3(8f, 3f, 20f), _varga.transform, 12f, 1f, 50f, 38f); Score.Play(Mood.Grief);
                    float t = Talk((Varga, "Patchwork, this is Varga. Stay clear of the beam."), (Drenn, "Commander. There are other ways."), (Varga, "There are slower ways. I once signed an order that emptied a runway. I would like to do one that fills it."), (Pip, "No. No, you said everybody comes home. You promised. You NEVER promise, and you promised!"), (Varga, "I promised that you would."), (Varga, "Pip. The lamp by the strip needs oil on Thursdays. Kite... take them home."));
                    On(3, () => Cam.Move(c + new Vector3(-500f, 160f, -700f), c + new Vector3(-420f, 90f, -560f), c + new Vector3(-200f, 40f, -400f), c + Vector3.down * 60f, 11f, 50f, 42f)); On(5, () => Cam.Ride(_varga.transform, new Vector3(-7f, 2.6f, 20f), new Vector3(-5f, 2.4f, 16f), _varga.transform, 8f, 1f, 42f, 30f));
                    Cue(t, () => { Radio.ClearAll(); Score.Play(Mood.Silence); Vector3 f = Vector3.ProjectOnPlane(c - _varga.transform.position, Vector3.up).normalized; _varga.transform.SetPositionAndRotation(c + Vector3.down * 75f - f * 330f, Quaternion.LookRotation(f)); Cam.Ride(_varga.transform, new Vector3(11f, 5f, -34f), new Vector3(8f, 4f, -26f), _shield != null ? _shield.transform : _varga.transform, 3f, .35f, 48f, 40f); });
                    Cue(t + 2.4f, () => Cam.Move(c + new Vector3(-1300f, 200f, -1900f), c + new Vector3(-1450f, 260f, -2100f), c, c + Vector3.up * 30f, 14f, 46f, 40f, Wipe.Dissolve, .5f)); Cue(t + 3f, () => { if (_varga != null) Destroy(_varga); Fx.Energy(c + Vector3.down * 50f, 130f); Fx.Glow(c, 1400f, 2.6f, new Color(.7f, .92f, 1f, .9f)); Gm.Shake(1f); if (_shield != null) Destroy(_shield); WorldBuilder.Citadels[3].GetComponent<Citadel>().SetAlert(0f); });
                    Cue(t + 8f, () => { float e = Talk((Pip, "...The shield is down."), (Pip, "Commander? The shield is down. Commander Varga?"), (Pip, "Varga, come in."), (Pip, "Ilse?")); Cue(e + 2.6f, () => Go(6)); }); break;
                }
                case 6:
                {
                    Cut(""); ClearTargets(); Fly(new Vector3(300f, 640f, -500f), 180f); if (Story.AnvilFlies) AddWingmen(("Drenn", new Vector3(-40f, 5f, -30f)), ("Anvil", new Vector3(40f, 5f, -34f))); else AddWingmen(("Drenn", new Vector3(-40f, 5f, -30f))); foreach (var w in Wingmen) KeyLight(w.transform); Cam.Orbit(Ptf, new Vector3(200f, 60f, 12f), new Vector3(165f, 44f, 8f), 16f, 48f, 40f, Wipe.Black, 1.8f); Score.Play(Mood.Silence); float t = 2.5f; Cue(t, () =>
                    {
                        Score.Play(Mood.Grief); float e = Talk((Drenn, "Highway Nine, Glasswing. Who has command?"), (Pip, "Nobody. I don't... nobody does. I'm nineteen."), (Noor, "Kite's still flying. I can see Kite. Kite's going the right way."), Story.AnvilFlies ? (Anvil, "Then that's the order. Form up on Kite.") : (Anvil, "This is Anvil, from a rubber boat. You heard the kid. Form up on Kite."), (Drenn, "Glasswing, on your left wing. Forty-two names, cargo pilot. I will help you carry them."));
                        On(2, () => Cam.Ride(Ptf, new Vector3(8f, 3f, 24f), new Vector3(4f, 2.6f, 16f), Ptf, 8f, 1f)); On(3, () => { Score.Play(Mood.Finale); Cam.Orbit(Ptf, new Vector3(25f, 70f, 8f), new Vector3(5f, 120f, 22f), 14f, 46f, 50f); }); Cue(e + 1f, () => Complete($"CHAPTER 9 COMPLETE: EVERY WING\n{(Story.AnvilFlies ? "Anvil is still flying." : "Anvil was shot down, and lived.")}   {(Story.FerrySafe ? "The Halvet ferry reached the harbour." : "The Halvet ferry was hit. Not everyone reached the harbour.")}\nCommander Ilse Varga. Forty-two."));
                    }); break;
                }
            }
        }

        private void Shield(int citadel, int count, float hp)
        {
            ClearTargets(); _nodes.Clear(); if (_shield != null) Destroy(_shield); var c = WorldBuilder.Citadels[citadel].transform; _shield = new GameObject("Shield"); _shield.transform.position = c.position; Props.Add(_shield); for (int i = 0; i < 3; i++) Models.AddMesh(_shield.transform, "Ring", Models.Ring(300f - i * 34f, 3f), Models.Mat("EmRed"), new Vector3(0f, i * 34f - 34f, 0f), Vector3.one).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < count; i++) { float a = i * Mathf.PI * 2f / count + 4f; var n = Add(CraftKind.Node, $"SHIELD BLOCK {i + 1}", c.position + new Vector3(Mathf.Cos(a) * 292f, 50f, Mathf.Sin(a) * 292f), hp); n.Resize(19f); _nodes.Add(n); }
        }
        private void ClearNodes(bool shield = true) { ClearTargets(); _nodes.Clear(); if (shield && _shield != null) Destroy(_shield); }

        protected override void Run(int beat, float t)
        {
            float dt = Time.deltaTime; int left = Alive(); if (_shield != null) foreach (Transform r in _shield.transform) r.Rotate(0f, 0f, 20f * dt, Space.Self); if (_ship != null && beat == 2) { Vector3 c = WorldBuilder.Citadels[1].transform.position; float w = Time.time * .07f; _ship.transform.position = c + new Vector3(Mathf.Cos(w) * 720f, 120f, Mathf.Sin(w) * 720f); _ship.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(w), 0f, Mathf.Cos(w))); }
            switch (beat)
            {
                case 1: case 2:
                    Seq.SetObjective(beat == 1 ? $"Shield 1 of 3: break the bright blocks   |   {left} left" : $"Shield 2 of 3: bright blocks and gunship turrets   |   {left} left"); if (left > 0) break; Fx.Energy(_shield.transform.position, 90f); Gm.Shake(.5f); Destroy(_shield); WorldBuilder.Citadels[beat - 1].GetComponent<Citadel>().SetAlert(0f); if (_ship != null) { Fx.Explosion(_ship.transform.position, 70f); Fx.Energy(_ship.transform.position, 60f); Destroy(_ship); } Go(beat + 1, true); break;
                case 3: Choice(dt); break;
                case 4: Seq.SetObjective("Shield 3 of 3: it will not break. Keep the copies busy"); if (t > 32f) Go(5); break;
                case 5: if (_varga != null) { Vector3 c = WorldBuilder.Citadels[3].transform.position + Vector3.down * 40f, to = c - _varga.transform.position; float want = Seq.BeatElapsed < 5f ? 60f : 70f; _varga.transform.rotation = Quaternion.Slerp(_varga.transform.rotation, Quaternion.LookRotation(to), dt); if (to.magnitude > 90f) _varga.transform.position += _varga.transform.forward * (want * dt); if (to.magnitude < 500f) Fx.Sparks(_varga.transform.position, 2, 30f); } break;
            }
        }

        private void Choice(float dt)
        {
            static int Up(List<EnemyCraft> l) { int n = 0; foreach (var e in l) if (e != null && e.IsAlive) n++; return n; } int onA = Up(_onAnvil), onF = Up(_onFerry); float ease = 1f + .3f * Seq.Retries;
            if (_anvil != null) { float w = Time.time * .5f; _anvil.transform.position = AnvilAt + new Vector3(Mathf.Cos(w) * 220f, 0f, Mathf.Sin(w) * 220f); _anvil.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(w), 0f, Mathf.Cos(w))) * Quaternion.Euler(0f, 0f, 35f); Fx.Smoke(_anvil.transform.position, Vector3.up * 4f, 5f, 2.6f, new Color(.1f, .1f, .1f, .6f)); }
            if (_a == 0) { _anvilHp -= onA * .42f * dt / ease; if (onA == 0) { _a = 1; Radio.ClearAndPlay(Anvil, "They're off me! I'm still up! Kite, the ferry, GO!", 3.2f); } else if (_anvilHp <= 0f) { _a = 2; Fx.Explosion(_anvil.transform.position, 24f); Destroy(_anvil); foreach (var e in _onAnvil) if (e != null) e.Withdraw(); Radio.ClearAndPlay(Anvil, "I'm out, I'm punching out. You chose right. You hear me, Kite? You chose right.", 5f); } }
            if (_f == 0) { _ferryHp -= onF * .42f * dt / ease; if (Random.value < onF * .25f * dt) Fx.Splash(_ferry.transform.position + new Vector3(Random.Range(-90f, 90f), 0f, Random.Range(-90f, 90f)), 22f); if (onF == 0) { _f = 1; Radio.ClearAndPlay(Drenn, "The ferry is clear. My mother is on that ferry. I did not want to say.", 4f); } else if (_ferryHp <= 0f) { _f = 2; for (int i = 0; i < 4; i++) Fx.Explosion(_ferry.transform.position + new Vector3(Random.Range(-20f, 20f), 14f, Random.Range(-50f, 50f)), 26f); Fx.Burning(_ferry.transform.position + Vector3.up * 14f, 14f, 60f); foreach (var e in _onFerry) if (e != null) e.Withdraw(); Radio.ClearAndPlay(Drenn, "The ferry is burning. ...Boats are going out. Fly on. Do not look down. Fly on.", 5f); } }
            string S(string n, int st, float hp) => st == 0 ? $"{n} {Mathf.Max(0f, hp):0}%" : st == 1 ? $"{n} SAFE" : $"{n} LOST"; Seq.SetObjective($"Who do you go to?   |   {S("ANVIL", _a, _anvilHp)}   |   {S("FERRY, 600 ABOARD", _f, _ferryHp)}"); if (_a == 0 || _f == 0) { Step = 0; return; }
            if (Step == 0) { Step = 1; Story.AnvilFlies = _a == 1; Story.FerrySafe = _f == 1; Cue(Seq.BeatElapsed + 5f, () => Go(4, true)); }
        }

        public override void CollectMarkers(List<Marker> m) { if (Beat != 3) { if (Beat is 1 or 2 or 4 && _shield != null) m.Add(new Marker(_shield.transform.position + Vector3.up * 150f, Palette.LatticeCore, "SHIELD")); return; } if (_a == 0 && _anvil != null) m.Add(new Marker(_anvil.transform.position, new Color(1f, .75f, .35f), $"ANVIL {_anvilHp:0}%", true)); if (_f == 0 && _ferry != null) m.Add(new Marker(_ferry.transform.position + Vector3.up * 40f, new Color(.6f, 1f, .7f), $"FERRY {_ferryHp:0}%", true)); }
    }
}
