using UnityEngine;

namespace Hollowstring
{
    /// <summary>Damage over time. A poison kill is silent and delayed.</summary>
    public class PoisonEffect : StatusEffect
    {
        const float TickInterval = 0.5f;

        float damagePerSecond;
        float tickTimer;
        GameObject source;

        public static PoisonEffect Apply(Health target, float damagePerSecond, float duration, GameObject source)
        {
            if (target == null || target.IsDead) return null;

            var effect = target.GetComponent<PoisonEffect>();
            if (effect == null) effect = target.gameObject.AddComponent<PoisonEffect>();

            // Re-applying refreshes the duration and keeps the stronger poison.
            effect.damagePerSecond = Mathf.Max(effect.damagePerSecond, damagePerSecond);
            effect.Remaining = Mathf.Max(effect.Remaining, duration);
            effect.source = source;
            return effect;
        }

        protected override void Tick(float deltaTime)
        {
            tickTimer += deltaTime;
            while (tickTimer >= TickInterval && !health.IsDead)
            {
                tickTimer -= TickInterval;
                health.TakeDamage(new DamageInfo
                {
                    amount = damagePerSecond * TickInterval,
                    silent = true,
                    isDamageOverTime = true,
                    source = source,
                    point = transform.position + Vector3.up * 1.5f
                });
            }
        }
    }
}
