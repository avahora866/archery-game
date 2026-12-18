using System.Collections.Generic;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Vision cone plus a line-of-sight raycast that fills a detection meter. The meter fills faster
    /// when the player is close and visible, slower in peripheral vision or when the player is well above.
    /// </summary>
    public class EnemyPerception : MonoBehaviour
    {
        [Header("Vision")]
        public float viewDistance = 24f;
        public float viewAngle = 110f;
        [Tooltip("Inside this radius the enemy notices you even behind them.")]
        public float closeSenseRadius = 2f;
        public float eyeHeight = 1.6f;

        [Header("Detection meter (0..1)")]
        public float detectionRate = 1.2f;
        public float decayRate = 0.15f;
        [Tooltip("Rises after each search so enemies stay more watchful.")]
        public float watchfulness = 1f;
        public float heightAdvantage = 2.5f;
        public float heightAdvantageMultiplier = 0.5f;

        public float Meter { get; set; }
        public bool CanSeePlayer { get; private set; }
        public Vector3 LastSeenPosition { get; private set; }
        public Vector3 EyePosition => transform.position + Vector3.up * eyeHeight;

        readonly HashSet<EnemyBrain> reportedCorpses = new HashSet<EnemyBrain>();

        /// <summary>Updates sight and the meter. Returns a newly spotted corpse, if any.</summary>
        public EnemyBrain Tick(float dt, PlayerMovement player, StealthVisibility visibility, float meterMultiplier, bool decay)
        {
            CanSeePlayer = false;

            if (player != null && !GameManager.PlayerIsDead)
            {
                Vector3 chest = player.transform.position + Vector3.up * 1.0f;
                Vector3 head = player.transform.position + Vector3.up * (player.Controller.height - 0.15f);
                Vector3 toPlayer = chest - EyePosition;
                float distance = toPlayer.magnitude;

                if (distance <= viewDistance)
                {
                    float angle = Vector3.Angle(transform.forward, toPlayer);
                    bool inCone = angle <= viewAngle * 0.5f || distance <= closeSenseRadius;

                    if (inCone && (HasLineOfSight(chest) || HasLineOfSight(head)))
                    {
                        CanSeePlayer = true;
                        LastSeenPosition = player.transform.position;

                        float closeness = 1f - distance / viewDistance;
                        float rate = detectionRate * Mathf.Lerp(0.2f, 2.2f, closeness * closeness);
                        rate *= visibility != null ? visibility.Visibility : 1f;
                        if (angle > 35f && distance > closeSenseRadius) rate *= 0.5f;   // peripheral vision
                        if (player.transform.position.y - transform.position.y > heightAdvantage) rate *= heightAdvantageMultiplier;
                        rate *= watchfulness * meterMultiplier;
                        Meter = Mathf.Min(1f, Meter + rate * dt);
                    }
                }
            }

            if (!CanSeePlayer && decay)
                Meter = Mathf.Max(0f, Meter - decayRate * dt);

            return SpotCorpse();
        }

        public bool HasLineOfSight(Vector3 target)
        {
            return !Physics.Linecast(EyePosition, target, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        EnemyBrain SpotCorpse()
        {
            foreach (var other in EnemyBrain.All)
            {
                if (other == null || !other.IsDead || reportedCorpses.Contains(other)) continue;
                Vector3 body = other.transform.position + Vector3.up * 0.3f;
                Vector3 to = body - EyePosition;
                if (to.magnitude > viewDistance * 0.75f) continue;
                if (Vector3.Angle(transform.forward, to) > viewAngle * 0.5f) continue;
                if (!HasLineOfSight(body)) continue;

                reportedCorpses.Add(other);
                return other;
            }
            return null;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Vector3 eye = EyePosition;
            Quaternion left = Quaternion.AngleAxis(-viewAngle * 0.5f, Vector3.up);
            Quaternion right = Quaternion.AngleAxis(viewAngle * 0.5f, Vector3.up);
            Gizmos.DrawLine(eye, eye + left * transform.forward * viewDistance);
            Gizmos.DrawLine(eye, eye + right * transform.forward * viewDistance);
            Gizmos.DrawWireSphere(transform.position, closeSenseRadius);
        }
    }
}
