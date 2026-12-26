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
        private readonly List<EnemyCraft> _nodes = new(), _onAnvil = new(), _onFerry = new(); private GameObject _anvil, _ferry, _shield, _ship, _varga; private float _anvilHp, _ferryHp, _told, _held, _quiet; private int _a, _f, _act; private readonly List<EnemyCraft> _copies = new(); private readonly Transform[] _gems = new Transform[3];

        protected override void Dress() { Atmosphere.Instance.Set(TimeOfDay.Dusk); Atmosphere.Instance.SetBlackout(1f, true); Citadels(1f); Fly(new Vector3(200f, 520f, -900f), 10f); }
        private void Wing() => AddWingmen(("Anvil", new Vector3(-48f, 6f, -40f)), ("Varga", new Vector3(48f, 6f, -40f)), ("Drenn", new Vector3(-96f, 14f, -80f)));

        /// <summary>Whoever is left for the last shield.</summary>
        private void Last() { if (Story.AnvilFlies) Wing(); else AddWingmen(("Varga", new Vector3(48f, 6f, -40f)), ("Drenn", new Vector3(-96f, 14f, -80f))); }

        /// <summary>The three bright blocks as scenery, so they can burst one at a time.</summary>
        private void Crystals(Vector3 c) { var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); for (int i = 0; i < 3; i++) { float a = i * Mathf.PI * 2f / 3f + 4f; _gems[i] = Models.AddMesh(_shield != null ? _shield.transform.parent : null, "Gem", cube, Models.Mat("EmRed"), c + new Vector3(Mathf.Cos(a) * 292f, 50f, Mathf.Sin(a) * 292f), Vector3.one * 26f).transform; Props.Add(_gems[i].gameObject); } }

        /// <summary>One bright block bursts, and the ring it held falls out of the sky in pieces.</summary>
        private void Snap(int n)
        {
            if (_gems[n] != null) { Fx.Explosion(_gems[n].position, 34f); Destroy(_gems[n].gameObject); } if (_shield == null || _shield.transform.childCount == 0) return; Transform ring = null; foreach (Transform k in _shield.transform) if (k.gameObject.activeSelf) { ring = k; break; } if (ring == null) return; ring.gameObject.SetActive(false); float r = 300f - ring.GetSiblingIndex() * 34f; Sfx.Ui(Sfx.Clip.Crumble, .55f, 1.2f); Gm.Shake(.4f);
            for (int i = 0; i < 48; i++) { float a = i * Mathf.PI * 2f / 48f; Vector3 o = new(Mathf.Cos(a), 0f, Mathf.Sin(a)), p = ring.position + o * r; Fx.Embers(p, 2, 9f, o * 14f, 12f, new Color(1f, .22f, .1f), 3.4f); Fx.Blocks(p, 1, 7f, o * 10f, new Color(.32f, .1f, .08f), 12f); }
        }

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
                case 7:      // the bay goes quiet, the wing comes back together, and only then the last shield
                {
                    Cut(""); ClearTargets(); if (_anvil != null) Destroy(_anvil); for (int i = 0; i < 2; i++) WorldBuilder.Citadels[i].GetComponent<Citadel>().SetAlert(0f); if (_ferry == null) { _ferry = Prop("Container_Ship", FerryAt, 200f, Livery.Civil, .6f); if (!Story.FerrySafe) Fx.Burning(FerryAt + Vector3.up * 14f, 14f, 60f); }
                    Fly(new Vector3(1080f, 330f, -2300f), 13f, 120f); Last(); Shield(3, 3, 9999f); ClearTargets(); foreach (var w in Wingmen) KeyLight(w.transform); KeyLight(Ptf); Score.Play(Mood.Home);
                    Cam.Move(FerryAt + new Vector3(-190f, 30f, -250f), FerryAt + new Vector3(-150f, 36f, -230f), FerryAt + new Vector3(0f, 40f, 0f), FerryAt + new Vector3(20f, 60f, 20f), 9f, 52f, 46f, Wipe.Dissolve, 1.6f);
                    float t = Talk((Drenn, Story.FerrySafe ? "They are safe. All six hundred." : "The boats have them. Four hundred, they think. They are still counting."), (Drenn, "My mother is on that ferry. I did not want to say it while you were choosing."), (Pip, "You could have told us."), (Drenn, "And made you choose for me? No."), Story.AnvilFlies ? (Anvil, "Still here. Bit of a hole in me. Which way, Commander?") : (Anvil, "Anvil here. Rubber boat, very glamorous. Finish it without me."), (Varga, "Form up, all of you. One shield is left, and behind it the road to the core. Breathe. Then we go."));
                    On(2, () => Cam.Ride(Ptf, new Vector3(34f, 7f, 30f), new Vector3(26f, 5f, 20f), Ptf, 9f, 1f, 50f, 44f, Wipe.Dissolve, 1.3f)); On(5, () => { Score.Play(Mood.Tension); Cam.Ride(Ptf, new Vector3(-16f, 9f, -52f), new Vector3(-9f, 7f, -44f), WorldBuilder.Citadels[3].transform, 9f, .55f, 50f, 40f, Wipe.Dissolve, 1.3f); }); Cue(t + .8f, () => Go(4, true)); break;
                }
                case 4:
                {
                    ClearTargets(); if (_anvil != null) Destroy(_anvil); if (_ferry != null && !Story.FerrySafe) Destroy(_ferry); for (int i = 0; i < 2; i++) WorldBuilder.Citadels[i].GetComponent<Citadel>().SetAlert(0f); if (Wingmen.Count == 0) Last(); foreach (var w in Wingmen) Unlight(w.transform); Unlight(Ptf); if (Vector3.Distance(Ptf.position, WorldBuilder.Citadels[3].transform.position) > 5200f) Fly(new Vector3(1500f, 700f, 500f), 20f); Fight(""); Shield(3, 3, 9999f); foreach (var n in _nodes) { n.Armoured = true; n.IsSide = true; }
                    _copies.Clear(); _copies.AddRange(Pack(CraftKind.Mimic, "COPY", 6, WorldBuilder.Citadels[3].transform.position + new Vector3(0f, 200f, -900f), 500f, 32f, 900f)); TargetsReady(); Score.Play(Mood.Finale); _told = Talk((Varga, "Last shield. Finish it and the road to the core is open."), (Pip, "Your shots aren't doing anything. It's healing faster than you can hurt it!"), (Vale, "It has learned. It feeds the shield from the beam below. Something would have to sit inside the beam and choke it."), (Vale, "An aircraft. With someone to hold it there. And nobody could... no. Forget I spoke."), (Varga, "How long would they have to hold it?"), (Vale, "Commander, it was only arithmetic."), (Varga, "How long, Doctor.")); break;
                }
                case 5:
                {
                    Cut(""); var w = Mate("Varga"); Vector3 c = WorldBuilder.Citadels[3].transform.position; if (w != null) Destroy(w.gameObject); ClearTargets(); _nodes.Clear(); Crystals(c); _varga = Prop("Squadron_Fighter", c + new Vector3(-1550f, 420f, -2550f), 0f, Livery.Valmora); KeyLight(_varga.transform); foreach (float s in new[] { -.74f, .74f }) Models.AddFlame(_varga.transform, new Vector3(s, 0f, -8.4f), .5f, 8f, new Color(.45f, .65f, 1f)); _varga.transform.LookAt(c); _act = 0; Cam.Ride(_varga.transform, new Vector3(18f, 5f, 32f), new Vector3(8f, 3f, 20f), _varga.transform, 12f, 1f, 50f, 38f, Wipe.Dissolve, 1.3f); Score.Play(Mood.Grief);
                    float t = Talk((Varga, "Patchwork, this is Varga. Stay clear of the beam. I am going to go and stand in it."), (Drenn, "Commander. There are other ways."), (Varga, "There are slower ways. I once signed an order that emptied a runway. I would like to do one that fills it."), (Pip, "No. No, you said everybody comes home. You promised. You NEVER promise, and you promised!"), (Varga, "I promised that you would."), (Varga, "Pip. The lamp by the strip needs oil on Thursdays. Kite... take them home."));
                    On(3, () => Cam.Move(c + new Vector3(-900f, -40f, -1100f), c + new Vector3(-820f, -70f, -1000f), c + Vector3.down * 120f, c + Vector3.down * 160f, 11f, 50f, 44f)); On(5, () => Cam.Ride(_varga.transform, new Vector3(-7f, 2.6f, 20f), new Vector3(-5f, 2.4f, 16f), _varga.transform, 8f, 1f, 42f, 30f));
                    // Into the beam: a long dive from the side, then nose up against the stream
                    Vector3 mid = new(c.x, c.y - 330f, c.z), side = new Vector3(.8f, 0f, .6f); Cue(t, () => { Radio.ClearAll(); Score.Play(Mood.Tension); _act = 1; _varga.transform.SetPositionAndRotation(mid - side * 640f + Vector3.up * 150f, Quaternion.LookRotation(side)); Vector3 n = Vector3.Cross(Vector3.up, side); Cam.Move(mid - side * 90f - n * 420f + Vector3.down * 30f, mid - side * 60f - n * 390f + Vector3.down * 40f, mid - side * 170f + Vector3.up * 40f, mid - side * 20f, 6f, 50f, 40f, Wipe.Dissolve, .9f); });
                    Cue(t + 5.6f, () =>
                    {
                        _act = 2; _held = 0f; Fx.Explosion(mid, 34f); Gm.Shake(.8f); var glow = new GameObject("BeamLight").AddComponent<Light>(); glow.transform.SetParent(_varga.transform, false); glow.transform.localPosition = new Vector3(0f, 12f, -10f); glow.type = LightType.Point; glow.range = 90f; glow.intensity = 5200f; glow.color = new Color(1f, .42f, .25f); _varga.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(Vector3.up, new Vector3(.5f, 0f, .85f))); Cam.Move(mid + new Vector3(-74f, 6f, -92f), mid + new Vector3(-62f, -6f, -84f), mid, mid + Vector3.up * 4f, 9f, 32f, 26f, Wipe.Dissolve, .5f);
                        float e = Talk((Varga, "I have it. It is pushing. ...I have it."), (Vale, "The beam is choking on her. The shield is starving. Ten seconds, Commander. Ten!"), (Varga, "I can hear them in here. All forty-one. They are not angry. I thought they would be angry."));
                        // The shield starves: red blocks burst one by one and every ring falls to pieces
                        On(1, () => { Cam.Move(c + new Vector3(-820f, 210f, -980f), c + new Vector3(-760f, 180f, -900f), c + Vector3.down * 20f, c, 7f, 48f, 44f, Wipe.Dissolve, .8f); for (int i = 0; i < 3; i++) { int n = i; Cue(Seq.BeatElapsed + 1.1f + i * 1.25f, () => Snap(n)); } });
                        On(2, () => Cam.Move(mid + new Vector3(58f, -12f, -66f), mid + new Vector3(50f, -8f, -56f), mid + Vector3.up * 3f, mid + Vector3.up * 5f, 7f, 30f, 24f, Wipe.Dissolve, .8f));
                        Cue(e + .4f, () => Cam.Move(c + new Vector3(-1150f, -190f, -1650f), c + new Vector3(-1200f, -170f, -1720f), c + Vector3.down * 260f, c + Vector3.down * 190f, 15f, 46f, 42f, Wipe.Dissolve, .7f));
                        Cue(e + 1.7f, () =>
                        {
                            _act = 3; Score.Play(Mood.Silence); Fx.Explosion(mid, 70f); Fx.Embers(mid, 90, 7f, Vector3.down * 10f, 95f, new Color(1f, .6f, .25f), 5f); Gm.Shake(1f); if (_varga != null) Destroy(_varga); var cit = WorldBuilder.Citadels[3].GetComponent<Citadel>(); cit.SetAlert(0f); foreach (var (d, k) in new[] { (.12f, .3f), (.3f, .8f), (.5f, .2f), (.75f, .5f), (.95f, 0f) }) Cue(Seq.BeatElapsed + d, () => cit.SetPower(k));
                            for (int i = 1; i <= 7; i++) { int n = i; Cue(Seq.BeatElapsed + i * .16f, () => { Fx.Explosion(mid + Vector3.up * n * 38f, 24f + n * 3f, default, n % 3 == 0); Fx.Explosion(mid + Vector3.down * n * 44f, 26f, default, false); }); } Cue(Seq.BeatElapsed + 1.4f, () => { Sfx.Ui(Sfx.Clip.Crumble, .8f, .7f); Fx.Blocks(c + Vector3.down * 60f, 60, 9f, Vector3.down * 20f, new Color(.2f, .21f, .24f), 60f); if (_shield != null) Destroy(_shield); });
                        });
                        Cue(e + 8.5f, () => { float q = Talk((Pip, "...The shield is down."), (Pip, "Commander? The shield is down. Commander Varga?"), (Pip, "Varga, come in."), (Pip, "Ilse?")); On(2, () => Cam.Move(c + new Vector3(-300f, -330f, -520f), c + new Vector3(-280f, -300f, -500f), mid, mid + Vector3.up * 40f, 9f, 40f, 36f, Wipe.Dissolve, 1.4f)); Cue(q + 2.6f, () => Go(6)); });
                    }); break;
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
                case 4:
                {
                    int up = 0; foreach (var e in _copies) if (e != null && e.IsAlive) up++; Seq.SetObjective(up > 0 ? $"The shield heals itself. Clear the copies   |   {up} left" : "The sky is clear"); if (up > 0) { _quiet = 0f; if (t > _told + 70f) foreach (var e in _copies) if (e != null) e.Withdraw(); break; }
                    // Only once the fight is over does she say what she means to do
                    if (t < _told) break; if (Step == 0) { Step = 1; Score.Play(Mood.Silence); _quiet = Talk((Vale, "Ten seconds. Perhaps less."), (Varga, "Then it is ten seconds. Everyone hold here. That is an order, and it is my last one.")) + .8f; } else if (t > _quiet) Go(5); break;
                }
                case 5: Sacrifice(dt); break;
            }
        }

        private void Sacrifice(float dt)
        {
            if (_varga == null) return; Transform v = _varga.transform; Vector3 c = WorldBuilder.Citadels[3].transform.position, mid = new(c.x, c.y - 330f, c.z);
            if (_act == 0) { v.rotation = Quaternion.Slerp(v.rotation, Quaternion.LookRotation(mid - v.position), dt); v.position += v.forward * (60f * dt); return; }
            if (_act == 1) { Vector3 to = mid - v.position; v.rotation = Quaternion.Slerp(v.rotation, Quaternion.LookRotation(to) * Quaternion.Euler(0f, 0f, -38f * Mathf.Clamp01(to.magnitude / 500f)), 1.6f * dt); v.position += to.normalized * Mathf.Min(to.magnitude, 118f * dt); if (to.magnitude < 230f) { Fx.Sparks(v.position, 3, 34f); Gm.Shake(.22f); } return; }
            // Standing on her tail in the stream: engines against the beam, shaking harder and shedding plates as it burns her away
            _held += dt; float k = Mathf.Clamp01(_held / 14f), q = 1.2f + 4.5f * k; v.position = mid + new Vector3(Mathf.PerlinNoise(_held * 9f, 1f) - .5f, (Mathf.PerlinNoise(2f, _held * 7f) - .5f) * 1.6f + 3f * Mathf.Sin(_held * .8f), Mathf.PerlinNoise(_held * 8f, 5f) - .5f) * q; v.rotation = Quaternion.LookRotation(Vector3.up, new Vector3(.5f, 0f, .85f)) * Quaternion.Euler((Mathf.PerlinNoise(_held * 6f, 9f) - .5f) * 5f * q, (Mathf.PerlinNoise(7f, _held * 6f) - .5f) * 5f * q, 9f * Mathf.Sin(_held * .7f));
            if (Random.value < (10f + 26f * k) * dt) { Vector3 o = v.TransformPoint(Random.Range(-6f, 6f), 0f, Random.Range(-7f, 7f)); Fx.Sparks(o, 6, 40f, Vector3.up * 30f); Fx.Embers(o, 1 + (int)(4f * k), .7f, Vector3.up * 34f, 14f, new Color(1f, .5f, .2f), 1.4f); } if (Random.value < 22f * k * dt) { Fx.Fire(v.TransformPoint(Random.Range(-4f, 4f), .6f, Random.Range(-6f, 2f)), Vector3.up * 30f, 2.4f + 3f * k, .5f); Fx.Smoke(v.position, Vector3.up * 40f, 5f, 1.4f, new Color(.1f, .1f, .1f, .5f)); }
            if ((_quiet -= dt) <= 0f) { _quiet = Random.Range(.7f, 1.3f); Sfx.Ui(Sfx.Clip.Hit, .3f + .4f * k, Random.Range(.4f, .6f)); Gm.Shake(.25f + .3f * k); }
        }

        private void Choice(float dt)
        {
            static int Up(List<EnemyCraft> l) { int n = 0; foreach (var e in l) if (e != null && e.IsAlive) n++; return n; } int onA = Up(_onAnvil), onF = Up(_onFerry); float ease = 1f + .3f * Seq.Retries;
            if (_anvil != null) { float w = Time.time * .5f; _anvil.transform.position = AnvilAt + new Vector3(Mathf.Cos(w) * 220f, 0f, Mathf.Sin(w) * 220f); _anvil.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(w), 0f, Mathf.Cos(w))) * Quaternion.Euler(0f, 0f, 35f); Fx.Smoke(_anvil.transform.position, Vector3.up * 4f, 5f, 2.6f, new Color(.1f, .1f, .1f, .6f)); }
            if (_a == 0) { _anvilHp -= onA * .42f * dt / ease; if (onA == 0) { _a = 1; Radio.ClearAndPlay(Anvil, "They're off me! I'm still up! Kite, the ferry, GO!", 3.2f); } else if (_anvilHp <= 0f) { _a = 2; Fx.Explosion(_anvil.transform.position, 24f); Destroy(_anvil); foreach (var e in _onAnvil) if (e != null) e.Withdraw(); Radio.ClearAndPlay(Anvil, "I'm out, I'm punching out. You chose right. You hear me, Kite? You chose right.", 5f); } }
            if (_f == 0) { _ferryHp -= onF * .42f * dt / ease; if (Random.value < onF * .25f * dt) Fx.Splash(_ferry.transform.position + new Vector3(Random.Range(-90f, 90f), 0f, Random.Range(-90f, 90f)), 22f); if (onF == 0) { _f = 1; Radio.ClearAndPlay(Drenn, "The ferry is clear! They are waving at you. Six hundred people are waving at you!", 4f); } else if (_ferryHp <= 0f) { _f = 2; for (int i = 0; i < 4; i++) Fx.Explosion(_ferry.transform.position + new Vector3(Random.Range(-20f, 20f), 14f, Random.Range(-50f, 50f)), 26f); Fx.Burning(_ferry.transform.position + Vector3.up * 14f, 14f, 60f); foreach (var e in _onFerry) if (e != null) e.Withdraw(); Radio.ClearAndPlay(Drenn, "The ferry is burning. ...Boats are going out. Fly on. Do not look down. Fly on.", 5f); } }
            string S(string n, int st, float hp) => st == 0 ? $"{n} {Mathf.Max(0f, hp):0}%" : st == 1 ? $"{n} SAFE" : $"{n} LOST"; Seq.SetObjective($"{(_a != 0 && _f != 0 ? "The bay is quiet" : "Who do you go to?")}   |   {S("ANVIL", _a, _anvilHp)}   |   {S("FERRY, 600 ABOARD", _f, _ferryHp)}"); if (_a == 0 || _f == 0) { Step = 0; return; }
            if (Step == 0) { Step = 1; Story.AnvilFlies = _a == 1; Story.FerrySafe = _f == 1; _quiet = 0f; Score.Play(Mood.Silence); } if (!Radio.HasActiveLine && (_quiet += dt) > 1.2f) Go(7, true);
        }

        public override void CollectMarkers(List<Marker> m) { if (Beat != 3) { if (Beat is 1 or 2 or 4 && _shield != null && !Gm.InCutscene) m.Add(new Marker(_shield.transform.position + Vector3.up * 150f, Palette.LatticeCore, "SHIELD")); return; } if (_a == 0 && _anvil != null) m.Add(new Marker(_anvil.transform.position, new Color(1f, .75f, .35f), $"ANVIL {_anvilHp:0}%", true)); if (_f == 0 && _ferry != null) m.Add(new Marker(_ferry.transform.position + Vector3.up * 40f, new Color(.6f, 1f, .7f), $"FERRY {_ferryHp:0}%", true)); }
    }
}
