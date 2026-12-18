using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Greybox weapon models built from primitives (no colliders). Conventions, with the origin at the grip:
    /// - Sword: blade along local +Z.
    /// - Bow: limbs along local +Y, facing the target along +Z, string behind the grip (-Z).
    /// </summary>
    public static class WeaponProps
    {
        static readonly Color Steel = new Color(0.78f, 0.8f, 0.84f);
        static readonly Color DarkSteel = new Color(0.42f, 0.42f, 0.46f);
        static readonly Color Leather = new Color(0.26f, 0.16f, 0.09f);
        static readonly Color Wood = new Color(0.4f, 0.25f, 0.12f);
        static readonly Color StringColor = new Color(0.92f, 0.9f, 0.82f);

        public const float BowHalfLength = 0.72f;
        public const float BowTipSetback = 0.18f;

        public static Transform BuildSword(Transform parent)
        {
            var root = new GameObject("Sword").transform;
            root.SetParent(parent, false);

            Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.035f, 0.035f, 0.16f), Leather, Quaternion.identity);
            Part(root, PrimitiveType.Sphere, new Vector3(0f, 0f, -0.1f), Vector3.one * 0.055f, DarkSteel, Quaternion.identity);
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.09f), new Vector3(0.22f, 0.035f, 0.04f), DarkSteel, Quaternion.identity);
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.47f), new Vector3(0.05f, 0.012f, 0.74f), Steel, Quaternion.identity);
            // Fuller (the groove down the blade) and a pointed tip.
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.42f), new Vector3(0.012f, 0.016f, 0.56f), DarkSteel, Quaternion.identity);
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.84f), new Vector3(0.035f, 0.012f, 0.035f), Steel, Quaternion.Euler(0f, 45f, 0f));
            return root;
        }

        public static Transform BuildBow(Transform parent)
        {
            var root = new GameObject("Bow").transform;
            root.SetParent(parent, false);

            // A bow model from Assets/Hollowstring/Models/Bow (built by BowModelSetup) replaces the boxes.
            var model = Resources.Load<GameObject>("BowModel");
            if (model != null)
            {
                var copy = Object.Instantiate(model, root, false);
                copy.name = "Model";
                GameLayers.SetLayerRecursively(copy, parent.gameObject.layer);
                return root;
            }

            Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.04f, 0.14f, 0.05f), Leather, Quaternion.identity);

            // Each limb is a chain of segments along a curve z = -k*y^2, so the tips sit behind
            // the grip and the strung bow reads as a D shape.
            const int segments = 6;
            float k = BowTipSetback / (BowHalfLength * BowHalfLength);
            float start = 0.07f;
            float step = (BowHalfLength - start) / segments;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < segments; i++)
                {
                    float y0 = start + step * i, y1 = y0 + step;
                    float yMid = (y0 + y1) * 0.5f;
                    float z = -k * yMid * yMid;
                    float slope = -2f * k * yMid;   // dz/dy
                    float angle = Mathf.Atan(slope) * Mathf.Rad2Deg;
                    float thickness = Mathf.Lerp(0.035f, 0.02f, i / (float)(segments - 1));
                    Part(root, PrimitiveType.Cube, new Vector3(0f, side * yMid, z),
                        new Vector3(thickness, step * 1.08f, thickness * 1.2f), Wood,
                        Quaternion.Euler(side * -angle, 0f, 0f));
                }
            }

            Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, -BowTipSetback), new Vector3(0.006f, BowHalfLength * 2f, 0.006f), StringColor, Quaternion.identity);
            return root;
        }

        static void Part(Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 scale, Color color, Quaternion rotation)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(color);
        }
    }
}
