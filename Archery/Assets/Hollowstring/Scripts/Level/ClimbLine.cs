using System.Collections.Generic;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// A ladder or a rope: a vertical line the player can grab and climb up and down.
    /// Placed by the level builder; the climb controller finds lines through <see cref="All"/>.
    /// </summary>
    public class ClimbLine : MonoBehaviour
    {
        public enum Kind { Ladder, Rope }

        public Kind kind;
        /// <summary>World position of the bottom of the line (where the feet are at the lowest).</summary>
        public Vector3 bottom;
        /// <summary>Height of the top of the line: a ladder's top rung, a rope's knot.</summary>
        public float topY;
        /// <summary>Ladders: the way the climber faces (into the ladder). Ropes: unused.</summary>
        public Vector3 facing = Vector3.forward;
        /// <summary>Where the climber steps off at the top, if the line leads somewhere.</summary>
        public bool hasTopExit;
        public Vector3 topExit;

        public static readonly List<ClimbLine> All = new List<ClimbLine>();

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>The point on the line at a given height.</summary>
        public Vector3 PointAt(float y) => new Vector3(bottom.x, Mathf.Clamp(y, bottom.y, topY), bottom.z);
    }
}
