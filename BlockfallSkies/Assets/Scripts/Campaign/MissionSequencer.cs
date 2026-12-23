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

    /// <summary>
    /// Reusable timeline sequencer for campaign missions (CUTSCENE -> PLAY -> COMBAT).
    /// Controls player lock/weapons state and drives objective text.
    /// </summary>
    public class MissionSequencer : MonoBehaviour
    {
        public MissionMode CurrentMode { get; private set; } = MissionMode.Play;
        public string ObjectiveText { get; private set; } = string.Empty;
        public float BeatElapsed { get; private set; }
        public int BeatIndex { get; private set; }
        public bool IsRunning { get; private set; }

        public event Action<int, MissionMode> OnBeatChanged;

        public void StartMission()
        {
            BeatIndex = 0;
            BeatElapsed = 0f;
            IsRunning = true;
            SetBeat(0, MissionMode.Cutscene, "");
        }

        public void StopMission()
        {
            IsRunning = false;
        }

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
