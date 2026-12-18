using System.Collections.Generic;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>Creates and caches flat-coloured URP Lit materials for the greybox.</summary>
    public static class MaterialLibrary
    {
        static readonly Dictionary<Color, Material> Cache = new Dictionary<Color, Material>();
        static Material baseMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            baseMaterial = null;
        }

        public static Material Get(Color color)
        {
            if (Cache.TryGetValue(color, out var cached) && cached != null) return cached;

            var mat = new Material(GetBase());
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
            Cache[color] = mat;
            return mat;
        }

        /// <summary>A material that glows (emission), for the objective.</summary>
        public static Material GetEmissive(Color color, float intensity)
        {
            var mat = new Material(GetBase());
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * intensity);
            }
            return mat;
        }

        static Material GetBase()
        {
            if (baseMaterial != null) return baseMaterial;

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader != null)
            {
                baseMaterial = new Material(shader);
            }
            else
            {
                // Fall back to whatever material primitives get in this render pipeline.
                var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseMaterial = new Material(temp.GetComponent<Renderer>().sharedMaterial);
                Object.Destroy(temp);
            }
            return baseMaterial;
        }
    }
}
