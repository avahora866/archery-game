using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Works out how visible the player is, from 0 (invisible) to 1 (fully exposed), from stance,
    /// movement speed, cover (tall grass) and whether they are standing in shadow.
    /// </summary>
    [RequireComponent(typeof(PlayerMovement))]
    public class StealthVisibility : MonoBehaviour
    {
        [Header("Stance")]
        public float crouchMultiplier = 0.5f;
        public float climbingMultiplier = 0.85f;
        public float hangingMultiplier = 0.6f;

        [Header("Movement (still to sprinting)")]
        public float stillMultiplier = 0.8f;
        public float sprintMultiplier = 1.25f;

        [Header("Cover and light")]
        public float grassCrouchedMultiplier = 0.25f;
        public float grassStandingMultiplier = 0.7f;
        public float shadowMultiplier = 0.65f;
        [Tooltip("Hook for a light-level system later (torches, day and night). 1 = daylight.")]
        public float ambientLightMultiplier = 1f;

        public float Visibility { get; private set; } = 1f;
        public bool InGrass { get; private set; }
        public bool InShadow { get; private set; }

        PlayerMovement move;
        Light sun;
        float shadowTimer;

        void Awake()
        {
            move = GetComponent<PlayerMovement>();
        }

        void Start()
        {
            sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Directional) { sun = l; break; }
                }
            }
        }

        void Update()
        {
            float target = ComputeTarget();
            Visibility = Mathf.MoveTowards(Visibility, target, 2.5f * Time.deltaTime);
        }

        float ComputeTarget()
        {
            float v = 1f;

            switch (move.State)
            {
                case MovementState.Crouching: v *= crouchMultiplier; break;
                case MovementState.Climbing:
                case MovementState.Ladder:
                case MovementState.Rope: v *= climbingMultiplier; break;
                case MovementState.Hanging: v *= hangingMultiplier; break;
            }

            float speed01 = Mathf.Clamp01(move.HorizontalSpeed / Mathf.Max(0.1f, move.sprintSpeed));
            v *= Mathf.Lerp(stillMultiplier, sprintMultiplier, speed01);

            InGrass = TallGrass.IsInGrass(transform.position + Vector3.up * 0.3f);
            if (InGrass) v *= move.IsCrouching ? grassCrouchedMultiplier : grassStandingMultiplier;

            shadowTimer -= Time.deltaTime;
            if (shadowTimer <= 0f)
            {
                shadowTimer = 0.2f;
                InShadow = sun != null && Physics.Raycast(transform.position + Vector3.up * 1f, -sun.transform.forward, 200f,
                    GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
            }
            if (InShadow) v *= shadowMultiplier;

            v *= ambientLightMultiplier;
            return Mathf.Clamp01(v);
        }
    }
}
