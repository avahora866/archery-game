using UnityEngine;

namespace Hollowstring
{
    public enum SurfaceKind { Wood, Stone, Flesh, Ground }

    /// <summary>The sound and the little burst of dust or chips when an arrow hits something.</summary>
    public static class ImpactFx
    {
        static Material particleMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => particleMaterial = null;

        /// <summary>What a collider is made of, as far as an arrow is concerned.</summary>
        public static SurfaceKind Classify(Collider c)
        {
            if (c == null) return SurfaceKind.Stone;

            var hitbox = c.GetComponent<Hitbox>();
            Health health = hitbox != null ? hitbox.owner : c.GetComponentInParent<Health>();
            if (health != null && health.GetComponent<TargetDummy>() == null) return SurfaceKind.Flesh;
            if (health != null || c.GetComponentInParent<Climbable>() != null) return SurfaceKind.Wood;
            if (c.name == "Ground" || (c.transform.parent != null && c.transform.parent.name == "Ground")) return SurfaceKind.Ground;
            return SurfaceKind.Stone;
        }

        public static void Play(RaycastHit hit, Vector3 direction)
        {
            SurfaceKind kind = Classify(hit.collider);
            GameAudio.PlayAt(SoundName(kind), hit.point, kind == SurfaceKind.Stone ? 0.8f : 1f);
            Burst(hit.point, hit.normal, kind);
        }

        static string SoundName(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Wood: return "impact_wood";
                case SurfaceKind.Flesh: return "impact_flesh";
                case SurfaceKind.Ground: return "impact_ground";
                default: return "impact_stone";
            }
        }

        static Color BurstColor(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Wood: return new Color(0.6f, 0.45f, 0.28f);
                case SurfaceKind.Flesh: return new Color(0.45f, 0.06f, 0.05f);
                case SurfaceKind.Ground: return new Color(0.42f, 0.36f, 0.25f);
                default: return new Color(0.72f, 0.72f, 0.7f);
            }
        }

        /// <summary>A one-off particle burst that cleans itself up.</summary>
        static void Burst(Vector3 point, Vector3 normal, SurfaceKind kind)
        {
            var go = new GameObject("Impact Burst");
            go.transform.SetPositionAndRotation(point + normal * 0.02f, Quaternion.LookRotation(normal));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.3f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, kind == SurfaceKind.Stone ? 4f : 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, kind == SurfaceKind.Ground ? 0.12f : 0.07f);
            main.startColor = BurstColor(kind);
            main.gravityModifier = kind == SurfaceKind.Ground ? 0.3f : 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(kind == SurfaceKind.Flesh ? 6 : 10)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.02f;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = GetMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            ps.Play();
        }

        static Material GetMaterial() => FxMaterial;

        /// <summary>
        /// The alpha-blended unlit material shared by impact bursts and arrow trails. Vertex colour
        /// tints it, and vertex alpha fades it (a new URP particle material is opaque until set up).
        /// </summary>
        public static Material FxMaterial
        {
            get
            {
                if (particleMaterial != null) return particleMaterial;
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                var m = new Material(shader) { name = "FX (transparent)" };
                if (m.HasProperty("_Surface"))
                {
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_Blend", 0f);
                    m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.SetOverrideTag("RenderType", "Transparent");
                }
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                particleMaterial = m;
                return m;
            }
        }
    }
}
