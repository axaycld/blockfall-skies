using System.Collections.Generic;
using UnityEngine;
using static BlockfallSkies.SpeakerId;

namespace BlockfallSkies
{
    /// <summary>Chapter 6: a duel in a storm that cannot be won, and a long flight home on one wing.</summary>
    public class Mission6Glasswing : StoryMission
    {
        private EnemyCraft _ace; private static readonly Vector3 Sky = new(-600f, 620f, 200f);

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
                    ClearTargets(); Unlight(Ptf); Fly(new Vector3(-1500f, 520f, 2300f), 150f, 130f); Gm.PlayerPlane.Guarded = true; Gm.PlayerPlane.Shear(true); Unarmed(""); Score.Play(Mood.Grief);
                    Talk((Pip, "Hydraulics gone, right wing gone, compass gone. Kite, I cannot see you on anything."), (Anvil, "Kite. Listen to my voice. Forget the instruments. Do you see the bay? Find the bay."), (Noor, "I can hear your engine! You sound sick! We all have our torches out on the roof!"), (Anvil, "There is a lamp at the end of the bay. Small, yellow, ugly. I lit it myself. Fly to it."), (Anvil, "I lit it for my brother. Tonight it is yours. Come on. Come on, come on.")); break;
                case 5:
                {
                    Cut("HIGHWAY NINE"); Vector3 rest = new(6f, World.RunwayY + 1.95f, -1512f); Fly(rest, 0f, 0f); KeyLight(Ptf); Gm.PlayerPlane.Shear(true); Vector3 a = new(20f, World.RunwayY, -1506f); Person(a, 250f, "#6A4B2C", "#1C1614", "#5C3A26", true); Person(a + new Vector3(3f, 0f, 2.4f), 235f, "#4C6B8A", "#7A3B1C", "#D9A98A"); Cam.Move(new Vector3(28f, 8.6f, -1524f), new Vector3(24.5f, 8f, -1516f), new Vector3(10f, 7.8f, -1508f), new Vector3(16f, 7.6f, -1506f), 11f, 50f, 40f, Wipe.Black, 1.6f); Score.Play(Mood.Home);
                    float t = 2.2f; Cue(t, () =>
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
                case 4: { Vector3 d = LampSpot - Ptf.position; float dist = new Vector2(d.x, d.z).magnitude; Seq.SetObjective($"Hold her level. Fly to the lamp   |   {dist / 1000f:0.0} km"); if (dist < 420f || (dist < 900f && t > 45f)) Go(5); break; }
            }
        }

        public override void CollectMarkers(List<Marker> m) { if (Beat == 4) m.Add(new Marker(LampSpot + Vector3.up * 30f, new Color(1f, .75f, .35f), "THE LAMP", true)); }
    }
}
