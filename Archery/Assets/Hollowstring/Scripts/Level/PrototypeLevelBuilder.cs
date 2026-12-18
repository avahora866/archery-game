using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Hollowstring
{
    /// <summary>
    /// Builds the greybox test level in code: a target range for tuning the bow, a climbable cliff
    /// overlooking a walled compound with two towers, a keep with the objective on its roof, cover,
    /// tall grass and patrol routes. Then bakes the NavMesh.
    ///
    /// Colour key: warm brown = climbable, grey = stone (ledges can still be grabbed),
    /// green = vines (climbable), straw = target dummies.
    /// </summary>
    public static class PrototypeLevelBuilder
    {
        public struct EnemySpawn
        {
            public string label;
            public Vector3 position;
            public float yaw;
            public Vector3[] waypoints;
            public bool archer;
        }

        public class LevelInfo
        {
            public Transform root;
            public Vector3 playerSpawn;
            public float playerYaw;
            public readonly List<EnemySpawn> enemies = new List<EnemySpawn>();
        }

        static readonly Color GroundColor = new Color(0.40f, 0.47f, 0.34f);
        static readonly Color StoneColor = new Color(0.58f, 0.58f, 0.60f);
        static readonly Color DarkStoneColor = new Color(0.45f, 0.45f, 0.48f);
        static readonly Color ClimbableWood = new Color(0.62f, 0.44f, 0.26f);
        static readonly Color ClimbableRock = new Color(0.56f, 0.47f, 0.36f);
        static readonly Color VinesColor = new Color(0.22f, 0.45f, 0.18f);
        static readonly Color CrateColor = new Color(0.50f, 0.38f, 0.24f);
        static readonly Color StrawColor = new Color(0.86f, 0.76f, 0.46f);
        static readonly Color TargetHeadColor = new Color(0.85f, 0.30f, 0.25f);
        static readonly Color MarkerColor = new Color(0.90f, 0.90f, 0.85f);
        static readonly Color LadderColor = new Color(0.52f, 0.36f, 0.20f);
        static readonly Color RopeColor = new Color(0.78f, 0.68f, 0.48f);

        public static LevelInfo Build()
        {
            var info = new LevelInfo();
            var root = new GameObject("Level").transform;
            info.root = root;

            // Ground
            Box(root, "Ground", new Vector3(0f, -0.5f, 0f), new Vector3(220f, 1f, 220f), GroundColor);

            info.playerSpawn = new Vector3(-42f, 0.05f, -67f);
            info.playerYaw = 0f;

            BuildTargetRange(root);
            BuildCliff(root);
            BuildCompound(root, info);

            // Tall grass: a stealth route from the cliff to the breach in the west wall,
            // along the south wall, and a patch at the range to practise in.
            Grass(root, new Vector3(0f, 0f, 9f), new Vector2(6f, 16f));
            Grass(root, new Vector3(15f, 0f, -7f), new Vector2(12f, 4f));
            Grass(root, new Vector3(-30f, 0f, -45f), new Vector2(5f, 5f));
            Grass(root, new Vector3(10f, 0f, 34f), new Vector2(5f, 5f));
            Grass(root, new Vector3(-7.5f, 12f, -6f), new Vector2(4f, 8f));

            // Colliders were moved after creation this frame; make sure physics sees them.
            Physics.SyncTransforms();
            BakeNavMesh(root.gameObject);
            return info;
        }

        // ---------------------------------------------------------------- areas

        static void BuildTargetRange(Transform root)
        {
            var range = new GameObject("Target Range").transform;
            range.SetParent(root);

            const float firingLine = -63f;
            Box(range, "Firing Line", new Vector3(-42f, 0.01f, firingLine), new Vector3(12f, 0.02f, 0.3f), MarkerColor, false, false);
            Box(range, "Backstop", new Vector3(-42f, 2f, -15f), new Vector3(16f, 4f, 1f), ClimbableWood, true);
            Box(range, "West Wall", new Vector3(-50.5f, 1f, -40f), new Vector3(1f, 2f, 50f), StoneColor);

            float[] distances = { 10f, 20f, 30f, 40f };
            float[] xs = { -45f, -41f, -38f, -46f };
            for (int i = 0; i < distances.Length; i++)
            {
                float z = firingLine + distances[i];
                Dummy(range, new Vector3(xs[i], 0f, z), $"Dummy {distances[i]:0}m");
                // Distance marker posts along the lane edge (taller = further).
                Box(range, $"Marker {distances[i]:0}m", new Vector3(-49.5f, 0.4f + i * 0.25f, z), new Vector3(0.3f, 0.8f + i * 0.5f, 0.3f), MarkerColor);
            }

            // A moving target at 40 m for practising leading shots.
            var mover = Dummy(range, new Vector3(-43f, 0f, firingLine + 39f), "Moving Dummy 39m");
            var mt = mover.AddComponent<MovingTarget>();
            mt.pointA = new Vector3(-43f, 0f, firingLine + 39f);
            mt.pointB = new Vector3(-36f, 0f, firingLine + 39f);
            mt.speed = 3f;
            Box(range, "Rail", new Vector3(-39.5f, 0.05f, firingLine + 39f), new Vector3(8f, 0.1f, 0.2f), DarkStoneColor, false, false);

            // A practice scaffold beside the spawn: a ladder up its west side, a rope from a beam on its east.
            var scaffold = new GameObject("Practice Scaffold").transform;
            scaffold.SetParent(range);
            Box(scaffold, "Platform", new Vector3(-35f, 3.8f, -68f), new Vector3(3f, 0.4f, 3f), CrateColor);
            foreach (var corner in new[] { new Vector2(-36.4f, -69.4f), new Vector2(-33.6f, -69.4f), new Vector2(-36.4f, -66.6f), new Vector2(-33.6f, -66.6f) })
                Box(scaffold, "Post", new Vector3(corner.x, 1.8f, corner.y), new Vector3(0.2f, 3.6f, 0.2f), LadderColor);
            Box(scaffold, "Rope Post", new Vector3(-33.35f, 3.6f, -69.2f), new Vector3(0.2f, 7.2f, 0.2f), LadderColor);
            Box(scaffold, "Rope Beam", new Vector3(-32.6f, 7.1f, -69.2f), new Vector3(1.7f, 0.2f, 0.2f), LadderColor);
            Ladder(scaffold, "Ladder", new Vector3(-36.55f, 0f, -68f), Vector3.right, 4f, new Vector3(-35.6f, 4f, -68f));
            Rope(scaffold, "Rope", new Vector3(-32.1f, 7f, -69.2f), 0f, new Vector3(-34.2f, 4f, -68.2f));
        }

        static void BuildCliff(Transform root)
        {
            // A big climbable rock with a flat top: the vantage point for scouting the compound.
            Box(root, "Cliff", new Vector3(-14f, 6f, -6f), new Vector3(18f, 12f, 26f), ClimbableRock, true);
            Box(root, "Cliff Boulder", new Vector3(-17f, 12.6f, 2f), new Vector3(2.5f, 1.2f, 2f), DarkStoneColor);
        }

        static void BuildCompound(Transform root, LevelInfo info)
        {
            var c = new GameObject("Compound").transform;
            c.SetParent(root);

            const float h = 5f, t = 1.2f;

            // South wall with a gate gap (x 22..28).
            Box(c, "Wall South W", new Vector3(13.5f, h / 2f, 0f), new Vector3(17f, h, t), StoneColor);
            Box(c, "Wall South E", new Vector3(36.5f, h / 2f, 0f), new Vector3(17f, h, t), StoneColor);
            // North and east walls.
            Box(c, "Wall North", new Vector3(25f, h / 2f, 40f), new Vector3(41.2f, h, t), StoneColor);
            Box(c, "Wall East", new Vector3(45f, h / 2f, 20f), new Vector3(t, h, 40f), StoneColor);
            // West wall with a low breach (z 14..18) you can mantle.
            Box(c, "Wall West S", new Vector3(5f, h / 2f, 7f), new Vector3(t, h, 14f), StoneColor);
            Box(c, "Wall West N", new Vector3(5f, h / 2f, 29f), new Vector3(t, h, 22f), StoneColor);
            Box(c, "Breach", new Vector3(5f, 0.7f, 16f), new Vector3(t, 1.4f, 4f), DarkStoneColor);

            // Crate steps outside the south-west wall: mantle, mantle, then jump to grab the wall top.
            Box(c, "Step Crate 1", new Vector3(10f, 0.7f, -1.6f), new Vector3(1.6f, 1.4f, 1.6f), CrateColor);
            Box(c, "Step Crate 2", new Vector3(12f, 1.4f, -1.4f), new Vector3(1.6f, 2.8f, 1.6f), CrateColor);

            // Towers on the north-west and south-east corners (climbable wooden frames).
            Box(c, "Tower NW", new Vector3(5f, 5f, 40f), new Vector3(5f, 10f, 5f), ClimbableWood, true);
            Box(c, "Tower SE", new Vector3(45f, 5f, 0f), new Vector3(5f, 10f, 5f), ClimbableWood, true);

            // The keep: objective on its roof. Vines on the north face, crate steps on the east.
            Box(c, "Keep", new Vector3(25f, 2.5f, 26f), new Vector3(12f, 5f, 9f), DarkStoneColor);
            Box(c, "Keep Vines", new Vector3(25f, 2.45f, 30.6f), new Vector3(4f, 4.9f, 0.2f), VinesColor, true);
            Box(c, "Keep Crate Low", new Vector3(33.8f, 0.7f, 25f), new Vector3(1.6f, 1.4f, 1.6f), CrateColor);
            Box(c, "Keep Crate High", new Vector3(32f, 1.4f, 25f), new Vector3(1.6f, 2.8f, 1.6f), CrateColor);

            // Cover in the courtyard: low walls (vault them) and crates.
            Box(c, "Low Wall 1", new Vector3(10f, 0.5f, 12f), new Vector3(6f, 1f, 0.4f), StoneColor);
            Box(c, "Low Wall 2", new Vector3(37f, 0.5f, 12f), new Vector3(6f, 1f, 0.4f), StoneColor);
            Box(c, "Low Wall 3", new Vector3(14f, 0.5f, 28f), new Vector3(0.4f, 1f, 5f), StoneColor);
            Box(c, "Low Wall 4", new Vector3(25f, 0.5f, 15f), new Vector3(5f, 1f, 0.4f), StoneColor);
            Box(c, "Crate A", new Vector3(12f, 0.6f, 20f), Vector3.one * 1.2f, CrateColor);
            Box(c, "Crate B", new Vector3(38f, 0.6f, 30f), Vector3.one * 1.2f, CrateColor);
            Box(c, "Crate C", new Vector3(20f, 0.6f, 8f), Vector3.one * 1.2f, CrateColor);
            Box(c, "Crate D", new Vector3(30f, 0.6f, 36f), Vector3.one * 1.2f, CrateColor);
            Box(c, "Crate E", new Vector3(39f, 0.6f, 21f), new Vector3(1.2f, 1.2f, 2.4f), CrateColor);

            // A ladder up the keep's south face to the roof: quick, but in the keep guard's sight.
            Ladder(c, "Keep Ladder", new Vector3(21f, 0f, 21.45f), Vector3.forward, 5f, new Vector3(21f, 5f, 22.4f));
            // A rope hanging from a beam outside the north-west tower, up behind the tower archer.
            Box(c, "Tower Rope Post", new Vector3(2.75f, 11f, 42.2f), new Vector3(0.2f, 2f, 0.2f), LadderColor);
            Box(c, "Tower Rope Beam", new Vector3(1.8f, 11.9f, 42.2f), new Vector3(2.1f, 0.2f, 0.2f), LadderColor);
            Rope(c, "Tower Rope", new Vector3(1.1f, 11.8f, 42.2f), 0f, new Vector3(3.8f, 10f, 40.2f));

            BuildObjective(c, new Vector3(25f, 5.9f, 26f));

            // Patrols.
            info.enemies.Add(new EnemySpawn
            {
                label = "Courtyard guard",
                position = new Vector3(10f, 0f, 6f),
                waypoints = new[] { new Vector3(10f, 0f, 6f), new Vector3(38f, 0f, 6f), new Vector3(38f, 0f, 35f), new Vector3(12f, 0f, 35f) }
            });
            info.enemies.Add(new EnemySpawn
            {
                label = "Wall guard",
                position = new Vector3(8f, 0f, -5f),
                waypoints = new[] { new Vector3(8f, 0f, -5f), new Vector3(42f, 0f, -5f) }
            });
            info.enemies.Add(new EnemySpawn
            {
                label = "Keep guard",
                position = new Vector3(17f, 0f, 19f),
                waypoints = new[] { new Vector3(17f, 0f, 19f), new Vector3(33f, 0f, 19f), new Vector3(35f, 0f, 33f), new Vector3(17f, 0f, 33f) }
            });
            info.enemies.Add(new EnemySpawn
            {
                label = "Tower archer",
                position = new Vector3(5f, 10f, 40f),
                yaw = 135f,
                waypoints = new Vector3[0],
                archer = true
            });
        }

        static void BuildObjective(Transform parent, Vector3 position)
        {
            var go = new GameObject("Objective (Relic)");
            go.transform.SetParent(parent);
            go.transform.position = position;

            Box(go.transform, "Pedestal", position + new Vector3(0f, -0.6f, 0f), new Vector3(0.8f, 0.6f, 0.8f), StoneColor);

            var relic = GameObject.CreatePrimitive(PrimitiveType.Cube);
            relic.name = "Relic";
            Object.DestroyImmediate(relic.GetComponent<Collider>());
            relic.transform.SetParent(go.transform, false);
            relic.transform.localScale = Vector3.one * 0.45f;
            relic.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            relic.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetEmissive(new Color(1f, 0.8f, 0.25f), 3f);

            var light = new GameObject("Relic Light").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.8f, 0.4f);
            light.range = 6f;
            light.intensity = 3f;

            var objective = go.AddComponent<Objective>();
            objective.visual = relic.transform;
        }

        // ---------------------------------------------------------------- props

        static GameObject Dummy(Transform parent, Vector3 basePosition, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = basePosition;

            var health = root.AddComponent<Health>();
            health.SetMax(100f);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            Box(visual, "Post", basePosition + new Vector3(0f, 0.5f, 0f), new Vector3(0.12f, 1f, 0.12f), CrateColor);
            var body = Box(visual, "Body", basePosition + new Vector3(0f, 1.35f, 0f), new Vector3(0.6f, 0.8f, 0.3f), StrawColor);
            var bodyHitbox = body.AddComponent<Hitbox>();
            bodyHitbox.owner = health;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(visual, false);
            head.transform.position = basePosition + new Vector3(0f, 1.98f, 0f);
            head.transform.localScale = Vector3.one * 0.4f;
            head.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(TargetHeadColor);
            var headHitbox = head.AddComponent<Hitbox>();
            headHitbox.owner = health;
            headHitbox.isHead = true;
            headHitbox.damageMultiplier = 2f;

            var dummy = root.AddComponent<TargetDummy>();
            dummy.visualRoot = visual;
            return root;
        }

        static void Grass(Transform parent, Vector3 basePosition, Vector2 size)
        {
            var go = new GameObject("Tall Grass");
            go.transform.SetParent(parent);
            go.transform.position = basePosition;
            var grass = go.AddComponent<TallGrass>();
            grass.size = new Vector3(size.x, 1.1f, size.y);

            // Seeded so the level looks the same every run.
            var rng = new System.Random(Mathf.RoundToInt(basePosition.x * 31f + basePosition.z * 17f));
            int blades = Mathf.Min(160, Mathf.RoundToInt(size.x * size.y * 2.5f));
            for (int i = 0; i < blades; i++)
            {
                float x = ((float)rng.NextDouble() - 0.5f) * size.x;
                float z = ((float)rng.NextDouble() - 0.5f) * size.y;
                float height = 0.8f + (float)rng.NextDouble() * 0.5f;
                float g = 0.45f + (float)rng.NextDouble() * 0.2f;
                var blade = Box(go.transform, "Blade", basePosition + new Vector3(x, height * 0.5f, z), new Vector3(0.1f, height, 0.1f),
                    new Color(0.25f, g, 0.15f), false, false);
                blade.transform.rotation = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 20f, (float)rng.NextDouble() * 90f, ((float)rng.NextDouble() - 0.5f) * 20f);
                blade.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// A ladder standing at baseCenter (on the ground, in the ladder's plane), climbed facing
        /// along `facing`, `height` tall, with a step-off point at the top. Visual only: no colliders.
        /// </summary>
        static void Ladder(Transform parent, string name, Vector3 baseCenter, Vector3 facing, float height, Vector3 topExit)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(baseCenter, Quaternion.LookRotation(facing));
            float rise = height + 0.9f; // rails stick up past the top as a handhold
            foreach (float side in new[] { -0.25f, 0.25f })
            {
                var rail = Box(go.transform, "Rail", Vector3.zero, new Vector3(0.07f, rise, 0.07f), LadderColor, false, false);
                rail.transform.localPosition = new Vector3(side, rise / 2f, 0f);
                rail.transform.localRotation = Quaternion.identity;
            }
            for (float y = 0.3f; y < height + 0.05f; y += 0.3f)
            {
                var rung = Box(go.transform, "Rung", Vector3.zero, new Vector3(0.5f, 0.05f, 0.05f), LadderColor, false, false);
                rung.transform.localPosition = new Vector3(0f, y, 0f);
                rung.transform.localRotation = Quaternion.identity;
            }

            var line = go.AddComponent<ClimbLine>();
            line.kind = ClimbLine.Kind.Ladder;
            line.bottom = baseCenter;
            line.topY = baseCenter.y + height;
            line.facing = facing.normalized;
            line.hasTopExit = true;
            line.topExit = topExit;
        }

        /// <summary>A rope hanging from `anchor` to a little above groundY, with a step-off point near the top.</summary>
        static void Rope(Transform parent, string name, Vector3 anchor, float groundY, Vector3 topExit)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = anchor;
            float bottomY = groundY + 0.4f;
            float length = anchor.y - bottomY;
            var cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cord.name = "Cord";
            Object.DestroyImmediate(cord.GetComponent<Collider>());
            cord.transform.SetParent(go.transform, false);
            cord.transform.position = new Vector3(anchor.x, bottomY + length / 2f, anchor.z);
            cord.transform.localScale = new Vector3(0.05f, length / 2f, 0.05f);
            cord.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(RopeColor);
            Box(go.transform, "Knot", new Vector3(anchor.x, bottomY, anchor.z), new Vector3(0.12f, 0.12f, 0.12f), RopeColor, false, false);

            var line = go.AddComponent<ClimbLine>();
            line.kind = ClimbLine.Kind.Rope;
            line.bottom = new Vector3(anchor.x, groundY, anchor.z);
            line.topY = anchor.y;
            line.hasTopExit = true;
            line.topExit = topExit;
        }

        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Color color, bool climbable = false, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(color);
            if (climbable) go.AddComponent<Climbable>();
            return go;
        }

        // ---------------------------------------------------------------- navigation

        static void BakeNavMesh(GameObject root)
        {
            var surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }
    }
}
