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

        public void StartMission()
        {
            BeatIndex = 0;
            BeatElapsed = 0f;
            Retries = 0;
            Checkpoint = default;
            IsRunning = true;
            SetBeat(0, MissionMode.Cutscene, "");
        }

        /// <summary>Ends the timeline. Also leaves cutscene mode, which would otherwise keep the player invulnerable.</summary>
        public void StopMission()
        {
            IsRunning = false;
            CurrentMode = MissionMode.Play;
        }

        /// <summary>Restarts the timeline after a failure so a restored checkpoint can progress.</summary>
        public void Resume() => IsRunning = true;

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

        public void SetBeat(int index, MissionMode mode, string objective)
        {
            Score.Auto();
            BeatIndex = index;
            CurrentMode = mode;
            ObjectiveText = objective;
            BeatElapsed = 0f;

            var player = GameLoopManager.Instance != null ? GameLoopManager.Instance.Player : null;
            if (player != null)
            {
                player.SetMissionPermissions(
                    control: mode != MissionMode.Cutscene,
                    weapons: mode == MissionMode.Combat);
            }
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
