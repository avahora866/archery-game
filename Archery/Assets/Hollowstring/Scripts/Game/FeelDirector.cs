using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// The big moments: on a headshot or a kill, time nearly freezes for a split second and the
    /// camera kicks. Kept to those hits so it stays special.
    /// </summary>
    public class FeelDirector : MonoBehaviour
    {
        public float hitStopScale = 0.05f;
        public float hitStopDuration = 0.06f;
        public float shakeAmount = 0.6f;

        /// <summary>True while time is slowed for a hit-stop.</summary>
        public static bool InHitStop { get; private set; }

        ThirdPersonCamera cam;
        float hitStopEnd;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => InHitStop = false;

        public void Init(ThirdPersonCamera playerCamera)
        {
            cam = playerCamera;
        }

        void OnEnable() => Arrow.PlayerHit += OnPlayerHit;

        void OnDisable()
        {
            Arrow.PlayerHit -= OnPlayerHit;
            EndHitStop();
        }

        void OnPlayerHit(PlayerHitInfo info)
        {
            if (!info.headshot && !info.killed) return;

            if (info.headshot) GameAudio.Play2D("headshot", 0.8f);
            if (cam != null) cam.AddShake(shakeAmount);

            InHitStop = true;
            Time.timeScale = hitStopScale;
            hitStopEnd = Time.realtimeSinceStartup + hitStopDuration;
        }

        void Update()
        {
            if (InHitStop && Time.realtimeSinceStartup >= hitStopEnd) EndHitStop();
        }

        void EndHitStop()
        {
            if (!InHitStop) return;
            InHitStop = false;
            Time.timeScale = 1f;
        }
    }
}
