using System;
using UnityEngine;

namespace Hollowstring
{
    public struct DamageInfo
    {
        public float amount;
        public bool isHeadshot;
        /// <summary>Silent damage (poison impact) makes the victim suspicious instead of alerted.</summary>
        public bool silent;
        /// <summary>Ticks from a status effect. Victims don't react to these as new attacks.</summary>
        public bool isDamageOverTime;
        public GameObject source;
        public Vector3 point;
        public Vector3 direction;
    }

    /// <summary>Shared by the player, enemies and target dummies. Fires events on damage and death.</summary>
    public class Health : MonoBehaviour
    {
        [SerializeField] float maxHealth = 100f;

        public float Max => maxHealth;
        public float Current { get; private set; }
        public float Normalized => maxHealth > 0f ? Current / maxHealth : 0f;
        public bool IsDead { get; private set; }
        public float LastDamageTime { get; private set; } = -999f;

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;

        void Awake()
        {
            Current = maxHealth;
        }

        public void SetMax(float value, bool refill = true)
        {
            maxHealth = Mathf.Max(1f, value);
            if (refill) Current = maxHealth;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead || info.amount <= 0f) return;

            Current = Mathf.Max(0f, Current - info.amount);
            LastDamageTime = Time.time;

            // Mark death before notifying, so Damaged listeners can tell a killing blow
            // (a one-shot headshot must not make the victim shout for help).
            bool killed = Current <= 0f;
            if (killed) IsDead = true;

            Damaged?.Invoke(info);
            if (killed) Died?.Invoke(info);
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            Current = Mathf.Min(maxHealth, Current + amount);
        }

        public void ResetHealth()
        {
            IsDead = false;
            Current = maxHealth;
        }
    }
}
