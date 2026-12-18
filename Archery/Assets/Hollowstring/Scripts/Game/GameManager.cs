using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hollowstring
{
    /// <summary>Run state: objective, detection, kills, messages, death and restart.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public static bool PlayerIsDead => Instance != null && Instance.playerHealth != null && Instance.playerHealth.IsDead;

        public float restartDelayAfterDeath = 5f;

        public PlayerMovement Player { get; private set; }
        public PlayerInputHandler Input { get; private set; }
        public bool ObjectiveComplete { get; private set; }
        public bool WasDetected { get; private set; }
        public int Kills { get; private set; }
        public int Alerts { get; private set; }
        public float RunTime => (ObjectiveComplete ? endTime : Time.time) - startTime;
        public bool ShowHelp { get; private set; } = true;
        public bool ShowDebug { get; private set; }
        public string Message => Time.time < messageUntil ? message : null;
        public float DeathTime { get; private set; } = -1f;

        Health playerHealth;
        float startTime;
        float endTime;
        string message;
        float messageUntil;
        float helpAutoHideAt;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Init(PlayerMovement player, Health health, PlayerInputHandler input)
        {
            Player = player;
            playerHealth = health;
            Input = input;
            startTime = Time.time;
            helpAutoHideAt = Time.time + 12f;
            playerHealth.Died += _ =>
            {
                DeathTime = Time.time;
                ShowMessage("You died", restartDelayAfterDeath);
            };
            ShowMessage("Reach the relic on the keep roof. Scout from the cliff first.", 6f);
        }

        void Update()
        {
            if (Input == null) return;

            if (Input.RestartPressed) Restart();
            if (Input.HelpPressed) { ShowHelp = !ShowHelp; helpAutoHideAt = -1f; }
            if (Input.DebugTogglePressed) ShowDebug = !ShowDebug;
            if (helpAutoHideAt > 0f && Time.time > helpAutoHideAt) { ShowHelp = false; helpAutoHideAt = -1f; }

            if (DeathTime > 0f && Time.time - DeathTime > restartDelayAfterDeath) Restart();
        }

        public void ShowMessage(string text, float duration)
        {
            message = text;
            messageUntil = Time.time + duration;
        }

        public void ReportAlert(EnemyBrain enemy)
        {
            Alerts++;
            if (!WasDetected && !ObjectiveComplete)
            {
                WasDetected = true;
                ShowMessage("Spotted! Break line of sight, hide, or fight.", 3f);
            }
        }

        public void ReportKill(EnemyBrain enemy)
        {
            Kills++;
        }

        public void CompleteObjective()
        {
            if (ObjectiveComplete) return;
            ObjectiveComplete = true;
            endTime = Time.time;
            string how = WasDetected ? "Spotted along the way." : "Undetected! Bonus loot.";
            ShowMessage($"Relic stolen in {RunTime:0.0}s. {how}  Press {(Input != null && Input.UsingGamepad ? "Back" : "R")} to run it again.", 30f);
        }

        public void Restart()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0)
            {
                SceneManager.LoadScene(scene.buildIndex);
                return;
            }
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.name);
#endif
        }
    }
}
