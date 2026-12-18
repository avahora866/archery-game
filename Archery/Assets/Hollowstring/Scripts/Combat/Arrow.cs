using System.Collections.Generic;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// A physics arrow. The Rigidbody handles gravity and flight; each physics step we sweep a
    /// ray along the velocity before moving, which is a reliable stand-in for continuous collision
    /// detection on a thin, very fast object. The transform's origin is the arrow's tip.
    /// </summary>
    /// <summary>A hit by one of the player's arrows, for hit markers and hit-stop.</summary>
    public struct PlayerHitInfo
    {
        public Vector3 point;
        public bool headshot;
        public bool killed;
    }

    [RequireComponent(typeof(Rigidbody))]
    public class Arrow : MonoBehaviour
    {
        /// <summary>Raised when a player's arrow damages something (not for damage over time).</summary>
        public static event System.Action<PlayerHitInfo> PlayerHit;


        public const float Length = 0.8f;
        const float StuckLifetime = 120f;
        const float FlightLifetime = 15f;
        const int MaxStuckArrows = 150;

        /// <summary>Arrows stuck in the world, for pickup and cleanup.</summary>
        public static readonly List<Arrow> Stuck = new List<Arrow>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Stuck.Clear();
            PlayerHit = null;
        }

        public ArrowType Type { get; private set; }
        public bool IsStuck { get; private set; }
        public GameObject Owner { get; private set; }

        Rigidbody body;
        int hitMask;
        float damage;
        float spawnHeight;
        float spawnTime;
        float stuckTime;

        // Instead of parenting (which skews under non-uniformly scaled parents), stuck arrows
        // follow the transform they hit using a stored local offset.
        Transform attachedTo;
        Vector3 localPosition;
        Quaternion localRotation;
        Health attachedHealth;
        bool attachedToMover;

        public bool CanPickUp =>
            IsStuck && Type != null && Type.recoverable &&
            (attachedHealth == null || attachedHealth.IsDead || attachedHealth.GetComponent<TargetDummy>() != null);

        public static Arrow Spawn(ArrowType type, Vector3 position, Vector3 velocity, float damage, GameObject owner, int hitMask)
        {
            var go = new GameObject(type.displayName + " Arrow");
            go.layer = Mathf.Max(0, GameLayers.Arrow);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(velocity.normalized));
            BuildVisual(go.transform, type.color);

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.05f;
            rb.useGravity = true;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.freezeRotation = true;
            rb.linearVelocity = velocity;

            var arrow = go.AddComponent<Arrow>();
            arrow.body = rb;
            arrow.Type = type;
            arrow.damage = damage;
            arrow.Owner = owner;
            arrow.hitMask = hitMask;
            arrow.spawnHeight = position.y;
            arrow.spawnTime = Time.time;
            AddTrail(go);
            return arrow;
        }

        /// <summary>A faint, short streak so the arrow's arc is easy to follow.</summary>
        static void AddTrail(GameObject go)
        {
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.25f;
            trail.minVertexDistance = 0.1f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.025f), new Keyframe(1f, 0f));
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(0.35f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.sharedMaterial = ImpactFx.FxMaterial;
        }

        static readonly Dictionary<(Material, Color), Material> TintedHeads = new Dictionary<(Material, Color), Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetModelCache() => TintedHeads.Clear();

        /// <summary>
        /// Builds the arrow's look: the arrow model from Assets/Hollowstring/Models/Bow if there is one
        /// (its point tinted the arrow type's colour), otherwise boxes. Also used for the nocked arrow.
        /// </summary>
        public static void BuildVisual(Transform parent, Color headColor)
        {
            var model = Resources.Load<GameObject>("ArrowModel");
            if (model != null)
            {
                var copy = Object.Instantiate(model, parent, false);
                copy.name = "Model";
                GameLayers.SetLayerRecursively(copy, parent.gameObject.layer);
                foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (r.name == "Head") r.sharedMaterial = TintedHead(r.sharedMaterial, headColor);
                }
                return;
            }

            CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0f, -Length * 0.5f), new Vector3(0.025f, 0.025f, Length), new Color(0.55f, 0.4f, 0.25f));
            CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0f, -0.04f), new Vector3(0.06f, 0.02f, 0.1f), headColor);
            CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0f, -Length + 0.06f), new Vector3(0.005f, 0.08f, 0.12f), new Color(0.9f, 0.9f, 0.85f));
            CreatePart(parent, PrimitiveType.Cube, new Vector3(0f, 0f, -Length + 0.06f), new Vector3(0.08f, 0.005f, 0.12f), new Color(0.9f, 0.9f, 0.85f));
        }

        static Material TintedHead(Material source, Color color)
        {
            if (source == null) return MaterialLibrary.Get(color);
            if (TintedHeads.TryGetValue((source, color), out var tinted) && tinted != null) return tinted;
            tinted = new Material(source);
            tinted.SetColor("_BaseColor", color);
            TintedHeads[(source, color)] = tinted;
            return tinted;
        }

        static void CreatePart(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Color color)
        {
            var part = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.layer = parent.gameObject.layer;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;
            var r = part.GetComponent<Renderer>();
            r.sharedMaterial = MaterialLibrary.Get(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void FixedUpdate()
        {
            if (IsStuck) return;

            if (Time.time - spawnTime > FlightLifetime)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 velocity = body.linearVelocity;
            float speed = velocity.magnitude;
            if (speed < 0.01f) return;

            Vector3 direction = velocity / speed;
            float stepDistance = speed * Time.fixedDeltaTime;

            if (Physics.Raycast(body.position, direction, out RaycastHit hit, stepDistance, hitMask, QueryTriggerInteraction.Ignore)
                && !IsOwnCollider(hit.collider))
            {
                OnHit(hit, velocity);
                return;
            }

            body.rotation = Quaternion.LookRotation(direction);
        }

        void LateUpdate()
        {
            if (!IsStuck) return;

            if (attachedToMover)
            {
                if (attachedTo == null)
                {
                    Destroy(gameObject);
                    return;
                }
                transform.SetPositionAndRotation(attachedTo.TransformPoint(localPosition), attachedTo.rotation * localRotation);
            }

            if (Time.time - stuckTime > StuckLifetime) Destroy(gameObject);
        }

        bool IsOwnCollider(Collider c)
        {
            return Owner != null && c.transform.IsChildOf(Owner.transform);
        }

        void OnHit(RaycastHit hit, Vector3 velocity)
        {
            Vector3 direction = velocity.normalized;

            ImpactFx.Play(hit, direction);
            var trail = GetComponent<TrailRenderer>();
            if (trail != null) trail.emitting = false;

            // Stick: the tip sinks a little into the surface.
            IsStuck = true;
            stuckTime = Time.time;
            body.linearVelocity = Vector3.zero;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            transform.SetPositionAndRotation(hit.point + direction * 0.12f, Quaternion.LookRotation(direction));

            attachedTo = hit.collider.transform;
            localPosition = attachedTo.InverseTransformPoint(transform.position);
            localRotation = Quaternion.Inverse(attachedTo.rotation) * transform.rotation;

            var hitbox = hit.collider.GetComponent<Hitbox>();
            Health health = hitbox != null ? hitbox.owner : hit.collider.GetComponentInParent<Health>();
            attachedHealth = health;
            attachedToMover = health != null || hit.collider.attachedRigidbody != null || hit.collider.GetComponentInParent<MovingTarget>() != null;

            if (health != null)
            {
                ApplyDamage(health, hitbox, hit.point, direction);
            }
            else
            {
                // A miss is loud: arrows clattering on stone are what makes guards look around.
                NoiseSystem.Emit(hit.point, Type.impactNoiseRadius, NoiseKind.ArrowImpact, Owner);
            }

            Stuck.Add(this);
            if (Stuck.Count > MaxStuckArrows && Stuck[0] != null) Destroy(Stuck[0].gameObject);
        }

        void ApplyDamage(Health health, Hitbox hitbox, Vector3 point, Vector3 direction)
        {
            if (health.IsDead) return;

            bool headshot = hitbox != null && hitbox.isHead;
            float amount = damage * (hitbox != null ? hitbox.damageMultiplier : 1f);

            // Height gives a damage bonus.
            if (spawnHeight - point.y > 3f) amount *= 1.25f;

            // Headshots on unaware enemies are instant kills.
            var awareness = health.GetComponent<IAwareness>();
            if (headshot && awareness != null && awareness.IsUnawareOfPlayer)
                amount = Mathf.Max(amount, health.Current + 1f);

            health.TakeDamage(new DamageInfo
            {
                amount = amount,
                isHeadshot = headshot,
                silent = !Type.alertsOnHit,
                source = Owner,
                point = point,
                direction = direction
            });

            if (Type.effect == ArrowEffect.Poison && !health.IsDead)
                PoisonEffect.Apply(health, Type.effectDamagePerSecond, Type.effectDuration, Owner);

            if (Owner != null && Owner.layer == GameLayers.Player)
            {
                DamagePopups.ShowDamage(point, amount, headshot, health.IsDead);
                PlayerHit?.Invoke(new PlayerHitInfo { point = point, headshot = headshot, killed = health.IsDead });
            }

            NoiseSystem.Emit(point, 3f, NoiseKind.Combat, Owner);
        }

        void OnDestroy()
        {
            Stuck.Remove(this);
        }
    }
}
