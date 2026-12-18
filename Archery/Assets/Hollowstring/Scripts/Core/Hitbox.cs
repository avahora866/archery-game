using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Put on a collider to route arrow hits to a <see cref="Health"/> with a multiplier.
    /// Heads use isHead so unaware enemies die to a single headshot.
    /// </summary>
    public class Hitbox : MonoBehaviour
    {
        public Health owner;
        public float damageMultiplier = 1f;
        public bool isHead;

        void Awake()
        {
            if (owner == null) owner = GetComponentInParent<Health>();
        }
    }

    /// <summary>Anything that can be caught unaware (instant-kill headshots and takedowns).</summary>
    public interface IAwareness
    {
        bool IsUnawareOfPlayer { get; }
    }
}
