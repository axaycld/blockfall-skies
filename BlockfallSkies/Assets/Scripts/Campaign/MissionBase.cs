using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>A point of interest shown on the HUD and radar.</summary>
    public readonly struct Marker { public readonly Vector3 Pos; public readonly Color Colour; public readonly string Label; public readonly bool Guide; public Marker(Vector3 p, Color c, string label = "", bool guide = false) { Pos = p; Colour = c; Label = label; Guide = guide; } }

    /// <summary>Shared lifecycle for campaign missions: only ticks while playing, and always cleans up what it spawned.</summary>
    public abstract class MissionBase : MonoBehaviour
    {
        protected MissionSequencer Seq; protected bool Active; protected int Step;
        protected readonly List<GameObject> Props = new(); protected readonly List<Wingman> Wingmen = new();
        protected static GameLoopManager Gm => GameLoopManager.Instance; protected static FlightController Pl => Gm.Player; protected static Transform Ptf => Gm.Player.transform; protected static CameraRig Cam => CameraRig.Instance; protected static DialogueSystem Radio => DialogueSystem.Instance;

        public void Begin(MissionSequencer seq) { Cleanup(); Seq = seq; Active = true; Step = 0; seq.StartMission(); OnBegin(); }
        public void Restore(MissionCheckpoint cp)
        {
            ClearTargets(); Active = true; Step = 0; Cam.Chase(); Gm.MissionTimer = cp.SavedTimer; Gm.RadarDetectionPct = 0f; Pl.ResetFlight(cp.PlayerPos + Vector3.up * 20f, Quaternion.Euler(0f, cp.PlayerRot.eulerAngles.y, 0f)); Seq.Resume(); OnRestore(cp);
        }
        public void Cleanup() { Active = false; OnCleanup(); foreach (var p in Props) if (p != null) Destroy(p); Props.Clear(); foreach (var w in Wingmen) if (w != null) Destroy(w.gameObject); Wingmen.Clear(); ClearTargets(); }
        protected abstract void OnBegin(); protected abstract void OnRestore(MissionCheckpoint cp); protected abstract void Tick(); protected virtual void OnCleanup() { }
        public virtual void CollectMarkers(List<Marker> into) { }

        private void Update() { if (Active && Seq != null && Seq.IsRunning && Gm.State == LoopState.Playing) Tick(); }

        protected void Checkpoint(int beat, int hp = 0) { Seq.SaveCheckpoint(beat, Ptf.position, Ptf.rotation, Pl.Speed, hp, Gm.MissionTimer); Gm.TriggerCheckpointToast(); }
        protected void Complete(string s) { Active = false; Seq.StopMission(); Gm.CompleteCampaignMission(s); }
        protected void Fail(string s) { Active = false; Seq.StopMission(); Gm.FailCampaignMission(s); }
        protected void ClearTargets() { foreach (var t in Gm.Targets) if (t != null) Destroy(t.gameObject); Gm.Targets.Clear(); if (Pl != null) Pl.ClearTarget(); }
        protected EnemyCraft Add(CraftKind kind, string label, Vector3 pos, float hp, bool side = false, Transform parent = null) { var e = EnemyCraft.Spawn(kind, label, pos, hp, parent); e.IsSide = side; Gm.Targets.Add(e); return e; }
        protected void TargetsReady() => Pl.CycleTarget(Gm.Targets);
        protected int Alive() { int n = 0; foreach (var t in Gm.Targets) if (t != null && t.IsAlive && !t.IsSide) n++; return n; }
        protected void AddWingmen(params (string name, Vector3 slot)[] list) { foreach (var w in Wingmen) if (w != null) Destroy(w.gameObject); Wingmen.Clear(); foreach (var (n, s) in list) Wingmen.Add(Wingman.Spawn(n, s)); }
    }
}
