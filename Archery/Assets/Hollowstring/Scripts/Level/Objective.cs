using UnityEngine;

namespace Hollowstring
{
    /// <summary>The thing to reach (steal the relic). Spins and bobs until the player touches it.</summary>
    public class Objective : MonoBehaviour
    {
        public float radius = 1.4f;
        public Transform visual;

        bool collected;
        Vector3 visualStart;

        void Start()
        {
            if (visual != null) visualStart = visual.localPosition;
        }

        void Update()
        {
            if (visual != null)
            {
                visual.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
                visual.localPosition = visualStart + Vector3.up * Mathf.Sin(Time.time * 2f) * 0.1f;
            }

            if (collected) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.Player == null) return;

            Vector3 playerCenter = gm.Player.transform.position + Vector3.up * 0.9f;
            if (Vector3.Distance(playerCenter, transform.position) <= radius)
            {
                collected = true;
                if (visual != null) visual.gameObject.SetActive(false);
                gm.CompleteObjective();
            }
        }
    }
}
