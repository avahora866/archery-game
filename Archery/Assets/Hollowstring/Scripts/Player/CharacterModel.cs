using System;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Puts an animated character model (for example the Starter Assets "PlayerArmature" robot, or a
    /// Mixamo character prefab) under the player as a pure visual: every gameplay script, collider
    /// and camera that came with the prefab is stripped, leaving the meshes and the Animator.
    /// </summary>
    public static class CharacterModel
    {
        public const string StarterAssetsPrefabName = "PlayerArmature";

        public static GameObject Spawn(GameObject prefab, Transform parent)
        {
            // Instantiate under an inactive holder so none of the prefab's own scripts
            // (its controller, input, camera code) ever run Awake or Start.
            var holder = new GameObject("Model Holder");
            holder.SetActive(false);
            var model = UnityEngine.Object.Instantiate(prefab, holder.transform);
            model.name = prefab.name + " (Model)";

            StripGameplay(model);

            model.transform.SetParent(parent, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            UnityEngine.Object.Destroy(holder);

            var animator = model.GetComponentInChildren<Animator>();
            if (animator != null) animator.applyRootMotion = false;
            return model;
        }

        /// <summary>
        /// Tints every material on the model (multiplies its base colour), using per-renderer
        /// material copies so other characters keep their own colours.
        /// </summary>
        public static void Tint(GameObject model, Color tint)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var material in renderer.materials)
                {
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", material.GetColor("_BaseColor") * tint);
                    else if (material.HasProperty("_Color")) material.color *= tint;
                }
            }
        }

        static void StripGameplay(GameObject root)
        {
            // Scripts first, in passes, because some require others (RequireComponent).
            for (int pass = 0; pass < 6; pass++)
            {
                bool removed = false;
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null || IsRequiredByAnother(behaviour)) continue;
                    UnityEngine.Object.DestroyImmediate(behaviour);
                    removed = true;
                }
                if (!removed) break;
            }

            foreach (var c in root.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);
            foreach (var cam in root.GetComponentsInChildren<Camera>(true)) UnityEngine.Object.DestroyImmediate(cam);
            foreach (var listener in root.GetComponentsInChildren<AudioListener>(true)) UnityEngine.Object.DestroyImmediate(listener);
        }

        static bool IsRequiredByAnother(Component component)
        {
            foreach (var other in component.GetComponents<Component>())
            {
                if (other == null || other == component) continue;
                var attributes = other.GetType().GetCustomAttributes(typeof(RequireComponent), true);
                foreach (RequireComponent rc in attributes)
                {
                    if (Matches(rc.m_Type0, component) || Matches(rc.m_Type1, component) || Matches(rc.m_Type2, component))
                        return true;
                }
            }
            return false;
        }

        static bool Matches(Type required, Component component) => required != null && required.IsInstanceOfType(component);

#if UNITY_EDITOR
        /// <summary>Finds the Starter Assets third-person robot if the package has been imported.</summary>
        public static GameObject FindStarterAssetsCharacter()
        {
            GameObject best = null;
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets(StarterAssetsPrefabName + " t:Prefab"))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null || go.GetComponentInChildren<Animator>(true) == null) continue;

                // Prefer the prefab named exactly PlayerArmature over variants.
                if (go.name == StarterAssetsPrefabName) return go;
                if (best == null) best = go;
            }
            return best;
        }
#endif
    }
}
