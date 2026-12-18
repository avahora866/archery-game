using System.Collections.Generic;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Stealth cues you can hear: a low tone that swells as any enemy's detection meter fills,
    /// and a sting when an enemy spots you.
    /// </summary>
    public class StealthAudio : MonoBehaviour
    {
        public float maxTensionVolume = 0.5f;
        [Tooltip("How fast the tension follows the meter, in full swings per second.")]
        public float tensionResponse = 2.5f;
        public float stingCooldown = 4f;

        /// <summary>0 to 1: the fullest detection meter among living enemies that haven't spotted you, smoothed.</summary>
        public float TensionLevel { get; private set; }
        public float TensionVolume => tension != null ? tension.volume : 0f;
        /// <summary>How many spotted stings have played (for checks and tuning).</summary>
        public int StingCount { get; private set; }

        readonly HashSet<EnemyBrain> alerted = new HashSet<EnemyBrain>();
        AudioSource tension;
        float lastSting = -999f;

        void Start()
        {
            tension = gameObject.AddComponent<AudioSource>();
            tension.clip = GameAudio.Get("detect_tension");
            tension.loop = true;
            tension.playOnAwake = false;
            tension.spatialBlend = 0f;
            tension.volume = 0f;
        }

        void Update()
        {
            float target = 0f;
            bool newlyAlerted = false;

            foreach (var enemy in EnemyBrain.All)
            {
                if (enemy == null || enemy.IsDead)
                {
                    alerted.Remove(enemy);
                    continue;
                }

                if (enemy.State == AwarenessState.Alerted)
                {
                    if (alerted.Add(enemy)) newlyAlerted = true;
                }
                else
                {
                    alerted.Remove(enemy);
                    target = Mathf.Max(target, Mathf.Clamp01(enemy.Meter));
                }
            }

            if (newlyAlerted && Time.unscaledTime - lastSting >= stingCooldown)
            {
                lastSting = Time.unscaledTime;
                StingCount++;
                GameAudio.Play2D("spotted_sting", 0.7f);
            }

            TensionLevel = Mathf.MoveTowards(TensionLevel, target, tensionResponse * Time.unscaledDeltaTime);
            UpdateTensionSource();
        }

        void UpdateTensionSource()
        {
            if (tension == null || tension.clip == null) return;

            bool audible = TensionLevel > 0.05f;
            tension.volume = audible ? maxTensionVolume * TensionLevel : 0f;
            tension.pitch = 0.9f + 0.3f * TensionLevel;
            if (audible && !tension.isPlaying) tension.Play();
            else if (!audible && tension.isPlaying) tension.Stop();
        }
    }
}
