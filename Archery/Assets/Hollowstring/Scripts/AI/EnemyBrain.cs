using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Hollowstring
{
    public enum AwarenessState
    {
        Unaware,
        Suspicious,
        Searching,
        Alerted
    }

    /// <summary>
    /// Simple state machine driving a NavMeshAgent:
    /// Unaware (patrol) → Suspicious (investigates) → Searching → Alerted (chases, attacks, raises the alarm).
    /// Enemies return to Searching then Unaware after a while, but stay more watchful.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(EnemyPerception))]
    public class EnemyBrain : MonoBehaviour, IAwareness
    {
        public static readonly List<EnemyBrain> All = new List<EnemyBrain>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        [Header("Patrol")]
        public Vector3[] waypoints = new Vector3[0];
        public float waitAtWaypoint = 2f;
        public float walkSpeed = 1.8f;

        [Header("Investigating")]
        public float suspiciousThreshold = 0.3f;
        public float investigateSpeed = 2.6f;
        public float lookAroundTime = 3f;
        public float searchDuration = 14f;
        public float searchRadius = 7f;

        [Header("Combat")]
        public float runSpeed = 4.8f;
        public float attackRange = 1.9f;
        public float attackDamage = 34f;
        public float attackWindup = 0.45f;
        public float attackCooldown = 1.3f;
        public float loseSightTime = 5f;
        public float shoutRadius = 20f;

        [Header("Archer")]
        public bool isArcher;
        public float archerRange = 40f;
        public float shootInterval = 2.4f;
        public float arrowSpeed = 42f;
        public float arrowDamage = 28f;
        public float archerSpreadDegrees = 2f;
        public ArrowType arrowType;

        public AwarenessState State { get; private set; } = AwarenessState.Unaware;
        public bool IsDead => health != null && health.IsDead;
        public bool IsUnawareOfPlayer => State == AwarenessState.Unaware || State == AwarenessState.Suspicious;
        public float Meter => perception != null ? perception.Meter : 0f;
        public bool IsAttacking => attackTimer > 0f;
        public string Label = "Guard";

        Health health;
        EnemyPerception perception;
        NavMeshAgent agent;
        PlayerMovement player;
        StealthVisibility playerVisibility;

        int waypointIndex;
        float waitTimer;
        float stateTimer;
        Vector3 stimulus;
        Vector3 lastKnownPlayerPosition;
        float timeSinceSeen;
        float attackTimer;
        float attackCooldownTimer;
        float searchPointTimer;
        Vector3 homePosition;
        Quaternion homeRotation;

        void Awake()
        {
            health = GetComponent<Health>();
            perception = GetComponent<EnemyPerception>();
            agent = GetComponent<NavMeshAgent>();
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnEnable()
        {
            All.Add(this);
            NoiseSystem.NoiseMade += OnNoise;
        }

        void OnDisable()
        {
            All.Remove(this);
            NoiseSystem.NoiseMade -= OnNoise;
        }

        void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
        }

        public void Init(PlayerMovement playerMovement, StealthVisibility visibility)
        {
            player = playerMovement;
            playerVisibility = visibility;
            homePosition = transform.position;
            homeRotation = transform.rotation;
            if (agent != null && agent.isOnNavMesh) agent.speed = walkSpeed;
        }

        bool AgentReady => agent != null && agent.enabled && agent.isOnNavMesh;

        void Update()
        {
            if (IsDead || player == null) return;
            float dt = Time.deltaTime;

            float meterMultiplier = State == AwarenessState.Searching ? 1.5f : 1f;
            bool decay = State != AwarenessState.Alerted;
            EnemyBrain corpse = perception.Tick(dt, player, playerVisibility, meterMultiplier, decay);

            if (corpse != null && State != AwarenessState.Alerted)
            {
                // Finding a body puts them on edge: go and look, then search.
                perception.watchfulness += 0.25f;
                BeginSuspicious(corpse.transform.position, true);
            }

            if (perception.Meter >= 1f && State != AwarenessState.Alerted)
                BecomeAlerted(perception.LastSeenPosition, true);

            switch (State)
            {
                case AwarenessState.Unaware: TickUnaware(dt); break;
                case AwarenessState.Suspicious: TickSuspicious(dt); break;
                case AwarenessState.Searching: TickSearching(dt); break;
                case AwarenessState.Alerted: TickAlerted(dt); break;
            }
        }

        // ---------------------------------------------------------------- states

        void TickUnaware(float dt)
        {
            if (perception.Meter >= suspiciousThreshold)
            {
                BeginSuspicious(perception.LastSeenPosition, false);
                return;
            }

            if (!AgentReady || waypoints.Length == 0)
            {
                // Sentries hold their post and face their original direction.
                if (AgentReady && (transform.position - homePosition).sqrMagnitude > 1f)
                    MoveTo(homePosition, walkSpeed);
                else
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, homeRotation, 120f * dt);
                return;
            }

            if (AgentArrived(0.1f))
            {
                waitTimer += dt;
                if (waitTimer >= waitAtWaypoint)
                {
                    waitTimer = 0f;
                    waypointIndex = (waypointIndex + 1) % waypoints.Length;
                    MoveTo(waypoints[waypointIndex], walkSpeed);
                }
            }
        }

        enum SuspicionPhase { Staring, Walking, LookingAround }
        SuspicionPhase suspicionPhase;

        void BeginSuspicious(Vector3 position, bool investigateImmediately)
        {
            stimulus = position;

            if (State == AwarenessState.Suspicious)
            {
                // Already on edge: just follow the newest clue.
                if (suspicionPhase == SuspicionPhase.Walking) MoveTo(stimulus, investigateSpeed);
                else if (suspicionPhase == SuspicionPhase.LookingAround) StartInvestigating();
                return;
            }

            State = AwarenessState.Suspicious;
            if (AgentReady) agent.ResetPath();
            if (investigateImmediately)
            {
                StartInvestigating();
            }
            else
            {
                suspicionPhase = SuspicionPhase.Staring;
                stateTimer = 0f;
            }
        }

        void StartInvestigating()
        {
            suspicionPhase = SuspicionPhase.Walking;
            stateTimer = 0f;
            if (!MoveTo(stimulus, investigateSpeed)) suspicionPhase = SuspicionPhase.LookingAround;
        }

        void TickSuspicious(float dt)
        {
            stateTimer += dt;

            switch (suspicionPhase)
            {
                case SuspicionPhase.Staring:
                    // Stop and stare at what caught their attention, then go and look.
                    FaceTowards(stimulus, dt);
                    if (stateTimer >= 1.2f) StartInvestigating();
                    break;

                case SuspicionPhase.Walking:
                    if (!AgentReady || AgentArrived(0.5f) || stateTimer > 20f)
                    {
                        suspicionPhase = SuspicionPhase.LookingAround;
                        stateTimer = 0f;
                    }
                    break;

                case SuspicionPhase.LookingAround:
                    transform.Rotate(0f, 70f * dt, 0f);
                    if (stateTimer >= lookAroundTime)
                    {
                        perception.watchfulness += 0.1f;
                        ReturnToPatrol();
                    }
                    break;
            }
        }

        void BeginSearching(Vector3 center)
        {
            State = AwarenessState.Searching;
            stimulus = center;
            stateTimer = 0f;
            searchPointTimer = 0f;
            perception.Meter = Mathf.Min(perception.Meter, 0.6f);
        }

        void TickSearching(float dt)
        {
            stateTimer += dt;
            searchPointTimer -= dt;

            if (searchPointTimer <= 0f || (AgentReady && AgentArrived(0.3f)))
            {
                searchPointTimer = 4f;
                Vector2 r = Random.insideUnitCircle * searchRadius;
                Vector3 p = stimulus + new Vector3(r.x, 0f, r.y);
                if (NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                    MoveTo(hit.position, investigateSpeed);
            }

            if (!AgentReady) transform.Rotate(0f, 60f * dt, 0f);

            if (stateTimer >= searchDuration)
            {
                perception.watchfulness += 0.15f;
                ReturnToPatrol();
            }
        }

        void BecomeAlerted(Vector3 playerPosition, bool shout)
        {
            bool wasAlerted = State == AwarenessState.Alerted;
            State = AwarenessState.Alerted;
            perception.Meter = 1f;
            lastKnownPlayerPosition = playerPosition;
            timeSinceSeen = 0f;

            if (!wasAlerted)
            {
                GameManager.Instance?.ReportAlert(this);
                if (shout) NoiseSystem.Emit(transform.position, shoutRadius, NoiseKind.Shout, gameObject);
            }
        }

        void TickAlerted(float dt)
        {
            if (perception.CanSeePlayer)
            {
                lastKnownPlayerPosition = player.transform.position;
                timeSinceSeen = 0f;
            }
            else
            {
                timeSinceSeen += dt;
            }

            if (timeSinceSeen > loseSightTime)
            {
                BeginSearching(lastKnownPlayerPosition);
                return;
            }

            attackCooldownTimer -= dt;

            if (isArcher)
            {
                TickArcher(dt);
                return;
            }

            Vector3 toPlayer = player.transform.position - transform.position;
            float distance = toPlayer.magnitude;

            if (attackTimer > 0f)
            {
                // Wind-up: stand and swing.
                if (AgentReady) agent.ResetPath();
                FaceTowards(player.transform.position, dt);
                attackTimer -= dt;
                if (attackTimer <= 0f)
                {
                    attackCooldownTimer = attackCooldown;
                    if (distance <= attackRange + 0.4f && perception.CanSeePlayer)
                    {
                        player.GetComponent<Health>().TakeDamage(new DamageInfo
                        {
                            amount = attackDamage,
                            source = gameObject,
                            point = player.transform.position + Vector3.up,
                            direction = toPlayer.normalized
                        });
                    }
                    NoiseSystem.Emit(transform.position, 8f, NoiseKind.Combat, gameObject);
                }
                return;
            }

            if (distance <= attackRange && perception.CanSeePlayer && Mathf.Abs(toPlayer.y) < 1.5f)
            {
                if (attackCooldownTimer <= 0f) attackTimer = attackWindup;
                if (AgentReady) agent.ResetPath();
                FaceTowards(player.transform.position, dt);
                return;
            }

            if (!MoveTo(lastKnownPlayerPosition, runSpeed))
            {
                // The player is somewhere we can't path to (a roof, a tower). Get as close as we can.
                if (NavMesh.SamplePosition(lastKnownPlayerPosition, out NavMeshHit hit, 6f, NavMesh.AllAreas))
                    MoveTo(hit.position, runSpeed);
                FaceTowards(player.transform.position, dt);
            }
        }

        void TickArcher(float dt)
        {
            float distance = Vector3.Distance(player.transform.position, transform.position);
            if (perception.CanSeePlayer && distance <= archerRange)
            {
                if (AgentReady) agent.ResetPath();
                FaceTowards(player.transform.position, dt);
                if (attackCooldownTimer <= 0f)
                {
                    attackCooldownTimer = shootInterval;
                    ShootAtPlayer();
                }
            }
            else if (AgentReady)
            {
                MoveTo(lastKnownPlayerPosition, runSpeed);
            }
        }

        void ShootAtPlayer()
        {
            if (arrowType == null) return;

            Vector3 origin = perception.EyePosition + transform.forward * 0.5f - Vector3.up * 0.15f;
            Vector3 target = player.transform.position + Vector3.up * 1.1f;

            // Lead the target, then solve for the launch angle under gravity.
            float flightTime = Vector3.Distance(origin, target) / arrowSpeed;
            target += new Vector3(player.Velocity.x, 0f, player.Velocity.z) * flightTime;
            Vector3 dir = BallisticDirection(origin, target, arrowSpeed);
            dir = Quaternion.Euler(Random.Range(-archerSpreadDegrees, archerSpreadDegrees), Random.Range(-archerSpreadDegrees, archerSpreadDegrees), 0f) * dir;

            Arrow.Spawn(arrowType, origin, dir * arrowSpeed, arrowDamage, gameObject, GameLayers.EnemyArrowMask);
            NoiseSystem.Emit(origin, 3f, NoiseKind.BowRelease, gameObject);
        }

        static Vector3 BallisticDirection(Vector3 from, Vector3 to, float speed)
        {
            Vector3 delta = to - from;
            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            float x = flat.magnitude;
            float y = delta.y;
            float g = -Physics.gravity.y;
            float v2 = speed * speed;
            float discriminant = v2 * v2 - g * (g * x * x + 2f * y * v2);
            if (x < 0.01f || discriminant < 0f) return delta.normalized;

            float angle = Mathf.Atan((v2 - Mathf.Sqrt(discriminant)) / (g * x));
            return (flat.normalized * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)).normalized;
        }

        void ReturnToPatrol()
        {
            State = AwarenessState.Unaware;
            waitTimer = 0f;
            if (waypoints.Length > 0) MoveTo(waypoints[waypointIndex], walkSpeed);
        }

        // ---------------------------------------------------------------- reactions

        void OnNoise(NoiseEvent e)
        {
            if (IsDead || e.source == gameObject) return;
            float distance = Vector3.Distance(e.position, transform.position);
            if (distance > e.radius) return;

            if (e.kind == NoiseKind.Shout)
            {
                // An ally raised the alarm: join the fight at the last place they saw the player.
                var ally = e.source != null ? e.source.GetComponent<EnemyBrain>() : null;
                Vector3 target = ally != null ? ally.lastKnownPlayerPosition : e.position;
                BecomeAlerted(target, false);
                return;
            }

            // Noises from other enemies (their own footsteps, fights) don't count, except combat.
            bool fromPlayer = e.source != null && player != null && e.source == player.gameObject;
            if (!fromPlayer && e.kind != NoiseKind.ArrowImpact && e.kind != NoiseKind.Combat) return;

            switch (State)
            {
                case AwarenessState.Alerted:
                    if (fromPlayer && !perception.CanSeePlayer) lastKnownPlayerPosition = e.position;
                    break;
                case AwarenessState.Searching:
                    stimulus = e.position;
                    searchPointTimer = 0f;
                    break;
                default:
                    BeginSuspicious(e.position, false);
                    perception.Meter = Mathf.Max(perception.Meter, suspiciousThreshold);
                    break;
            }
        }

        void OnDamaged(DamageInfo info)
        {
            if (IsDead || info.isDamageOverTime) return;

            Vector3 shooter = info.source != null ? info.source.transform.position : info.point - info.direction * 10f;

            if (info.silent)
            {
                // Something stung them (poison): suspicious, looking back along the arrow's path.
                if (State == AwarenessState.Unaware || State == AwarenessState.Suspicious)
                    BeginSuspicious(info.point - info.direction * 6f, false);
                return;
            }

            // A real hit: they know roughly where it came from.
            Vector2 jitter = Random.insideUnitCircle * 3f;
            BecomeAlerted(shooter + new Vector3(jitter.x, 0f, jitter.y), true);
        }

        void OnDied(DamageInfo info)
        {
            State = AwarenessState.Unaware;
            if (agent != null) agent.enabled = false;
            GameManager.Instance?.ReportKill(this);
            StartCoroutine(Topple(info.direction));
        }

        IEnumerator Topple(Vector3 hitDirection)
        {
            Vector3 dir = new Vector3(hitDirection.x, 0f, hitDirection.z);
            if (dir.sqrMagnitude < 0.01f) dir = -transform.forward;
            Vector3 axis = Vector3.Cross(Vector3.up, dir.normalized);

            Quaternion start = transform.rotation;
            Quaternion end = Quaternion.AngleAxis(85f, axis) * start;
            Vector3 startPos = transform.position;
            Vector3 endPos = startPos + Vector3.up * 0.25f;

            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                float e = t * t;
                transform.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, e), Quaternion.Slerp(start, end, e));
                yield return null;
            }
            transform.SetPositionAndRotation(endPos, end);
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>True once the agent has no path left or is within tolerance of its destination.</summary>
        bool AgentArrived(float tolerance)
        {
            if (agent.pathPending) return false;
            return !agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + tolerance;
        }

        bool MoveTo(Vector3 destination, float speed)
        {
            if (!AgentReady) return false;
            agent.speed = speed;
            if (!NavMesh.SamplePosition(destination, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) return false;

            // Chasing calls this every frame. Re-pathing every frame makes agents hitch, so only
            // ask for a new path once the target has actually moved.
            if ((agent.hasPath || agent.pathPending) && (agent.destination - hit.position).sqrMagnitude < 0.36f)
                return true;
            return agent.SetDestination(hit.position);
        }

        void FaceTowards(Vector3 position, float dt)
        {
            Vector3 dir = position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            // While the agent is walking it steers the body itself; turning it here as well makes
            // the guard twitch between the two.
            if (AgentReady && agent.hasPath && agent.velocity.sqrMagnitude > 0.04f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 300f * dt);
        }
    }
}
