using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hollowstring.EditorTools
{
    /// <summary>
    /// Turns a bow-and-arrow model dropped into Assets/Hollowstring/Models/Bow into the two prefabs the
    /// game uses, Resources/BowModel and Resources/ArrowModel, whenever the model or its textures change.
    ///
    /// The model is split into bow and arrow by part name, then each is scaled, turned and moved to
    /// the layout the code's box bow and arrow use:
    /// - bow: grip at the origin, limbs along +Y, 1.44 m tall, string behind the grip (-Z);
    /// - arrow: 0.8 m long along +Z with the point's tip at the origin, so a stuck arrow's tip sits
    ///   where it hit. The point's part is named "Head" so the game can tint it per arrow type.
    /// Materials are URP Lit, using the textures whose names contain the model's material names.
    /// </summary>
    public class BowModelSetup : AssetPostprocessor
    {
        const string Folder = "Assets/Hollowstring/Models/Bow";
        const string GeneratedFolder = Folder + "/Generated";
        public const string BowPrefabPath = "Assets/Hollowstring/Resources/BowModel.prefab";
        public const string ArrowPrefabPath = "Assets/Hollowstring/Resources/ArrowModel.prefab";

        const float BowHeight = WeaponProps.BowHalfLength * 2f;
        static readonly string[] ArrowWords = { "arrow", "shaft", "fletch", "feather", "point", "head", "nock" };
        static readonly string[] HeadWords = { "point", "head", "tip" };
        static readonly string[] TailWords = { "fletch", "feather", "nock" };

        // Bump when the build below changes, so existing models are rebuilt.
        public override uint GetVersion() => 1;

        static bool InFolder(string path)
        {
            path = path.Replace('\\', '/');
            return path.StartsWith(Folder + "/") && !path.StartsWith(GeneratedFolder + "/");
        }

        void OnPreprocessTexture()
        {
            if (!InFolder(assetPath)) return;
            if (Path.GetFileNameWithoutExtension(assetPath).IndexOf("normal", StringComparison.OrdinalIgnoreCase) >= 0)
                ((TextureImporter)assetImporter).textureType = TextureImporterType.NormalMap;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(InFolder))
            {
                EditorApplication.delayCall -= Build;
                EditorApplication.delayCall += Build;
            }
        }

        [MenuItem("Hollowstring/Rebuild Bow Model")]
        static void Build()
        {
            string modelPath = AssetDatabase.FindAssets("t:Model", new[] { Folder })
                .Select(AssetDatabase.GUIDToAssetPath).Where(InFolder).OrderBy(p => p).FirstOrDefault();
            if (modelPath == null) return;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (source == null) return;

            Directory.CreateDirectory(GeneratedFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(BowPrefabPath));

            var temp = (GameObject)Object.Instantiate(source);
            temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            temp.transform.localScale = Vector3.one;
            try
            {
                var parts = temp.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null).ToList();
                var arrowParts = parts.Where(r => NameHas(r, ArrowWords)).ToList();
                var bowParts = parts.Except(arrowParts).ToList();
                var materials = new Dictionary<Material, Material>();

                if (bowParts.Count > 0) SaveBow(bowParts, materials);
                if (arrowParts.Count > 0) SaveArrow(arrowParts, materials);
                Debug.Log($"Hollowstring: built the bow model from {Path.GetFileName(modelPath)}: bow parts " +
                          $"[{string.Join(", ", bowParts.Select(p => p.name))}], arrow parts [{string.Join(", ", arrowParts.Select(p => p.name))}].");
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(BowPrefabPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(ArrowPrefabPath, ImportAssetOptions.ForceUpdate);
        }

        static bool NameHas(Component c, string[] words)
        {
            string n = c.name.ToLowerInvariant();
            return words.Any(n.Contains);
        }

        static Bounds BoundsOf(IEnumerable<Renderer> renderers)
        {
            var list = renderers.ToList();
            var b = list[0].bounds;
            foreach (var r in list.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        static Vector3 LongestAxis(Vector3 size) =>
            size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;

        static void SaveBow(List<MeshRenderer> bowParts, Dictionary<Material, Material> materials)
        {
            var all = BoundsOf(bowParts);
            Vector3 along = LongestAxis(all.size);
            var grip = bowParts.FirstOrDefault(r => NameHas(r, new[] { "grip", "handle", "riser" }));
            var str = bowParts.FirstOrDefault(r => NameHas(r, new[] { "string" })) ?? bowParts.FirstOrDefault(r => NameHas(r, new[] { "rope", "cord" }));
            Vector3 gripCenter = grip != null ? grip.bounds.center : all.center;

            // Limbs up, then the string side to the back.
            Quaternion rotation = Quaternion.FromToRotation(along, Vector3.up);
            if (str != null)
            {
                Vector3 toString = rotation * (str.bounds.center - gripCenter);
                toString.y = 0f;
                if (toString.sqrMagnitude > 1e-10f) rotation = Quaternion.FromToRotation(toString, Vector3.back) * rotation;
            }
            float scale = BowHeight / Vector3.Dot(all.size, along);

            var root = new GameObject("BowModel");
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            model.localRotation = rotation;
            model.localScale = Vector3.one * scale;
            model.localPosition = -(rotation * gripCenter * scale);
            foreach (var part in bowParts) CopyPart(part, model, materials, false);
            Save(root, BowPrefabPath);
        }

        static void SaveArrow(List<MeshRenderer> arrowParts, Dictionary<Material, Material> materials)
        {
            var all = BoundsOf(arrowParts);
            var head = arrowParts.FirstOrDefault(r => NameHas(r, HeadWords));
            var tail = arrowParts.FirstOrDefault(r => NameHas(r, TailWords));
            Vector3 along = head != null && tail != null
                ? (head.bounds.center - tail.bounds.center).normalized
                : LongestAxis(all.size);
            Quaternion rotation = Quaternion.FromToRotation(along, Vector3.forward);

            // Length and front of the arrow once it points along +Z.
            float min = float.MaxValue, max = float.MinValue;
            Vector3 front = Vector3.zero;
            foreach (var part in arrowParts)
            {
                var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                foreach (var v in mesh.vertices)
                {
                    Vector3 p = rotation * part.transform.TransformPoint(v);
                    min = Mathf.Min(min, p.z);
                    if (p.z > max) { max = p.z; front = p; }
                }
            }
            float scale = Arrow.Length / (max - min);
            // Keep the shaft's line through the origin, with the tip at z = 0.
            Vector3 axisPoint = rotation * all.center;
            Vector3 offset = new Vector3(-axisPoint.x, -axisPoint.y, -max) * scale;

            var root = new GameObject("ArrowModel");
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            model.localRotation = rotation;
            model.localScale = Vector3.one * scale;
            model.localPosition = offset;
            foreach (var part in arrowParts)
            {
                var copy = CopyPart(part, model, materials, true);
                if (part == head) copy.name = "Head";
            }
            Save(root, ArrowPrefabPath);
        }

        static GameObject CopyPart(MeshRenderer part, Transform parent, Dictionary<Material, Material> materials, bool noShadows)
        {
            var go = new GameObject(part.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = part.transform.position;
            go.transform.localRotation = part.transform.rotation;
            go.transform.localScale = part.transform.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = part.sharedMaterials.Select(m => MaterialFor(m, materials)).ToArray();
            if (noShadows) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A URP Lit material for one of the model's materials, using the textures named after it.</summary>
        static Material MaterialFor(Material source, Dictionary<Material, Material> cache)
        {
            if (source == null) return null;
            if (cache.TryGetValue(source, out var done)) return done;

            string path = $"{GeneratedFolder}/{source.name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }

            Texture2D baseMap = FindTexture(source.name, "basecolor", "albedo", "diffuse", "color");
            Texture2D normalMap = FindTexture(source.name, "normal");
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetColor("_BaseColor", baseMap != null ? Color.white : FallbackColour(source.name));
            mat.SetTexture("_BumpMap", normalMap);
            if (normalMap != null) mat.EnableKeyword("_NORMALMAP"); else mat.DisableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(mat);
            cache[source] = mat;
            return mat;
        }

        static Texture2D FindTexture(string materialName, params string[] kinds)
        {
            string key = materialName.ToLowerInvariant();
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (!file.Contains("_" + key + "_")) continue;
                if (kinds.Any(k => file.EndsWith("_" + k))) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return null;
        }

        // Parts that came without textures: string and grip wrap get plausible colours.
        static Color FallbackColour(string materialName)
        {
            string n = materialName.ToLowerInvariant();
            if (n.Contains("string")) return new Color(0.88f, 0.85f, 0.76f);
            if (n.Contains("grip") || n.Contains("leather") || n.Contains("rope")) return new Color(0.28f, 0.17f, 0.1f);
            return new Color(0.45f, 0.3f, 0.16f);
        }

        static void Save(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
    }
}
