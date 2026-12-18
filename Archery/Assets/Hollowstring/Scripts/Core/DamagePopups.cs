using System.Collections.Generic;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>Floating combat text, drawn by the HUD.</summary>
    public static class DamagePopups
    {
        public struct Popup
        {
            public Vector3 worldPosition;
            public string text;
            public Color color;
            public float spawnTime;
        }

        public const float Lifetime = 1.2f;
        public static readonly List<Popup> Active = new List<Popup>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Active.Clear();

        public static void Show(Vector3 position, string text, Color color)
        {
            Active.Add(new Popup
            {
                worldPosition = position,
                text = text,
                color = color,
                spawnTime = Time.time
            });
            if (Active.Count > 40) Active.RemoveAt(0);
        }

        public static void ShowDamage(Vector3 position, float amount, bool headshot, bool killed)
        {
            string text = Mathf.RoundToInt(amount).ToString();
            if (headshot) text = "HEADSHOT " + text;
            if (killed) text += "  KILL";
            Color color = killed ? new Color(1f, 0.35f, 0.25f) : headshot ? new Color(1f, 0.85f, 0.2f) : Color.white;
            Show(position, text, color);
        }
    }
}
