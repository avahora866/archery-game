using System.Collections;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>A training dummy: takes damage, falls over when "killed", then stands back up.</summary>
    [RequireComponent(typeof(Health))]
    public class TargetDummy : MonoBehaviour
    {
        public Transform visualRoot;
        public float resetDelay = 2f;

        [Tooltip("How far the dummy rocks back when hit, in degrees.")]
        public float wobbleAngle = 7f;

        Health health;
        Coroutine wobble;
        Quaternion restRotation;
        bool restCaptured;
        bool falling;

        void Awake()
        {
            health = GetComponent<Health>();
            health.Died += OnDied;
            health.Damaged += OnDamaged;
        }

        void OnDestroy()
        {
            if (health == null) return;
            health.Died -= OnDied;
            health.Damaged -= OnDamaged;
        }

        void OnDamaged(DamageInfo info)
        {
            if (info.isDamageOverTime || health.IsDead || falling) return;
            Transform root = visualRoot != null ? visualRoot : transform;
            if (!restCaptured)
            {
                restRotation = root.localRotation;
                restCaptured = true;
            }
            if (wobble != null) StopCoroutine(wobble);
            wobble = StartCoroutine(Wobble(root));
        }

        /// <summary>A quick, fading rock back and forth, so a hit reads at a glance.</summary>
        IEnumerator Wobble(Transform root)
        {
            const float duration = 0.45f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float angle = -wobbleAngle * Mathf.Exp(-t * 9f) * Mathf.Cos(t * 38f);
                root.localRotation = restRotation * Quaternion.Euler(angle, 0f, 0f);
                yield return null;
            }
            root.localRotation = restRotation;
            wobble = null;
        }

        void OnDied(DamageInfo info)
        {
            if (wobble != null)
            {
                StopCoroutine(wobble);
                wobble = null;
                (visualRoot != null ? visualRoot : transform).localRotation = restRotation;
            }
            StartCoroutine(FallAndReset());
        }

        IEnumerator FallAndReset()
        {
            falling = true;
            Transform root = visualRoot != null ? visualRoot : transform;
            Quaternion start = root.localRotation;
            Quaternion fallen = start * Quaternion.Euler(-80f, 0f, 0f);

            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
            {
                root.localRotation = Quaternion.Slerp(start, fallen, t);
                yield return null;
            }
            root.localRotation = fallen;

            yield return new WaitForSeconds(resetDelay);

            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
            {
                root.localRotation = Quaternion.Slerp(fallen, start, t);
                yield return null;
            }
            root.localRotation = start;
            falling = false;
            health.ResetHealth();
        }
    }
}
