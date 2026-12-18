using UnityEngine;

namespace Hollowstring
{
    /// <summary>Base for timed effects that live on anything with a <see cref="Health"/>.</summary>
    [RequireComponent(typeof(Health))]
    public abstract class StatusEffect : MonoBehaviour
    {
        protected Health health;
        public float Remaining { get; protected set; }

        protected virtual void Awake()
        {
            health = GetComponent<Health>();
        }

        protected virtual void Update()
        {
            if (health == null || health.IsDead)
            {
                Destroy(this);
                return;
            }

            Remaining -= Time.deltaTime;
            Tick(Time.deltaTime);
            if (Remaining <= 0f) Destroy(this);
        }

        protected abstract void Tick(float deltaTime);
    }
}
