using System.Collections.Generic;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Plays the game's sounds. Each sound is looked up by name: a file at Resources/Audio/&lt;name&gt;
    /// wins, otherwise a placeholder from <see cref="SoundSynth"/> is used. One-shots come from a small
    /// pool of AudioSources; when all are busy the oldest is reused.
    /// </summary>
    public static class GameAudio
    {
        public static readonly string[] Names =
        {
            "bow_draw", "bow_release", "arrow_whoosh",
            "impact_wood", "impact_stone", "impact_flesh", "impact_ground",
            "headshot", "detect_tension", "spotted_sting"
        };

        const int PoolSize = 16;

        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        static readonly List<AudioSource> Pool = new List<AudioSource>();
        static Transform root;
        static int next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Clips.Clear();
            Pool.Clear();
            root = null;
            next = 0;
        }

        /// <summary>The clip for a sound name, or null if the name is unknown.</summary>
        public static AudioClip Get(string name)
        {
            if (Clips.TryGetValue(name, out var cached) && cached != null) return cached;

            AudioClip clip = Resources.Load<AudioClip>("Audio/" + name);
            if (clip == null) clip = SoundSynth.Make(name);
            if (clip != null) Clips[name] = clip;
            return clip;
        }

        /// <summary>A 3D one-shot at a world position. Returns the source used, or null.</summary>
        public static AudioSource PlayAt(string name, Vector3 position, float volume = 1f, float pitchJitter = 0.06f)
        {
            var source = Play(name, volume, pitchJitter);
            if (source == null) return null;
            source.transform.position = position;
            source.spatialBlend = 1f;
            source.Play();
            return source;
        }

        /// <summary>A 2D sound for interface cues (the same volume wherever the camera is).</summary>
        public static AudioSource Play2D(string name, float volume = 1f)
        {
            var source = Play(name, volume, 0f);
            if (source == null) return null;
            source.spatialBlend = 0f;
            source.Play();
            return source;
        }

        static AudioSource Play(string name, float volume, float pitchJitter)
        {
            AudioClip clip = Get(name);
            if (clip == null) return null;

            AudioSource source = Take();
            source.Stop();
            source.clip = clip;
            source.volume = volume;
            source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            return source;
        }

        static AudioSource Take()
        {
            if (root == null)
            {
                Pool.Clear();
                root = new GameObject("Game Audio").transform;
            }

            for (int i = 0; i < Pool.Count; i++)
            {
                if (Pool[i] != null && !Pool[i].isPlaying) return Pool[i];
            }

            if (Pool.Count < PoolSize)
            {
                var go = new GameObject("Sound");
                go.transform.SetParent(root, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 2f;
                source.maxDistance = 60f;
                source.dopplerLevel = 0f;
                Pool.Add(source);
                return source;
            }

            // All busy: reuse the oldest.
            AudioSource oldest = Pool[next];
            next = (next + 1) % Pool.Count;
            return oldest;
        }
    }
}
