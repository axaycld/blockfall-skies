using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>Pieces of beaten enemies that can be bolted to the player's jet during a Salvage Run.</summary>
    public enum Part { Engine, Cannon, Armour, Rack, Core, Fins }

    /// <summary>What is fitted right now, and what it does. Empty outside a Salvage Run.</summary>
    public static class Loadout
    {
        public static readonly List<Part> Fitted = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] public static void Clear() => Fitted.Clear();
        public static bool Has(Part p) => Fitted.Contains(p);
        private static float If(Part p, float k) => Has(p) ? k : 1f;
        public static float Speed => If(Part.Engine, 1.2f) * If(Part.Armour, .92f) * If(Part.Rack, .94f);
        public static float Accel => If(Part.Engine, 1.5f);
        public static float Turn => If(Part.Fins, 1.25f) * If(Part.Cannon, .9f);
        public static float Hull => HullOf(Part.Engine) * HullOf(Part.Fins);
        public static float HullOf(Part p) => Has(p) && p is Part.Engine or Part.Fins ? .9f : 1f;
        public static float DamageTaken => If(Part.Armour, .65f);
        /// <summary>Time between enemy missile launches: the core is easy to see.</summary>
        public static float MissileGap => If(Part.Core, .7f);

        public static (string name, string from, string good, string bad) About(Part p) => p switch
        {
            Part.Engine => ("DRONE ENGINES", "from a drone", "Top speed +20%, faster throttle", "Hull -10%"),
            Part.Cannon => ("BOMBER CANNON", "from a bomber", "Slow, heavy rounds: gun damage +40%", "Turning -10%"),
            Part.Armour => ("GUNSHIP PLATES", "from a helicopter", "Damage taken -35%", "Top speed -8%"),
            Part.Rack => ("TWIN MISSILE RACK", "from a bomber", "Fires two missiles at once", "Top speed -6%"),
            Part.Core => ("REBUILDER CORE", "from a rebuilder", "Repairs the hull when you avoid hits for 5 s", "Enemy missiles come sooner"),
            _ => ("ACE FINS", "from an ace", "Turning +25%", "Hull -10%")
        };
        public static CraftKind Source(Part p) => p switch { Part.Engine => CraftKind.Drone, Part.Cannon or Part.Rack => CraftKind.Bomber, Part.Armour => CraftKind.Helicopter, Part.Core => CraftKind.Rebuilder, _ => CraftKind.Ace };
        /// <summary>Four parts from the start; the core after one finished run and the fins after two.</summary>
        public static bool Unlocked(Part p) => p < Part.Core || Story.Number("runs", 0) > p - Part.Core;
    }

    /// <summary>
    /// The replayable mode: three fights and a boss on one hull. After each fight the player bolts on one part from what was
    /// shot down. Fights, light and offers change every run, and every finished run unlocks something or moves the threat level.
    /// </summary>
    public class SalvageRun : MonoBehaviour
    {
        public const int Mode = -1, Fights = 4, MaxThreat = 5;
        private static readonly Vector3 Post = new(-1500f, 640f, -900f), City = new(200f, 500f, 1900f);
        public static SalvageRun Instance { get; private set; }
        public bool On { get; private set; } public int Fight { get; private set; } public List<Part> Offer { get; } = new(); public Part? Picked { get; private set; }
        public static int Threat => Story.Number("threat", 0);
        private float _wait, _mend, _shown, _cycle, _launch, _dead; private int _phase; private GameObject _ship; private EnemyCraft _heart; private readonly HashSet<CraftKind> _met = new(); private int _variant;
        private static GameLoopManager Gm => GameLoopManager.Instance; private static Transform Ptf => Gm.Player.transform;

        private void Awake() => Instance = this;

        public static string Briefing()
        {
            int runs = Story.Number("runs", 0), wins = Story.Number("runwins", 0), best = Story.Number("runbest", 0);
            string next = runs == 0 ? "Finish one run, win or lose, to unlock the REBUILDER CORE." : runs == 1 ? "Finish one more run, win or lose, to unlock the ACE FINS." : "All six parts unlocked.";
            return "Three fights, then a carrier. One jet, and only part of the damage is repaired between fights.\n\nAfter every fight, pick one salvaged part and bolt it on. Every part helps, and every part costs something. You lose them all when the run ends.\n\n" +
                $"{next}\n\nRUNS {runs}   |   WINS {wins}   |   BEST TIME {(best > 0 ? $"{best / 60}:{best % 60:00}" : "-")}\nTHREAT {Threat} of {MaxThreat}: goes up when you win and down when you lose.";
        }

        public void Begin() { Stop(); On = true; Gm.Player.SetCargoHandling(false); Gm.PlayerPlane.BuildFighter(); StartFight(0); }

        public void Stop() { On = false; Fight = 0; Picked = null; Offer.Clear(); Loadout.Clear(); _met.Clear(); ClearShip(); }
        private void ClearShip() { if (_ship != null) Destroy(_ship); _ship = null; _heart = null; }

        // -- Fights -----------------------------------------------------------------------------------
        private EnemyCraft Add(CraftKind kind, string label, Vector3 pos, float hp, Transform parent = null)
        {
            var e = EnemyCraft.Spawn(kind, label, pos, hp * (1f + .12f * Threat), parent); Gm.Targets.Add(e); if (parent == null) _met.Add(kind); return e;
        }

        private void Group(CraftKind kind, string name, int n, Vector3 at, float hp, float spread = 420f)
        {
            for (int i = 0; i < n; i++) { float a = (i + .3f) * Mathf.PI * 2f / n; var e = Add(kind, n > 1 ? $"{name} {i + 1}" : name, at + new Vector3(Mathf.Cos(a) * spread, i % 3 * 50f, Mathf.Sin(a) * spread), hp); e.Home = at; e.Roam = 900f; if (kind == CraftKind.Bomber) e.Destination = City + new Vector3(i % 2 == 0 ? 1500f : -1500f, 60f + 70f * i, -500f); }
        }

        private void StartFight(int n)
        {
            Fight = n; Picked = null; Offer.Clear(); _met.Clear(); _wait = 0f; _phase = 0; _variant = Random.Range(0, 2); foreach (var t in Gm.Targets) if (t != null) Destroy(t.gameObject); Gm.Targets.Clear(); Gm.Player.ClearTarget(); ClearShip(); Fx.ClearAll(); Destruction.Restore();
            var sky = Atmosphere.Instance; sky.Set(n switch { 0 => _variant == 0 ? TimeOfDay.Day : TimeOfDay.Dawn, 1 => TimeOfDay.Dusk, 2 => TimeOfDay.Night, _ => TimeOfDay.Dawn }); if (n == 2 && _variant == 1) sky.SetStorm(true); foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetAlert(n < 3 ? 0f : 1f);
            Gm.SetChoosing(false); Gm.Player.SetMissionPermissions(true, true); if (n < 3) Gm.Player.ResetFlight(new Vector3(-300f, 480f, -900f), Quaternion.Euler(0f, 8f, 0f)); else Gm.Player.ResetFlight(new Vector3(-300f, 620f, -3600f), Quaternion.Euler(0f, -20f, 0f)); CameraRig.Instance.Chase(); Score.Auto();
            string line; switch (n)
            {
                case 0: if (_variant == 0) { Group(CraftKind.Drone, "DRONE", 4, City, 30f); line = "Four drones over the city. Shoot them down and see what falls out."; } else { Group(CraftKind.Drone, "DRONE", 2, City, 30f); Group(CraftKind.Helicopter, "GUNSHIP", 2, new Vector3(-400f, 330f, 600f), 45f, 260f); line = "Two drones and two gunships. Those gunships have lovely thick doors."; } break;
                case 1: if (_variant == 0) { Group(CraftKind.Bomber, "BOMBER", 2, City + Vector3.forward * 500f, 120f); Group(CraftKind.Drone, "DRONE", 3, City, 32f); line = "Bombers, with drones for company. I could do a lot with a bomber."; } else { Group(CraftKind.Bomber, "BOMBER", 1, City + Vector3.forward * 500f, 120f); Group(CraftKind.Helicopter, "GUNSHIP", 3, new Vector3(-400f, 330f, 600f), 45f, 320f); Group(CraftKind.Drone, "DRONE", 1, City, 32f); line = "One bomber, three gunships, one drone. Take your pick."; } break;
                case 2: if (_variant == 0) { Group(CraftKind.Rebuilder, "REBUILDER", 2, City + Vector3.forward * 300f, 45f); Group(CraftKind.Drone, "DRONE", 3, City, 32f); line = "Rebuilders. Break the plates, then hit the core before they close."; } else { Group(CraftKind.Ace, "ACE", 1, City + Vector3.forward * 600f, 110f); Group(CraftKind.Rebuilder, "REBUILDER", 1, City, 45f); Group(CraftKind.Drone, "DRONE", 1, City, 32f); line = "There is an ace in that storm. Guns work better than missiles on those."; } break;
                default: SpawnCarrier(); line = "That is a carrier. Kill the deck guns, then the light in the middle."; break;
            }
            Gm.Player.CycleTarget(Gm.Targets); Gm.Toast(n < 3 ? $"FIGHT {n + 1} OF {Fights}" : "LAST FIGHT: THE CARRIER"); DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, line, 4.5f);
        }

        private void SpawnCarrier()
        {
            _ship = new GameObject("RunCarrier"); _ship.transform.SetPositionAndRotation(Post, Quaternion.Euler(0f, 70f, 0f)); Models.Spawn("Korrin_Carrier", _ship.transform, Livery.Korrin); _launch = 16f; _cycle = 0f; int i = 0;
            foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -110f, 130f }) Add(CraftKind.ShipPart, $"DECK GUN {++i}", new Vector3(s * 78f, 42f, z), 70f, _ship.transform);
        }

        // -- Flow -------------------------------------------------------------------------------------
        private int Left() { int n = 0; foreach (var t in Gm.Targets) if (t != null && t.IsAlive && !t.IsSide) n++; return n; }

        public string Objective()
        {
            string head = $"FIGHT {Fight + 1}/{Fights}   |   "; if (Fight < 3) return head + (Left() > 0 ? $"{Left()} contact{(Left() == 1 ? "" : "s")} left" : "Clear. Salvage coming down.");
            if (_phase == 0) return head + $"Destroy the deck guns   |   {Left()} left"; if (_phase == 2) return head + "She is going down"; bool open = _cycle < 16f; return head + (open ? $"HIT THE HEART WHILE IT IS OPEN   |   closes in {16f - _cycle:0}" : $"The heart is armoured   |   opens in {24f - _cycle:0}");
        }

        private void Update()
        {
            if (!On) return; float dt = Time.deltaTime; if (_ship != null) MoveShip(dt);
            if (Gm.State == LoopState.Choosing) { _shown += dt; if (Picked.HasValue && (_wait -= dt) <= 0f) StartFight(Fight + 1); return; }
            if (Gm.State != LoopState.Playing) return; if (Loadout.Has(Part.Core) && (_mend += dt) > 1f) { _mend = 0f; if (Time.time - Gm.PlayerPlane.LastHitTime > 5f) Gm.PlayerPlane.Repair(.4f); }
            foreach (var t in Gm.Targets) if (t != null && t.IsAlive && t.Kind == CraftKind.Bomber && t.Destination.HasValue && (t.Destination.Value - t.transform.position).sqrMagnitude < 250000f) { Vector3 d = t.Destination.Value; t.Destination = new Vector3(2f * City.x - d.x, d.y, 2f * City.z - d.z); }
            if (Fight == 3) { Carrier(dt); return; }
            if (Left() > 0) { _wait = 0f; return; } if ((_wait += dt) > 2.2f) OpenOffer();
        }

        private void MoveShip(float dt)
        {
            if (_phase < 2) { _ship.transform.position = Post + new Vector3(Mathf.Sin(Time.time * .04f) * 160f, Mathf.Sin(Time.time * .2f) * 6f, 0f); return; }
            if (_ship.transform.position.y < -80f) return; _ship.transform.position += Vector3.down * (26f * dt); _ship.transform.Rotate(1.1f * dt, 0f, 1.6f * dt); if (Random.value < 3f * dt) Fx.Explosion(_ship.transform.TransformPoint(Random.Range(-90f, 90f), Random.Range(-10f, 40f), Random.Range(-260f, 260f)), Random.Range(26f, 48f));
        }

        private void Carrier(float dt)
        {
            if (_phase < 2 && (_launch -= dt) <= 0f) { _launch = 26f; int n = 0; foreach (var e in Gm.Targets) if (e != null && e.IsAlive && e.Kind == CraftKind.Drone) n++; for (; n < 2; n++) { var d = Add(CraftKind.Drone, "LAUNCHED DRONE", Vector3.zero, 24f); d.IsSide = true; d.transform.position = _ship.transform.TransformPoint((n - .5f) * 90f, 60f, 300f); d.Home = Post + Vector3.up * 120f; } }
            switch (_phase)
            {
                case 0:
                    if (Left() > 0) return; _phase = 1; _heart = Add(CraftKind.Node, "CARRIER HEART", Vector3.zero, 620f, _ship.transform); _heart.Resize(36f); Gm.Player.CycleTarget(new List<EnemyCraft> { _heart }); Gm.PlayerPlane.Repair(4f); Score.Play(Mood.Finale); DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Guns are gone and it is opening up. Hit the light!", 3.5f); break;
                case 1:
                    _cycle = Mathf.Repeat(_cycle + dt, 24f); bool open = _cycle < 16f; if (_heart != null && _heart.IsAlive) { if (_heart.Armoured == open) { _heart.Armoured = !open; if (open) Fx.Energy(_heart.transform.position, 40f); DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, open ? "Open again! Hit the light!" : "It is closing. Break off and wait.", 2.8f); } return; }
                    _phase = 2; _dead = 4f; Gm.PlayerPlane.Guarded = true; Missile.ClearAll(); Fx.Explosion(_ship.transform.position, 90f); Fx.Energy(_ship.transform.position, 90f); Gm.Shake(1f); foreach (var t in Gm.Targets) if (t != null) t.Withdraw(); DialogueSystem.Instance.ClearAndPlay(SpeakerId.Anvil, "Ha! Beaten to death with its own spare parts.", 3.5f); break;
                default: if ((_dead -= dt) <= 0f) Finish(true); break;
            }
        }

        private void OpenOffer()
        {
            _shown = 0f; Offer.Clear(); var pool = new List<(Part p, float order)>(); foreach (Part p in System.Enum.GetValues(typeof(Part))) if (Loadout.Unlocked(p) && !Loadout.Has(p)) pool.Add((p, Random.value - (_met.Contains(Loadout.Source(p)) ? 1f : 0f)));
            pool.Sort((a, b) => a.order.CompareTo(b.order)); for (int i = 0; i < Mathf.Min(3, pool.Count); i++) Offer.Add(pool[i].p);
            Missile.ClearAll(); Guns.Clear(); Gm.SetChoosing(true); CameraRig.Instance.Orbit(Ptf, new Vector3(150f, 36f, 9f), new Vector3(215f, 33f, 11f), 14f, 50f, 46f); Score.Play(Mood.Home); DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, "Got some good bits out of that. One will fit. Which one?", 4f);
        }

        public void Pick(int i)
        {
            if (_shown < .8f) return;      // the fire button is also the confirm button on a gamepad
            if (Gm.State != LoopState.Choosing || Picked.HasValue || i < 0 || i >= Offer.Count) return; Picked = Offer[i]; Loadout.Fitted.Add(Offer[i]); _wait = 3.4f;
            Gm.PlayerPlane.Repair(Gm.PlayerPlane.MaxHull * .35f); Gm.PlayerPlane.Fit(Offer[i], true); Sfx.Ui(Sfx.Clip.Assemble, .8f); CameraRig.Instance.Orbit(Ptf, new Vector3(205f, 22f, 7f), new Vector3(165f, 18f, 5f), 4f, 46f, 42f, Wipe.Glide, 1f);
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, Offer[i] switch { Part.Engine => "Drone engines on. Mind your eyebrows.", Part.Cannon => "That cannon weighs more than I do.", Part.Armour => "Gunship doors, bolted to your doors.", Part.Rack => "Two missiles for the price of two missiles.", Part.Core => "It is humming. I think it likes you.", _ => "Ace fins. Try not to act like one." }, 3.2f);
        }

        /// <summary>Ends the run, moves the threat level and names anything unlocked.</summary>
        public void Finish(bool won)
        {
            if (!On) return; int runs = Story.Number("runs", 0) + 1, time = Mathf.RoundToInt(Gm.MissionTimer), best = Story.Number("runbest", 0), was = Threat; Story.SetNumber("runs", runs); Story.SetNumber("threat", Mathf.Clamp(was + (won ? 1 : -1), 0, MaxThreat)); bool record = won && (best == 0 || time < best); if (won) Story.SetNumber("runwins", Story.Number("runwins", 0) + 1); if (record) Story.SetNumber("runbest", time);
            string parts = Loadout.Fitted.Count == 0 ? "no parts yet" : string.Join(", ", Loadout.Fitted.ConvertAll(p => Loadout.About(p).name)), extra = runs == 1 ? "NEW PART UNLOCKED: REBUILDER CORE" : runs == 2 ? "NEW PART UNLOCKED: ACE FINS" : record ? "NEW BEST TIME" : $"THREAT {was} > {Threat}";
            On = false; Gm.EndRun(won, $"{(won ? "The carrier is scrap." : $"{(Gm.Player.CrashedInto != null ? $"You flew into {Gm.Player.CrashedInto}" : "Shot down")} in fight {Fight + 1} of {Fights}.")}\nJet: {parts}\n<color=#FFD36B>{extra}</color>");
        }
    }
}
