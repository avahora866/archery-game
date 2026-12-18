using UnityEngine;

namespace Hollowstring
{
    /// <summary>Slides back and forth between two points, for practising leading shots.</summary>
    public class MovingTarget : MonoBehaviour
    {
        public Vector3 pointA;
        public Vector3 pointB;
        public float speed = 3f;
        public float pauseAtEnds = 0.5f;

        float progress;
        int direction = 1;
        float pauseTimer;

        void Update()
        {
            if (pauseTimer > 0f)
            {
                pauseTimer -= Time.deltaTime;
                return;
            }

            float length = Vector3.Distance(pointA, pointB);
            if (length < 0.01f) return;

            progress += direction * speed * Time.deltaTime / length;
            if (progress >= 1f || progress <= 0f)
            {
                progress = Mathf.Clamp01(progress);
                direction = -direction;
                pauseTimer = pauseAtEnds;
            }

            transform.position = Vector3.Lerp(pointA, pointB, progress);
        }
    }
}
