using System;
using UnityEngine;

namespace BlockfallSkies
{
    public enum MissionMode
    {
        Cutscene,
        Play,
        Combat
    }

    public struct MissionCheckpoint
    {
        public bool Valid;
        public int BeatIndex;
        public Vector3 PlayerPos;
        public Quaternion PlayerRot;
        public float PlayerSpeed;
        public int ObjectiveHp;
        public float SavedTimer;
    }

    /// <summary>
    /// Reusable timeline sequencer for campaign missions (CUTSCENE -> PLAY -> COMBAT)
    /// with mid-mission checkpoint saving/restoring.
    /// </summary>
    public class MissionSequencer : MonoBehaviour
    {
        public MissionMode CurrentMode { get; private set; } = MissionMode.Play;
        public string ObjectiveText { get; private set; } = string.Empty;
        public float BeatElapsed { get; private set; }
        public int BeatIndex { get; private set; }
        public bool IsRunning { get; private set; }
        public MissionCheckpoint Checkpoint { get; private set; }
        public int Retries { get; set; }

        public event Action<int, MissionMode> OnBeatChanged;

        public void StartMission()
        {
            BeatIndex = 0;
            BeatElapsed = 0f;
            Retries = 0;
            Checkpoint = default;
            IsRunning = true;
            SetBeat(0, MissionMode.Cutscene, "");
        }

        public void StopMission()
        {
            IsRunning = false;
        }

        public void SaveCheckpoint(int beatIndex, Vector3 pos, Quaternion rot, float speed, int objHp, float timer)
        {
            Checkpoint = new MissionCheckpoint
            {
                Valid = true,
                BeatIndex = beatIndex,
                PlayerPos = pos,
                PlayerRot = rot,
                PlayerSpeed = speed,
                ObjectiveHp = objHp,
                SavedTimer = timer
            };
        }

        public void ClearCheckpoint() => Checkpoint = default;

        public void SetBeat(int index, MissionMode mode, string objective)
        {
            BeatIndex = index;
            CurrentMode = mode;
            ObjectiveText = objective;
            BeatElapsed = 0f;

            var player = GameLoopManager.Instance != null ? GameLoopManager.Instance.Player : null;
            if (player != null)
            {
                player.SetMissionPermissions(
                    allowControl: mode != MissionMode.Cutscene,
                    allowWeapons: mode == MissionMode.Combat);
            }

            OnBeatChanged?.Invoke(index, mode);
        }

        public void SetObjective(string objective)
        {
            ObjectiveText = objective;
        }

        private void Update()
        {
            if (IsRunning) BeatElapsed += Time.deltaTime;
        }
    }
}
