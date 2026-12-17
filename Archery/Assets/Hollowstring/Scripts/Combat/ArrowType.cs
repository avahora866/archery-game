using UnityEngine;

namespace Hollowstring
{
    public enum ArrowEffect
    {
        None,
        Poison
    }

    /// <summary>
    /// Data for one kind of arrow. New arrows are data, not code: make a new asset with
    /// Assets > Create > Hollowstring > Arrow Type and drop it in Resources/ArrowTypes.
    /// </summary>
    [CreateAssetMenu(menuName = "Hollowstring/Arrow Type", fileName = "ArrowType")]
    public class ArrowType : ScriptableObject
    {
        [Header("Identity")]
        public string displayName = "Standard";
        public Color color = new Color(0.85f, 0.85f, 0.85f);
        [Tooltip("Lower numbers come first in the cycle order.")]
        public int sortOrder;

        [Header("Flight and damage")]
        [Tooltip("Damage at full draw, before multishot and hitbox multipliers.")]
        public float damage = 40f;
        public float speedMultiplier = 1f;

        [Header("Ammo")]
        public int startingAmmo = 24;
        public int maxAmmo = 40;
        [Tooltip("Can be picked back up after it sticks into something.")]
        public bool recoverable = true;

        [Header("Stealth")]
        [Tooltip("Noise radius when the arrow hits the world instead of a body.")]
        public float impactNoiseRadius = 8f;
        [Tooltip("If false, a hit makes the victim suspicious instead of alerted.")]
        public bool alertsOnHit = true;

        [Header("Effect")]
        public ArrowEffect effect = ArrowEffect.None;
        public float effectDamagePerSecond = 8f;
        public float effectDuration = 6f;

        public static ArrowType CreateStandard()
        {
            var t = CreateInstance<ArrowType>();
            t.name = "Standard";
            t.displayName = "Standard";
            t.sortOrder = 0;
            return t;
        }

        public static ArrowType CreatePoison()
        {
            var t = CreateInstance<ArrowType>();
            t.name = "Poison";
            t.displayName = "Poison";
            t.color = new Color(0.35f, 0.9f, 0.25f);
            t.sortOrder = 1;
            t.damage = 10f;
            t.startingAmmo = 6;
            t.maxAmmo = 12;
            t.recoverable = false;
            t.impactNoiseRadius = 5f;
            t.alertsOnHit = false;
            t.effect = ArrowEffect.Poison;
            t.effectDamagePerSecond = 12f;
            t.effectDuration = 9f;
            return t;
        }
    }
}
