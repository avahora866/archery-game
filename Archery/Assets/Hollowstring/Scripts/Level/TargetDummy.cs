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

        Health health;

        void Awake()
        {
            health = GetComponent<Health>();
            health.Died += OnDied;
        }

        void OnDestroy()
        {
            if (health != null) health.Died -= OnDied;
        }

        void OnDied(DamageInfo info)
        {
            StartCoroutine(FallAndReset());
        }

        IEnumerator FallAndReset()
        {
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
            health.ResetHealth();
        }
    }
}
