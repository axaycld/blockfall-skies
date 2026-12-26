using System.Collections.Generic;
using UnityEngine;
using static BlockfallSkies.SpeakerId;

namespace BlockfallSkies
{
    /// <summary>Chapter 6: a duel in a storm that cannot be won, and a long flight home on one wing.</summary>
    public class Mission6Glasswing : StoryMission
    {
        private EnemyCraft _ace; private static readonly Vector3 Sky = new(-600f, 620f, 200f); private bool _down, _missed; private float _still;

        protected override void OnCleanup() { base.OnCleanup(); Unlight(Ptf); }
        protected override void Dress() { Atmosphere.Instance.Set(TimeOfDay.Dusk); Atmosphere.Instance.SetStorm(true); Atmosphere.Instance.SetBlackout(1f, true); Citadels(1f); Fly(new Vector3(-300f, 560f, -2600f), 0f); Lamp(LampSpot); }

        protected override void Enter(int beat)
        {
            switch (beat)
            {
                case 0:
                {
                    Cut("CHAPTER 6: GLASSWING"); _ace = Add(CraftKind.Ace, "GLASSWING", Sky, 340f); KeyLight(_ace.transform); Cam.Orbit(Ptf, new Vector3(160f, 60f, 14f), new Vector3(200f, 30f, 6f), 8f, 52f, 44f, Wipe.Black, 1.2f);
                    float t = Talk((Varga, "Everyone has heard the tape now. Half of Korrin wants to stop. The other half sent her."), (Drenn, "Patchwork Squadron. I am Sefa Drenn. I came alone. Send me the cargo pilot."), (Anvil, "It is a trap. Kite, tell her it is a trap. ...Kite, you are already turning. Of course you are."), (Drenn, "I grew up in Halvet. In the second winter it was nine degrees in my mother's bedroom. Your ministers called that a price."), (Drenn, "So I took your lights. I would do it again. Show me why I should not."));
                    On(1, () => Cam.Ride(_ace.transform, new Vector3(22f, 6f, 34f), new Vector3(10f, 3f, 22f), _ace.transform, 7f, 1f, 50f, 38f)); On(2, () => Cam.Ride(Ptf, new Vector3(-14f, 4f, 26f), new Vector3(-6f, 3f, 17f), Ptf, 6f, 1f)); On(3, () => Cam.Orbit(_ace.transform, new Vector3(190f, 40f, 12f), new Vector3(140f, 26f, 5f), 9f)); On(4, () => Cam.Frame(_ace.transform, new Vector3(20f, 6f, 40f), new Vector3(6f, 4f, 28f), 6f)); Cue(t, () => Go(1, true)); break;
                }
                case 1: Fly(new Vector3(-300f, 560f, -2200f), 0f); Fight(""); Ace(340f); Talk((Anvil, "We are holding back like she asked. I hate it. Break when she breaks!")); break;
                case 2: Fight(""); Ace(300f); Score.Play(Mood.Finale); Talk((Drenn, "There. That turn. Nobody teaches that turn to box haulers."), (Pip, "I looked you up, Kite. Test pilot. Twelve years ago. It says you were thrown out for stealing a plane."), (Drenn, "...Which plane?")); break;
                case 3:
                {
                    Cut(""); Gm.PlayerPlane.Guarded = true; if (_ace == null || !_ace.IsAlive) { ClearTargets(); _ace = Add(CraftKind.Ace, "GLASSWING", Ahead(500f, 0f, 40f), 300f); } _ace.Hostile = false; KeyLight(_ace.transform); KeyLight(Ptf); _ace.Home = Ahead(700f, 0f, 60f); Cam.Orbit(Ptf, new Vector3(40f, 30f, 15f), new Vector3(80f, 24f, 11f), 6f, 50f, 42f); Score.Play(Mood.Silence);
                    Cue(1.4f, () => { Gm.PlayerPlane.Shear(true); Time.timeScale = .35f; }); Cue(2f, () => Time.timeScale = 1f);
                    float t = 2.4f; Cue(t, () =>
                    {
                        float e = Talk((Pip, "Your wing! KITE! Your whole wing is gone!"), (Anvil, "She is behind you. She has you. Kite, get out, get OUT!"), (Drenn, "I have you."), (Drenn, "Twelve years ago, the night of the counting. A plane came over the border with no lights and dropped heaters on Halvet. I was sixteen. I stood on the roof with a torch."), (Drenn, "It rocked its wings at me. I became a pilot because of that plane."), (Drenn, "...Go home. There is a crack in my glass, and nobody has ever put one there. Go home, and come back better."));
                        On(1, () => { _ace.enabled = false; _ace.transform.SetParent(Ptf, false); _ace.transform.localPosition = new Vector3(8f, 11f, -55f); _ace.transform.localRotation = Quaternion.identity; Cam.Ride(Ptf, new Vector3(7f, 3f, 27f), new Vector3(4.5f, 2.5f, 19f), Ptf, 4.5f, 1f); }); On(2, () => { Score.Play(Mood.Grief); Cam.Ride(_ace.transform, new Vector3(9f, 4f, 24f), new Vector3(5f, 2f, 14f), _ace.transform, 13f, 1f, 46f, 32f); }); On(4, () => { _ace.transform.SetParent(null, true); _ace.enabled = true; Cam.Orbit(Ptf, new Vector3(140f, 60f, 16f), new Vector3(190f, 40f, 10f), 14f, 52f, 44f); }); Cue(e, () => Go(4, true));
                    }); break;
                }
                case 4:
                    ClearTargets(); Unlight(Ptf); Fly(new Vector3(-1000f, 520f, 3500f), 167f, 130f); Pl.Landing = true; _down = _missed = false; _still = 0f; Gm.PlayerPlane.Guarded = true; Gm.PlayerPlane.Shear(true); Unarmed(""); Score.Play(Mood.Grief);
                    Talk((Pip, "Hydraulics gone, right wing gone, compass gone. Kite, I cannot see you on anything."), (Anvil, "Kite. Listen to my voice. Forget the instruments. Do you see the bay? Find the bay."), (Noor, "I can hear your engine! You sound sick! We all have our torches out on the roof!"), (Anvil, "There is a lamp at the end of the bay. Small, yellow, ugly. I lit it myself. Fly to it."), (Anvil, "I lit it for my brother. Tonight it is yours. Come on. Come on, come on.")); break;
                case 5:
                {
                    Cut("HIGHWAY NINE"); Vector3 rest = new(6f, World.RunwayY + 1.95f, -1512f); Fly(rest, 180f, 0f); KeyLight(Ptf); if (Gm.PlayerPlane.RightWingRatio > 0f) Gm.PlayerPlane.Shear(true); Wreck(); Vector3 a = new(20f, World.RunwayY, -1506f); Person(a, 250f, "#6A4B2C", "#1C1614", "#5C3A26", true); Person(a + new Vector3(3f, 0f, 2.4f), 235f, "#4C6B8A", "#7A3B1C", "#D9A98A"); // First what is left of the jet: along the torn wing, smoke in the rain. Then the people who waited for it
                    Cam.Move(Ptf.TransformPoint(12f, 1.4f, 11f), Ptf.TransformPoint(9.5f, .9f, 7.5f), Ptf.TransformPoint(2.2f, .4f, -1f), Ptf.TransformPoint(1.6f, .5f, 0f), 5.6f, 46f, 40f, Wipe.Black, 1.6f); Cam.Focus(() => Ptf.TransformPoint(3f, .3f, -1f), 45f); Score.Play(Mood.Home); Cue(5.4f, () => Cam.Move(new Vector3(29f, 8.6f, -1525f), new Vector3(25.5f, 8f, -1517f), new Vector3(10f, 7.8f, -1508f), new Vector3(16f, 7.6f, -1506f), 11f, 50f, 40f, Wipe.Dissolve, 1.3f));
                    float t = 5.6f; Cue(t, () =>
                    {
                        float e = Talk((Pip, "Kite? Kite, say something. Oh. Right. You never do."), (Anvil, "You flew my whole bay on one wing. In that."), (Anvil, "The lamp has been on the whole time, you know."), (Anvil, "...Kite."), (Pip, "You used the name! You never use the name!"), (Anvil, "Go to bed, Pip."));
                        On(2, () => { Cam.Move(LampSpot + new Vector3(-2.6f, 1f, -3f), LampSpot + new Vector3(-1.8f, .8f, -2.2f), LampSpot + Vector3.up * .5f, LampSpot + Vector3.up * .5f, 6f, 44f, 34f); Unlight(Ptf); }); On(4, () => { Cam.Move(new Vector3(-22f, 13f, -1560f), new Vector3(-34f, 34f, -1600f), new Vector3(8f, 8f, -1508f), new Vector3(8f, 20f, -1480f), 8f, 48f, 54f); KeyLight(Ptf); }); Cue(e + .8f, () => { Unlight(Ptf); Complete("CHAPTER 6 COMPLETE: GLASSWING\nYou lost. You came home. Someone finally used your name."); });
                    }); break;
                }
            }
        }

        private void Ace(float hp) { ClearTargets(); _ace = Add(CraftKind.Ace, "GLASSWING", Ahead(1300f, 0f, 60f), hp); _ace.Home = Sky; _ace.Roam = 700f; TargetsReady(); }

        protected override void Run(int beat, float t)
        {
            switch (beat)
            {
                case 1: case 2:
                    Seq.SetObjective(beat == 1 ? "Duel Marshal Drenn" : "Crack the glass"); if (beat == 1 && Step == 0 && t > 14f) { Step = 1; Talk((Drenn, "You flew a box through my first night and never fired a shot. I watched you kick your own cargo at my drones."), (Drenn, "Who were the heaters for, cargo pilot?"), (Noor, "They were for us!")); }
                    if (_ace == null || !_ace.IsAlive) { Go(beat + 1, beat == 1); break; } if (beat == 1 && _ace.Hp < 60f) { Go(2, true); break; } if (beat == 2 && (_ace.Hp < 90f || t > 75f)) Go(3); break;
                case 4:
                {
                    Vector3 p = Ptf.position; float dist = new Vector2(p.x - LampSpot.x, p.z - LampSpot.z).magnitude, toRunway = p.z - World.RunwayZ1; string slow = Pl.ActiveInput switch { InputDeviceType.Gamepad => "LT", InputDeviceType.Touch => "throttle down", _ => "CTRL" };
                    if (Pl.OnGround)
                    {
                        if (!_down) { _down = true; Gm.Shake(.7f); Sfx.Ui(Sfx.Clip.Hit, .9f, .6f); foreach (float x in new[] { -1.8f, 1.8f }) Fx.Smoke(Ptf.TransformPoint(x, -1.7f, -2f), Vector3.up * 2f, 3.4f, 1.4f, new Color(.7f, .72f, .75f, .7f)); Radio.ClearAndPlay(Anvil, "Wheels down! Easy. Easy. Let her roll. Roll to the lamp.", 3.6f); }
                        if (Pl.Speed > 8f && Random.value < 34f * Time.deltaTime) Fx.Sparks(Ptf.TransformPoint(2.4f, -1.6f, -2f), 4, 12f, Pl.Velocity * .6f); Seq.SetObjective("Down on one wing   |   roll to the lamp"); if (Pl.Speed < 1.5f && (_still += Time.deltaTime) > 1.6f) Go(5); break;
                    }
                    // As the wheels come down, a look at them from under the good wing, then back to the player's own view
                    if (Step == 1 && p.y - World.RunwayY < 128f && toRunway < 1100f) { Step = 2; _still = 0f; Cam.Ride(Ptf, new Vector3(-15f, -4.5f, 13f), new Vector3(-17f, -3.5f, 5f), Ptf, 4f, 1f, 48f, 42f, Wipe.Dissolve, .5f); Sfx.Ui(Sfx.Clip.Hit, .5f, .5f); var l = new GameObject("GearLight").AddComponent<Light>(); l.transform.SetParent(Ptf, false); l.transform.localPosition = new Vector3(-7f, -4f, 9f); l.type = LightType.Point; l.range = 26f; l.intensity = 130f; l.color = new Color(1f, .84f, .62f); Destroy(l.gameObject, 3.9f); }
                    if (Step == 2 && (_still += Time.deltaTime) > 3.4f) { Step = 3; _still = 0f; Cam.Chase(); }
                    _down = false; if (Step == 0 && toRunway < 1900f && toRunway > 0f && t > 6f) { Step = 1; Radio.Say(Anvil, "I see you! Gear coming down. Nose on the lights, keep her slow, and let her sink.", 4.6f); }
                    if (!_missed && p.z < World.RunwayZ0 + 300f) { _missed = true; Step = 0; Radio.ClearAndPlay(Anvil, "Too long. Go round again, Kite. The lamp is not going anywhere.", 4f); } if (toRunway > 1500f) _missed = false;
                    Seq.SetObjective(_missed ? "Turn back north and come in again from the bay" : toRunway > 1900f ? $"Hold her level. Fly to the lamp   |   {dist / 1000f:0.0} km" : $"LAND ON HIGHWAY NINE: nose on the runway lights, slow down ({slow}), sink gently   |   {Pl.Speed * 3.6f:0} KM/H   ALT {p.y - World.RunwayY:0} m"); break;
                }
            }
        }

        /// <summary>What the landing left: a burning wing stub with torn plates, a smoking engine, and pieces of her along the runway.</summary>
        private void Wreck()
        {
            var w = new GameObject("Wreck"); w.transform.SetPositionAndRotation(Ptf.position, Ptf.rotation); Props.Add(w); var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var rng = new System.Random(6); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            void Bit(string mat, Vector3 p, Vector3 s, Vector3 r) => Models.AddMesh(w.transform, "Bit", cube, Models.Mat(mat), p, s, true).transform.localRotation = Quaternion.Euler(r);
            for (int i = 0; i < 9; i++) Bit(i % 3 == 0 ? "Metal" : "Dark", new(R(1.7f, 3.3f), R(-.25f, .35f), R(-4f, .8f)), new(R(.5f, 1.5f), R(.12f, .3f), R(.4f, 1.1f)), new(R(-25f, 25f), R(-30f, 30f), R(-50f, 20f)));
            for (int i = 0; i < 7; i++) Bit("Dark", new(R(.9f, 1.6f), R(-.5f, .8f), R(-6f, 3f)), new(R(.2f, .5f), R(.3f, .7f), R(.4f, 1.2f)), Vector3.zero);
            for (int i = 0; i < 16; i++) Bit(i % 4 == 0 ? "Paint" : i % 2 == 0 ? "Metal" : "Dark", new(R(2f, 11f), -1.85f, R(-34f, 7f)), new(R(.3f, 1.4f), .16f, R(.3f, 1.2f)), new(0f, R(0f, 90f), 0f));
            Fx.Burning(Ptf.TransformPoint(3.4f, 1f, -1.6f), 2f, 60f, Ptf); Fx.Burning(Ptf.TransformPoint(1.2f, .9f, -6f), 1.4f, 60f, Ptf);
        }

        public override void CollectMarkers(List<Marker> m) { if (Beat != 4) return; bool near = Ptf.position.z - World.RunwayZ1 < 1900f; m.Add(new Marker(LampSpot + Vector3.up * (near ? 4f : 30f), new Color(1f, .75f, .35f), "THE LAMP", !near)); if (near && !Pl.OnGround) m.Add(new Marker(new Vector3(0f, World.RunwayY, World.RunwayZ1 - 260f), new Color(.6f, 1f, .7f), _missed ? "RUNWAY" : "TOUCH DOWN", true)); }
    }
}
