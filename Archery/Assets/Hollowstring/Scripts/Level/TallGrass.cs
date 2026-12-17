using System.Collections.Generic;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>A patch of cover. Crouching inside it makes the player much harder to see.</summary>
    public class TallGrass : MonoBehaviour
    {
        public static readonly List<TallGrass> All = new List<TallGrass>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        public Vector3 size = new Vector3(4f, 1.1f, 4f);

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public bool Contains(Vector3 point)
        {
            Vector3 local = point - transform.position;
            return Mathf.Abs(local.x) <= size.x * 0.5f &&
                   local.y >= -0.2f && local.y <= size.y &&
                   Mathf.Abs(local.z) <= size.z * 0.5f;
        }

        public static bool IsInGrass(Vector3 point)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Contains(point)) return true;
            return false;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 0.3f, 0.35f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * size.y * 0.5f, size);
        }
    }
}
