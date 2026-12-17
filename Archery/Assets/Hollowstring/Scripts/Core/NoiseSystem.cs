using System;
using UnityEngine;

namespace Hollowstring
{
    public enum NoiseKind
    {
        Footstep,
        Landing,
        ArrowImpact,
        BowRelease,
        Combat,
        Shout
    }

    public readonly struct NoiseEvent
    {
        public readonly Vector3 position;
        public readonly float radius;
        public readonly NoiseKind kind;
        public readonly GameObject source;

        public NoiseEvent(Vector3 position, float radius, NoiseKind kind, GameObject source)
        {
            this.position = position;
            this.radius = radius;
            this.kind = kind;
            this.source = source;
        }
    }

    /// <summary>
    /// Global noise bus. Footsteps, landings, arrow impacts and fights emit a noise with a radius;
    /// enemies inside the radius hear it.
    /// </summary>
    public static class NoiseSystem
    {
        public static event Action<NoiseEvent> NoiseMade;

        /// <summary>Most recent noises, for the debug overlay.</summary>
        public static NoiseEvent LastNoise { get; private set; }
        public static float LastNoiseTime { get; private set; } = -999f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            NoiseMade = null;
            LastNoiseTime = -999f;
        }

        public static void Emit(Vector3 position, float radius, NoiseKind kind, GameObject source)
        {
            if (radius <= 0f) return;
            var e = new NoiseEvent(position, radius, kind, source);
            LastNoise = e;
            LastNoiseTime = Time.time;
            NoiseMade?.Invoke(e);
        }
    }
}
