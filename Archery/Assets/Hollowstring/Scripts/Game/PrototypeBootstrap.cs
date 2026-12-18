using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Hollowstring
{
    /// <summary>
    /// Entry point for the prototype scene. Builds the greybox level, the player, camera rig,
    /// enemies, game manager and HUD in code, so the whole prototype lives in version-controlled
    /// scripts. Swap any piece for a prefab later.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class PrototypeBootstrap : MonoBehaviour
    {
        static readonly Color PlayerColor = new Color(0.24f, 0.42f, 0.28f);
        static readonly Color PlayerHoodColor = new Color(0.16f, 0.28f, 0.19f);
        static readonly Color SkinColor = new Color(0.85f, 0.68f, 0.55f);
        static readonly Color BowColor = new Color(0.36f, 0.23f, 0.12f);
        static readonly Color GuardColor = new Color(0.62f, 0.2f, 0.17f);
        static readonly Color ArcherColor = new Color(0.32f, 0.36f, 0.58f);
        static readonly Color HelmetColor = new Color(0.55f, 0.56f, 0.6f);
        static readonly Color GuardTint = new Color(1f, 0.38f, 0.32f);
        static readonly Color ArcherTint = new Color(0.45f, 0.6f, 1f);

        [Tooltip("Animated character for the player. Leave empty to use, in order: the Mixamo character built from " +
                 "Characters/Mixamo (Resources/MixamoCharacter), the Starter Assets robot if imported, or the placeholder capsule.")]
        public GameObject characterPrefab;

        [Tooltip("Animated character for the guards (tinted red, archers blue). Leave empty to reuse the player's character.")]
        public GameObject enemyCharacterPrefab;

        void Awake()
        {
            var level = PrototypeLevelBuilder.Build();
            List<ArrowType> arrowTypes = LoadArrowTypes();

            GameObject model = characterPrefab;
            if (model == null) model = Resources.Load<GameObject>("MixamoCharacter");
#if UNITY_EDITOR
            if (model == null) model = CharacterModel.FindStarterAssetsCharacter();
#endif
            if (model == null)
                Debug.Log("Hollowstring: no character model found, using the placeholder. Drop Mixamo files into " +
                          "Assets/Hollowstring/Characters/Mixamo (see the README there) for an animated character.");

            var player = CreatePlayer(level.playerSpawn, level.playerYaw, model, out var move, out var input, out var climb,
                out var bow, out var visibility, out var health);

            var cam = CreateCamera();
            move.Init(input, cam, climb, health);
            climb.Init(move, input);
            cam.Init(move, input);
            bow.Init(input, move, cam, health, arrowTypes);

            var game = new GameObject("Game");
            var gm = game.AddComponent<GameManager>();
            gm.Init(move, health, input);
            var hud = game.AddComponent<HUD>();
            hud.Init(move, bow, health, visibility, climb, cam);
            game.AddComponent<FeelDirector>().Init(cam);
            game.AddComponent<StealthAudio>();

            GameObject enemyModel = enemyCharacterPrefab != null ? enemyCharacterPrefab : model;
            ArrowType enemyArrow = arrowTypes.First();
            foreach (var spawn in level.enemies)
                CreateEnemy(spawn, enemyArrow, enemyModel, move, visibility);

            Physics.SyncTransforms();
        }

        static List<ArrowType> LoadArrowTypes()
        {
            var types = Resources.LoadAll<ArrowType>("ArrowTypes").ToList();
            if (types.Count == 0)
            {
                Debug.LogWarning("No ArrowType assets found in Resources/ArrowTypes; using built-in defaults.");
                types.Add(ArrowType.CreateStandard());
                types.Add(ArrowType.CreatePoison());
            }
            types.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            return types;
        }

        // ---------------------------------------------------------------- player

        static GameObject CreatePlayer(Vector3 position, float yaw, GameObject modelPrefab,
            out PlayerMovement move, out PlayerInputHandler input, out ClimbController climb,
            out BowController bow, out StealthVisibility visibility, out Health health)
        {
            var go = new GameObject("Player");
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            var cc = go.AddComponent<CharacterController>();
            cc.radius = 0.35f;
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;

            health = go.AddComponent<Health>();
            health.SetMax(100f);
            input = go.AddComponent<PlayerInputHandler>();
            move = go.AddComponent<PlayerMovement>();
            climb = go.AddComponent<ClimbController>();
            visibility = go.AddComponent<StealthVisibility>();
            bow = go.AddComponent<BowController>();

            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);

            var model = modelPrefab != null ? CharacterModel.Spawn(modelPrefab, visual) : null;
            var animator = model != null ? model.GetComponentInChildren<Animator>() : null;
            if (animator != null)
            {
                // Animated character: the Animator is driven from the movement state.
                var characterAnimator = animator.gameObject.AddComponent<CharacterAnimator>();
                characterAnimator.Init(move);
            }
            else
            {
                if (model != null) Object.Destroy(model);
                // Placeholder body, squashed while crouching.
                move.visualRoot = visual;
                Part(visual, PrimitiveType.Capsule, new Vector3(0f, 0.8f, 0f), new Vector3(0.66f, 0.8f, 0.66f), PlayerColor);
                Part(visual, PrimitiveType.Sphere, new Vector3(0f, 1.6f, 0.02f), Vector3.one * 0.3f, SkinColor);
                Part(visual, PrimitiveType.Sphere, new Vector3(0f, 1.64f, -0.04f), Vector3.one * 0.36f, PlayerHoodColor);
                var quiver = Part(visual, PrimitiveType.Cube, new Vector3(0.12f, 1.2f, -0.32f), new Vector3(0.14f, 0.55f, 0.14f), BowColor);
                quiver.transform.localRotation = Quaternion.Euler(0f, 0f, -15f);
            }

            // Bow arm: follows the aim pitch.
            var bowPivot = new GameObject("Bow Pivot").transform;
            bowPivot.SetParent(go.transform, false);
            bowPivot.localPosition = new Vector3(-0.12f, 1.42f, 0.15f);
            // Same bow model the archer carries; its string sits at z = 0.42 - 0.18 = 0.24.
            Transform pivotBow = WeaponProps.BuildBow(bowPivot);
            pivotBow.localPosition = new Vector3(0f, 0f, 0.42f);

            var nocked = new GameObject("Nocked Arrow").transform;
            nocked.SetParent(bowPivot, false);
            nocked.localPosition = new Vector3(0f, 0f, 0.55f);
            Arrow.BuildVisual(nocked, new Color(0.8f, 0.8f, 0.8f));
            nocked.gameObject.SetActive(false);

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(bowPivot, false);
            muzzle.localPosition = new Vector3(0f, 0f, 0.6f);

            bow.bowPivot = bowPivot;
            bow.nockedArrow = nocked;
            bow.muzzle = muzzle;

            // A character with a bow-aim animation holds the bow in its left hand instead. The pivot
            // stays (invisible) as the arrow spawn point, and arrows still fly along the camera's aim.
            if (animator != null && animator.isHuman && HasClip(animator, "Aim"))
            {
                Transform handBow = WeaponProps.BuildBow(go.transform);
                if (WeaponAttachment.Attach(handBow, animator, false, WeaponAttachment.Kind.Bow, go.transform, null))
                {
                    pivotBow.gameObject.SetActive(false);
                    nocked.gameObject.SetActive(false);
                    bow.nockedArrow = null;

                    // An arrow on the string between the hands while drawing; shots leave from its tip.
                    var handMuzzle = new GameObject("Hand Muzzle").transform;
                    handMuzzle.SetParent(go.transform, false);
                    go.AddComponent<HandNockedArrow>().Init(bow, animator, handBow, handMuzzle);
                    bow.muzzle = handMuzzle;
                }
                else
                {
                    Object.Destroy(handBow.gameObject);
                }
            }

            GameLayers.SetLayerRecursively(go, GameLayers.Player);
            return go;
        }

        static bool HasClip(Animator animator, string clipName)
        {
            var controller = animator.runtimeAnimatorController;
            return controller != null && controller.animationClips.Any(c => c != null && c.name == clipName);
        }

        static ThirdPersonCamera CreateCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            var rig = cam.GetComponent<ThirdPersonCamera>();
            if (rig == null) rig = cam.gameObject.AddComponent<ThirdPersonCamera>();
            return rig;
        }

        // ---------------------------------------------------------------- enemies

        static void CreateEnemy(PrototypeLevelBuilder.EnemySpawn spawn, ArrowType arrowType, GameObject modelPrefab, PlayerMovement player, StealthVisibility visibility)
        {
            Vector3 position = spawn.position;
            bool onNavMesh = NavMesh.SamplePosition(position, out NavMeshHit hit, 3f, NavMesh.AllAreas);
            if (onNavMesh) position = hit.position;
            else Debug.LogWarning($"{spawn.label}: no NavMesh near {spawn.position}; it will stand still.");

            var go = new GameObject(spawn.label);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, spawn.yaw, 0f));

            var health = go.AddComponent<Health>();
            health.SetMax(spawn.archer ? 70f : 100f);

            // Body collider stops below the head so headshots hit the head collider.
            var body = go.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, 0.75f, 0f);
            body.height = 1.5f;
            body.radius = 0.35f;
            var bodyHitbox = go.AddComponent<Hitbox>();
            bodyHitbox.owner = health;

            // Animated robot if available, otherwise a body built from shapes.
            var model = modelPrefab != null ? CharacterModel.Spawn(modelPrefab, go.transform) : null;
            var animator = model != null ? model.GetComponentInChildren<Animator>() : null;
            if (model != null && animator == null)
            {
                Object.Destroy(model);
                model = null;
            }
            if (model != null) CharacterModel.Tint(model, spawn.archer ? ArcherTint : GuardTint);

            Color tunic = spawn.archer ? ArcherColor : GuardColor;
            if (model == null)
                Part(go.transform, PrimitiveType.Capsule, new Vector3(0f, 0.78f, 0f), new Vector3(0.7f, 0.78f, 0.7f), tunic);

            // The head hitbox stays either way (hidden on the robot, whose own head sits in the same place).
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(go.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.63f, 0f);
            head.transform.localScale = Vector3.one * 0.38f;
            head.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(SkinColor);
            var headHitbox = head.AddComponent<Hitbox>();
            headHitbox.owner = health;
            headHitbox.isHead = true;
            headHitbox.damageMultiplier = 2f;

            if (model != null)
            {
                head.GetComponent<Renderer>().enabled = false;
            }
            else
            {
                // Helmet and a visor so you can read which way they face.
                Part(go.transform, PrimitiveType.Sphere, new Vector3(0f, 1.7f, -0.02f), new Vector3(0.42f, 0.3f, 0.42f), HelmetColor);
                Part(go.transform, PrimitiveType.Cube, new Vector3(0f, 1.62f, 0.19f), new Vector3(0.26f, 0.07f, 0.06f), new Color(0.15f, 0.15f, 0.15f));
            }

            if (onNavMesh)
            {
                var agent = go.AddComponent<NavMeshAgent>();
                agent.radius = 0.4f;
                agent.height = 1.8f;
                agent.angularSpeed = 400f;
                agent.acceleration = 12f;
                agent.stoppingDistance = 0.3f;
                agent.Warp(position);
            }

            var perception = go.AddComponent<EnemyPerception>();
            if (spawn.archer)
            {
                perception.viewDistance = 36f;
                perception.viewAngle = 100f;
            }

            var brain = go.AddComponent<EnemyBrain>();
            brain.Label = spawn.label;
            brain.isArcher = spawn.archer;
            brain.arrowType = arrowType;
            var points = new List<Vector3>();
            foreach (var p in spawn.waypoints)
                points.Add(NavMesh.SamplePosition(p, out NavMeshHit wp, 3f, NavMesh.AllAreas) ? wp.position : p);
            brain.waypoints = points.ToArray();
            brain.Init(player, visibility);

            if (animator != null)
                animator.gameObject.AddComponent<CharacterAnimator>().Init(go.GetComponent<NavMeshAgent>(), brain, health);

            // Weapons make the role readable at a glance: a bow in the archer's left hand, a sword in
            // the guards' right. On the robot they follow the hand bones; on the shape-built body
            // they're held at the side.
            Transform weapon = spawn.archer ? WeaponProps.BuildBow(go.transform) : WeaponProps.BuildSword(go.transform);
            var kind = spawn.archer ? WeaponAttachment.Kind.Bow : WeaponAttachment.Kind.Sword;
            bool inHand = animator != null && WeaponAttachment.Attach(weapon, animator, !spawn.archer, kind, go.transform, brain);
            if (!inHand)
            {
                weapon.localPosition = spawn.archer ? new Vector3(-0.42f, 1.1f, 0.1f) : new Vector3(0.42f, 0.9f, 0.15f);
                weapon.localRotation = Quaternion.identity;
            }

            GameLayers.SetLayerRecursively(go, GameLayers.Enemy);
        }

        // ---------------------------------------------------------------- helpers

        static GameObject Part(Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.Get(color);
            return go;
        }
    }
}
