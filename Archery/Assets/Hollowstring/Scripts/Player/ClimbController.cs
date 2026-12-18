using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Climbing, ledges and vaulting, driven by raycasts:
    /// - Climbing: free movement on any surface with a <see cref="Climbable"/> component, snapped to its normal.
    /// - Ledges: grab any ledge in reach (climbable or not), shimmy left/right (round corners), pull up.
    /// - Vault / mantle: waist-to-chest-high obstacles, on jump or automatically while sprinting.
    /// The character is moved directly while in these states; <see cref="PlayerMovement"/> owns the state.
    /// </summary>
    [RequireComponent(typeof(PlayerMovement))]
    public class ClimbController : MonoBehaviour
    {
        [Header("Climbing")]
        public float climbSpeed = 2.2f;
        public float chestHeight = 1.2f;
        public float wallProbeDistance = 0.7f;

        [Header("Ledges")]
        [Tooltip("How far the hands are above the feet while hanging.")]
        public float hangHeight = 1.95f;
        public float shimmySpeed = 1.6f;
        public float pullUpDuration = 0.75f;
        public float grabMinHeight = 1.3f;
        public float grabMaxHeight = 2.4f;

        [Header("Vault and mantle")]
        public float minObstacleHeight = 0.4f;
        public float maxVaultHeight = 1.25f;
        public float maxMantleHeight = 1.6f;
        public float maxVaultDepth = 1.1f;
        public float vaultDuration = 0.6f;
        public float mantleDuration = 0.6f;
        public float autoVaultDistance = 0.45f;
        [Tooltip("How far ahead a jump looks for something to vault, per m/s of speed, on top of the 1 m reach from standing.")]
        public float jumpVaultReachPerSpeed = 0.35f;
        [Tooltip("Seconds after a jump during which running into a low wall still vaults it.")]
        public float airVaultWindow = 0.5f;

        [Header("Stamina cost (per second, or per action)")]
        public float climbDrain = 0.06f;
        public float hangDrain = 0.035f;
        public float jumpOffCost = 0.1f;
        public float regrabCooldown = 0.35f;

        [Header("Ladders and ropes")]
        public float ladderClimbSpeed = 0.9f;
        public float ropeClimbSpeed = 0.6f;
        [Tooltip("How close (m, sideways) the character must be to a ladder or rope to grab it.")]
        public float lineGrabRadius = 0.75f;
        public float ropeTurnSpeed = 120f;

        struct Ledge
        {
            public Vector3 point;
            public Vector3 normal;
            public Vector3 standPoint;
            public bool standCrouched;
        }

        PlayerMovement move;
        PlayerInputHandler input;
        CharacterController controller;

        Vector3 wallNormal;
        Ledge currentLedge;
        float stateTime;
        float cooldownUntil;
        ClimbLine line;
        Vector3 lineFacing;

        const float LadderStandOff = 0.4f;
        // The rope clip's hands are right above its feet, so the body hangs almost on the rope.
        const float RopeStandOff = 0.1f;

        // Scripted moves (pull-up, vault, mantle) follow a quadratic Bezier curve.
        Vector3 moveStart, moveControl, moveEnd;
        Quaternion moveStartRotation, moveEndRotation;
        float moveT, moveDuration;
        bool moveEndCrouched;
        Vector3 moveExitVelocity;

        public string DebugStatus { get; private set; } = "";

        float Radius => controller.radius;
        float WallOffset => controller.radius + 0.08f;
        static int Mask => GameLayers.WorldMask;

        public void Init(PlayerMovement movement, PlayerInputHandler playerInput)
        {
            move = movement;
            input = playerInput;
            controller = GetComponent<CharacterController>();
        }

        // ---------------------------------------------------------------- entry points

        public bool TryStartFromGround(Vector3 inputDir)
        {
            if (Time.time < cooldownUntil) return false;
            Vector3 dir = inputDir.sqrMagnitude > 0.01f ? Flat(inputDir) : Flat(transform.forward);

            // Moving fast, a jump pressed a step or two early still vaults: the reach grows with speed.
            float reach = 1.0f + move.HorizontalSpeed * jumpVaultReachPerSpeed;
            if (TryVaultOrMantle(dir, reach)) return true;

            if (ProbeWall(transform.position, chestHeight, dir, wallProbeDistance, true, out RaycastHit hit) &&
                Vector3.Dot(dir, -Flat(hit.normal)) > 0.5f)
            {
                StartClimb(hit, true);
                return true;
            }
            return false;
        }

        public bool TryAutoVault(Vector3 inputDir)
        {
            if (Time.time < cooldownUntil || inputDir.sqrMagnitude < 0.01f) return false;
            return TryVaultOrMantle(Flat(inputDir), autoVaultDistance);
        }

        /// <summary>
        /// Shortly after a jump, a low wall coming up ahead is vaulted instead of being hopped or
        /// bumped into. Heights are measured from the ground the jump left from.
        /// </summary>
        public bool TryAirVault(Vector3 inputDir, float takeoffY, float timeSinceJump)
        {
            if (Time.time < cooldownUntil || inputDir.sqrMagnitude < 0.01f || timeSinceJump > airVaultWindow) return false;
            return TryVaultOrMantle(Flat(inputDir), 0.5f, takeoffY);
        }

        /// <summary>Length of the vault or mantle in progress, for fitting its animation.</summary>
        public float ScriptedMoveDuration => moveDuration;
        /// <summary>True during a vault (over the top), false during a mantle (up onto it).</summary>
        public bool IsVault { get; private set; }

        public bool TryAirGrab(Vector3 inputDir)
        {
            if (Time.time < cooldownUntil || inputDir.sqrMagnitude < 0.01f) return false;
            Vector3 facing = Flat(inputDir);
            Vector3 feet = transform.position;

            if (FindLedge(feet, facing, grabMinHeight, grabMaxHeight, out Ledge ledge) &&
                move.IsSpaceFree(HangFeet(ledge), move.standHeight - 0.1f))
            {
                EnterHang(ledge);
                return true;
            }

            if (ProbeWall(feet, chestHeight, facing, WallOffset + 0.15f, true, out RaycastHit hit) &&
                Vector3.Dot(facing, -Flat(hit.normal)) > 0.5f)
            {
                StartClimb(hit, false);
                return true;
            }
            return false;
        }

        public void Tick(float dt)
        {
            stateTime += dt;
            switch (move.State)
            {
                case MovementState.Climbing: TickClimbing(dt); break;
                case MovementState.Hanging: TickHanging(dt); break;
                case MovementState.Vaulting: TickScriptedMove(dt); break;
                case MovementState.Ladder:
                case MovementState.Rope: TickLine(dt); break;
            }
        }

        // ---------------------------------------------------------------- ladders and ropes

        /// <summary>
        /// Grab a ladder or rope: on the ground by walking into it, in the air by passing close to it.
        /// </summary>
        public bool TryGrabLine(Vector3 inputDir, bool airborne)
        {
            if (Time.time < cooldownUntil || ClimbLine.All.Count == 0) return false;
            Vector3 feet = transform.position;
            Vector3 dir = Flat(inputDir);

            foreach (var l in ClimbLine.All)
            {
                float maxFeet = MaxFeet(l);

                // Standing at the top of a ladder and walking off the edge onto it: climb down.
                if (!airborne && l.kind == ClimbLine.Kind.Ladder && Mathf.Abs(feet.y - l.topY) < 0.35f)
                {
                    Vector3 fromLine = feet - l.bottom;
                    fromLine.y = 0f;
                    Vector3 ladderFace = Flat(l.facing);
                    if (fromLine.magnitude < 1.1f && Vector3.Dot(fromLine, ladderFace) > 0f && Vector3.Dot(dir, -ladderFace) > 0.6f)
                    {
                        line = l;
                        lineFacing = ladderFace;
                        move.SetState(MovementState.Ladder);
                        PlaceOnLine(maxFeet);
                        transform.rotation = Quaternion.LookRotation(lineFacing);
                        stateTime = 0f;
                        DebugStatus = "Ladder";
                        return true;
                    }
                }

                if (feet.y < l.bottom.y - 0.6f || feet.y > maxFeet + 0.2f) continue;
                Vector3 toLine = l.bottom - feet;
                toLine.y = 0f;
                if (toLine.magnitude > lineGrabRadius) continue;

                Vector3 face;
                if (l.kind == ClimbLine.Kind.Ladder)
                {
                    face = Flat(l.facing);
                    // Only from the climbing side, and on the ground only when walking into it.
                    if (Vector3.Dot(-toLine, face) > 0.15f) continue;
                    if (!airborne && Vector3.Dot(dir, face) < 0.5f) continue;
                }
                else
                {
                    face = toLine.sqrMagnitude > 0.01f ? Flat(toLine) : Flat(transform.forward);
                    if (!airborne && (dir == Vector3.zero || Vector3.Dot(dir, face) < 0.6f)) continue;
                }

                line = l;
                lineFacing = face;
                move.SetState(l.kind == ClimbLine.Kind.Ladder ? MovementState.Ladder : MovementState.Rope);
                PlaceOnLine(Mathf.Clamp(feet.y, l.bottom.y, maxFeet));
                transform.rotation = Quaternion.LookRotation(lineFacing);
                stateTime = 0f;
                DebugStatus = l.kind == ClimbLine.Kind.Ladder ? "Ladder" : "Rope";
                return true;
            }
            return false;
        }

        /// <summary>The ladder or rope being climbed, if any.</summary>
        public ClimbLine CurrentLine => move.State == MovementState.Ladder || move.State == MovementState.Rope ? line : null;

        // Hands reach about 1.8 m above the feet: on a ladder the feet stop a rung below the top,
        // on a rope with the hands just under the knot.
        static float MaxFeet(ClimbLine l) => l.topY - (l.kind == ClimbLine.Kind.Ladder ? 1.0f : 1.6f);

        void PlaceOnLine(float feetY)
        {
            float standOff = line.kind == ClimbLine.Kind.Ladder ? LadderStandOff : RopeStandOff;
            Vector3 axis = new Vector3(line.bottom.x, feetY, line.bottom.z);
            move.SetPosition(axis - lineFacing * standOff);
        }

        void TickLine(float dt)
        {
            if (line == null || !line.isActiveAndEnabled) { LetGoOfLine(Vector3.zero); return; }
            bool ladder = line.kind == ClimbLine.Kind.Ladder;
            Vector2 m = input.Move;

            if (input.JumpPressed)
            {
                // Off a ladder backwards; off a rope forwards, or backwards when pulling back.
                Vector3 away = ladder || m.y < -0.1f ? -lineFacing : lineFacing;
                move.ConsumeStamina(jumpOffCost);
                transform.rotation = Quaternion.LookRotation(away);
                move.LaunchAirborne(away * 3.5f + Vector3.up * 4f);
                cooldownUntil = Time.time + regrabCooldown;
                line = null;
                DebugStatus = "";
                return;
            }
            if (input.CrouchPressed) { LetGoOfLine(ladder ? -lineFacing * 0.5f : Vector3.zero); return; }
            // Half the wall's drain: hands and feet both have something to hold.
            if (move.ConsumeStamina(climbDrain * 0.5f * dt)) { LetGoOfLine(ladder ? -lineFacing * 0.5f : Vector3.zero); return; }

            // On a rope, left and right walk round it.
            if (!ladder && Mathf.Abs(m.x) > 0.1f)
                lineFacing = Quaternion.AngleAxis(-m.x * ropeTurnSpeed * dt, Vector3.up) * lineFacing;

            float feetY = transform.position.y;
            float maxFeet = MaxFeet(line);
            float speed = ladder ? ladderClimbSpeed : ropeClimbSpeed;

            if (m.y > 0.1f && line.hasTopExit && feetY >= Mathf.Min(maxFeet, line.topExit.y - 1.2f) - 0.01f &&
                move.IsSpaceFree(line.topExit, move.standHeight))
            {
                // Step or pull up onto what the line leads to.
                Vector3 exit = line.topExit;
                Vector3 control = new Vector3(transform.position.x, exit.y + 0.5f, transform.position.z);
                Vector3 exitFacing = Flat(exit - transform.position);
                line = null;
                IsVault = false;
                StartScriptedMove(exit, control, pullUpDuration, false, exitFacing == Vector3.zero ? lineFacing : exitFacing, Vector3.zero);
                DebugStatus = "Climbing off";
                return;
            }

            if (m.y < -0.1f && feetY <= line.bottom.y + 0.02f &&
                Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, 0.35f, Mask, QueryTriggerInteraction.Ignore))
            {
                move.FinishClimbMove(false, Vector3.zero);
                line = null;
                DebugStatus = "";
                return;
            }

            feetY = Mathf.Clamp(feetY + m.y * speed * dt, line.bottom.y, maxFeet);
            PlaceOnLine(feetY);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lineFacing), 1f - Mathf.Exp(-15f * dt));
        }

        void LetGoOfLine(Vector3 push)
        {
            move.LaunchAirborne(push);
            cooldownUntil = Time.time + regrabCooldown;
            line = null;
            DebugStatus = "";
        }

        // ---------------------------------------------------------------- climbing

        void StartClimb(RaycastHit hit, bool fromGround)
        {
            wallNormal = Flat(hit.normal);
            Vector3 feet = hit.point + wallNormal * WallOffset - Vector3.up * chestHeight;
            if (fromGround) feet.y = Mathf.Max(feet.y, transform.position.y + 0.2f);

            move.SetState(MovementState.Climbing);
            move.SetPosition(feet);
            transform.rotation = Quaternion.LookRotation(-wallNormal);
            stateTime = 0f;
            DebugStatus = "Climbing";
        }

        void TickClimbing(float dt)
        {
            if (input.JumpPressed) { JumpOff(); return; }
            if (input.CrouchPressed) { LetGo(); return; }
            if (move.ConsumeStamina(climbDrain * dt)) { LetGo(); return; }

            Vector2 m = input.Move;
            Vector3 feet = transform.position;
            Vector3 facing = -wallNormal;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            float vertical = m.y * climbSpeed * dt;

            if (m.y > 0.1f)
            {
                bool wallAtHead = ProbeWall(feet, hangHeight + 0.05f, facing, wallProbeDistance, false, out RaycastHit headHit);
                bool headIsClimbable = wallAtHead && headHit.collider.GetComponentInParent<Climbable>() != null;
                if (!headIsClimbable)
                {
                    // The climbable surface ends above us: grab the top if there is one, otherwise stop.
                    if (!wallAtHead && FindLedge(feet, facing, grabMinHeight, grabMaxHeight, out Ledge ledge))
                    {
                        EnterHang(ledge);
                        return;
                    }
                    vertical = 0f;
                }
            }
            else if (m.y < -0.1f)
            {
                if (Physics.Raycast(feet + Vector3.up * 0.1f, Vector3.down, out RaycastHit ground, 0.25f, Mask, QueryTriggerInteraction.Ignore)
                    && ground.normal.y > 0.7f)
                {
                    move.FinishClimbMove(false, Vector3.zero);
                    DebugStatus = "";
                    return;
                }
            }

            Vector3 next = feet + Vector3.up * vertical;
            Vector3 normal = wallNormal;

            if (Mathf.Abs(m.x) > 0.1f)
            {
                float side = Mathf.Sign(m.x);
                if (TryInnerCorner(next, normal, side, chestHeight, true, out Vector3 cornerFeet, out Vector3 cornerNormal))
                {
                    next = cornerFeet;
                    normal = cornerNormal;
                }
                else
                {
                    Vector3 candidate = next + right * (m.x * climbSpeed * dt);
                    if (ProbeWall(candidate, chestHeight, facing, wallProbeDistance, true, out _))
                        next = candidate;
                    else if (TryOuterCorner(next, normal, side, chestHeight, true, out cornerFeet, out cornerNormal))
                    {
                        next = cornerFeet;
                        normal = cornerNormal;
                    }
                }
            }

            // Re-snap to the wall so we follow its surface.
            if (ProbeWall(next, chestHeight, -normal, wallProbeDistance, true, out RaycastHit snap))
            {
                wallNormal = Flat(snap.normal);
                next = snap.point + wallNormal * WallOffset - Vector3.up * chestHeight;
            }
            else
            {
                // Moved off the climbable area (for example below the bottom of some vines).
                if (!ProbeWall(feet, chestHeight, facing, wallProbeDistance, true, out _)) { LetGo(); return; }
                next = feet;
            }

            // Don't slide into neighbouring geometry (an adjoining wall, an overhang).
            if (!move.IsSpaceFree(next, move.standHeight) && move.IsSpaceFree(feet, move.standHeight))
            {
                next = feet;
                wallNormal = -facing;
            }

            move.SetPosition(next);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-wallNormal), 1f - Mathf.Exp(-15f * dt));
        }

        void JumpOff()
        {
            move.ConsumeStamina(jumpOffCost);
            Vector3 away = wallNormal;
            transform.rotation = Quaternion.LookRotation(away);
            move.LaunchAirborne(away * 3.5f + Vector3.up * 4f);
            cooldownUntil = Time.time + regrabCooldown;
            DebugStatus = "";
        }

        void LetGo()
        {
            move.LaunchAirborne(wallNormal * 0.5f);
            cooldownUntil = Time.time + regrabCooldown;
            DebugStatus = "";
        }

        // ---------------------------------------------------------------- ledges

        Vector3 HangFeet(Ledge ledge) => ledge.point + ledge.normal * WallOffset - Vector3.up * hangHeight;

        void EnterHang(Ledge ledge)
        {
            currentLedge = ledge;
            wallNormal = ledge.normal;
            move.SetState(MovementState.Hanging);
            move.SetPosition(HangFeet(ledge));
            transform.rotation = Quaternion.LookRotation(-ledge.normal);
            stateTime = 0f;
            DebugStatus = "Hanging";
        }

        void TickHanging(float dt)
        {
            if (move.ConsumeStamina(hangDrain * dt)) { LetGo(); return; }

            Vector2 m = input.Move;
            if (input.JumpPressed || input.ForwardPressed || (m.y > 0.5f && stateTime > 0.45f))
            {
                PullUp(currentLedge);
                return;
            }

            if (input.CrouchPressed) { LetGo(); return; }

            Vector3 feet = transform.position;
            Vector3 facing = -wallNormal;

            if (input.BackPressed || (m.y < -0.5f && stateTime > 0.3f))
            {
                // Climb down onto the wall below if it is climbable, otherwise drop.
                if (ProbeWall(feet, chestHeight, facing, wallProbeDistance, true, out RaycastHit wall))
                    StartClimb(wall, false);
                else
                    LetGo();
                return;
            }

            if (Mathf.Abs(m.x) < 0.1f) return;

            float side = Mathf.Sign(m.x);
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            float handProbe = hangHeight - 0.25f;
            float min = hangHeight - 0.35f, max = hangHeight + 0.35f;

            if (TryInnerCorner(feet, wallNormal, side, handProbe, false, out Vector3 cornerFeet, out Vector3 cornerNormal) &&
                FindLedge(cornerFeet, -cornerNormal, min, max, out Ledge cornerLedge))
            {
                SnapToLedge(cornerLedge);
                return;
            }

            Vector3 candidate = feet + right * (m.x * shimmySpeed * dt);
            if (FindLedge(candidate, facing, min, max, out Ledge next))
            {
                SnapToLedge(next);
            }
            else if (TryOuterCorner(feet, wallNormal, side, handProbe, false, out cornerFeet, out cornerNormal) &&
                     FindLedge(cornerFeet, -cornerNormal, min, max, out cornerLedge))
            {
                SnapToLedge(cornerLedge);
            }
        }

        void SnapToLedge(Ledge ledge)
        {
            Vector3 feet = HangFeet(ledge);
            if (!move.IsSpaceFree(feet, move.standHeight - 0.1f) && move.IsSpaceFree(transform.position, move.standHeight - 0.1f))
                return;

            currentLedge = ledge;
            wallNormal = ledge.normal;
            move.SetPosition(HangFeet(ledge));
            transform.rotation = Quaternion.LookRotation(-ledge.normal);
        }

        void PullUp(Ledge ledge)
        {
            Vector3 feet = transform.position;
            Vector3 control = new Vector3(feet.x, ledge.point.y + 0.5f, feet.z);
            IsVault = false;
            StartScriptedMove(ledge.standPoint, control, pullUpDuration, ledge.standCrouched, -ledge.normal, Vector3.zero);
            DebugStatus = "Pulling up";
        }

        /// <summary>
        /// Looks for a ledge in front of the character: a walkable top between minHeight and maxHeight
        /// above the feet, a vertical face below it, open space above it and room to stand on it.
        /// </summary>
        bool FindLedge(Vector3 feet, Vector3 facing, float minHeight, float maxHeight, out Ledge ledge)
        {
            ledge = default;
            facing = Flat(facing);
            if (facing == Vector3.zero) return false;

            Vector3 above = feet + Vector3.up * (maxHeight + 0.1f);
            Vector3 topOrigin = above + facing * (Radius + 0.45f);

            // The wall must not continue above the ledge.
            if (Physics.Linecast(above, topOrigin, Mask, QueryTriggerInteraction.Ignore)) return false;

            if (!Physics.Raycast(topOrigin, Vector3.down, out RaycastHit topHit, maxHeight - minHeight + 0.1f, Mask, QueryTriggerInteraction.Ignore))
                return false;
            if (topHit.normal.y < 0.7f) return false;
            float ledgeY = topHit.point.y;

            Vector3 faceOrigin = new Vector3(feet.x, ledgeY - 0.12f, feet.z) - facing * 0.1f;
            if (!Physics.Raycast(faceOrigin, facing, out RaycastHit faceHit, Radius + 0.7f, Mask, QueryTriggerInteraction.Ignore))
                return false;
            if (Mathf.Abs(faceHit.normal.y) > 0.35f) return false;

            Vector3 normal = Flat(faceHit.normal);
            if (Vector3.Dot(normal, -facing) < 0.5f) return false;

            ledge.point = new Vector3(faceHit.point.x, ledgeY, faceHit.point.z);
            ledge.normal = normal;

            Vector3 stand = ledge.point - normal * (Radius + 0.2f);
            if (!Physics.Raycast(stand + Vector3.up * 0.5f, Vector3.down, out RaycastHit standHit, 0.8f, Mask, QueryTriggerInteraction.Ignore)
                || standHit.normal.y < 0.7f)
                return false;
            stand.y = standHit.point.y;

            if (move.IsSpaceFree(stand, move.standHeight))
                ledge.standCrouched = false;
            else if (move.IsSpaceFree(stand, move.crouchHeight))
                ledge.standCrouched = true;
            else
                return false;

            ledge.standPoint = stand;
            return true;
        }

        // ---------------------------------------------------------------- corners

        /// <summary>A wall right beside us in the direction we're moving: turn onto it.</summary>
        bool TryInnerCorner(Vector3 feet, Vector3 normal, float side, float probeHeight, bool needClimbable, out Vector3 newFeet, out Vector3 newNormal)
        {
            newFeet = feet;
            newNormal = normal;
            Vector3 right = Vector3.Cross(Vector3.up, -normal);
            Vector3 sideDir = right * side;
            Vector3 origin = feet + Vector3.up * probeHeight;

            if (Physics.Raycast(origin, sideDir, out RaycastHit hit, WallOffset + 0.1f, Mask, QueryTriggerInteraction.Ignore) &&
                IsWall(hit, needClimbable) && Vector3.Dot(Flat(hit.normal), -sideDir) > 0.7f)
            {
                newNormal = Flat(hit.normal);
                newFeet = hit.point + newNormal * WallOffset - Vector3.up * probeHeight;
                return true;
            }
            return false;
        }

        /// <summary>The wall ended beside us: wrap round its outside corner onto the side face.</summary>
        bool TryOuterCorner(Vector3 feet, Vector3 normal, float side, float probeHeight, bool needClimbable, out Vector3 newFeet, out Vector3 newNormal)
        {
            newFeet = feet;
            newNormal = normal;
            Vector3 facing = -normal;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            Vector3 sideDir = right * side;
            Vector3 origin = feet + Vector3.up * probeHeight + facing * (2f * WallOffset) + sideDir * (WallOffset + 0.3f);

            if (Physics.Raycast(origin, -sideDir, out RaycastHit hit, WallOffset + 0.6f, Mask, QueryTriggerInteraction.Ignore) &&
                IsWall(hit, needClimbable) && Vector3.Dot(Flat(hit.normal), sideDir) > 0.7f)
            {
                newNormal = Flat(hit.normal);
                newFeet = hit.point + newNormal * WallOffset - Vector3.up * probeHeight;
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- vault and mantle

        bool TryVaultOrMantle(Vector3 dir, float maxDistance, float? groundY = null)
        {
            if (dir == Vector3.zero) return false;
            Vector3 feet = transform.position;
            Vector3 start = feet;
            if (groundY.HasValue) feet.y = groundY.Value;

            if (!Physics.Raycast(feet + Vector3.up * 0.3f, dir, out RaycastHit low, Radius + maxDistance, Mask, QueryTriggerInteraction.Ignore))
                return false;
            if (Mathf.Abs(low.normal.y) > 0.35f) return false;

            Vector3 forward = -Flat(low.normal);
            if (Vector3.Dot(dir, forward) < 0.6f) return false;

            // Find the top of the obstacle just behind its face. If the origin is inside a tall wall
            // the ray starts inside its collider and finds nothing, which correctly rejects it.
            Vector3 topOrigin = low.point + forward * 0.2f;
            topOrigin.y = feet.y + maxMantleHeight + 0.2f;
            if (!Physics.Raycast(topOrigin, Vector3.down, out RaycastHit topHit, maxMantleHeight + 0.2f - minObstacleHeight, Mask, QueryTriggerInteraction.Ignore))
                return false;
            float height = topHit.point.y - feet.y;
            if (topHit.normal.y < 0.7f || height < minObstacleHeight || height > maxMantleHeight) return false;

            // Something just above the top (a beam, the rest of a wall)? Then we can't go over.
            Vector3 overOrigin = new Vector3(feet.x, topHit.point.y + 0.2f, feet.z);
            if (Physics.Raycast(overOrigin, forward, low.distance + 0.5f, Mask, QueryTriggerInteraction.Ignore)) return false;

            // How deep is it? Thin obstacles are vaulted, deep ones mantled.
            float depth = -1f;
            for (float d = 0.3f; d <= maxVaultDepth + 0.01f; d += 0.2f)
            {
                Vector3 o = low.point + forward * d;
                o.y = topHit.point.y + 0.2f;
                if (!Physics.Raycast(o, Vector3.down, 0.45f, Mask, QueryTriggerInteraction.Ignore))
                {
                    depth = d;
                    break;
                }
            }

            float exitSpeed = move.IsSprinting ? move.sprintSpeed * 0.8f : move.walkSpeed;

            if (depth > 0f && height <= maxVaultHeight)
            {
                Vector3 land = low.point + forward * (depth + Radius + 0.35f);
                land.y = topHit.point.y + 0.2f;
                if (Physics.Raycast(land, Vector3.down, out RaycastHit landHit, height + 2f, Mask, QueryTriggerInteraction.Ignore) && landHit.normal.y > 0.7f)
                    land = landHit.point;
                else
                    land.y = feet.y;

                if (move.IsSpaceFree(land, move.standHeight))
                {
                    Vector3 control = Vector3.Lerp(start, land, 0.5f);
                    control.y = topHit.point.y + 0.6f;
                    // Started further back, the vault takes longer so it doesn't rocket over.
                    float across = Vector3.Distance(new Vector3(start.x, 0f, start.z), new Vector3(land.x, 0f, land.z));
                    float duration = vaultDuration * Mathf.Max(1f, across / 2.2f);
                    IsVault = true;
                    StartScriptedMove(land, control, duration, false, forward, forward * exitSpeed);
                    NoiseSystem.Emit(feet, 1.5f, NoiseKind.Footstep, gameObject);
                    DebugStatus = "Vault";
                    return true;
                }
            }

            // Mantling (climbing up onto it) only from close by.
            if (low.distance - Radius > 0.6f) return false;
            Vector3 stand = low.point + forward * (Radius + 0.15f);
            if (!Physics.Raycast(stand + Vector3.up * (height + 0.3f), Vector3.down, out RaycastHit standHit, 0.6f, Mask, QueryTriggerInteraction.Ignore)
                || standHit.normal.y < 0.7f)
                return false;
            stand.y = standHit.point.y;

            bool crouch = false;
            if (!move.IsSpaceFree(stand, move.standHeight))
            {
                if (!move.IsSpaceFree(stand, move.crouchHeight)) return false;
                crouch = true;
            }

            Vector3 mantleControl = new Vector3(feet.x, stand.y + 0.4f, feet.z) + forward * 0.1f;
            float mantleTime = Mathf.Lerp(0.35f, mantleDuration, height / maxMantleHeight);
            IsVault = false;
            StartScriptedMove(stand, mantleControl, mantleTime, crouch, forward, Vector3.zero);
            DebugStatus = "Mantle";
            return true;
        }

        // ---------------------------------------------------------------- scripted moves

        void StartScriptedMove(Vector3 end, Vector3 control, float duration, bool crouchAtEnd, Vector3 endFacing, Vector3 exitVelocity)
        {
            moveStart = transform.position;
            moveControl = control;
            moveEnd = end;
            moveT = 0f;
            moveDuration = Mathf.Max(0.05f, duration);
            moveEndCrouched = crouchAtEnd;
            moveExitVelocity = exitVelocity;
            moveStartRotation = transform.rotation;
            moveEndRotation = Quaternion.LookRotation(Flat(endFacing) == Vector3.zero ? transform.forward : Flat(endFacing));
            move.SetState(MovementState.Vaulting);
        }

        void TickScriptedMove(float dt)
        {
            moveT = Mathf.Min(1f, moveT + dt / moveDuration);
            float t = Mathf.SmoothStep(0f, 1f, moveT);
            float u = 1f - t;
            Vector3 p = u * u * moveStart + 2f * u * t * moveControl + t * t * moveEnd;

            move.SetPosition(p);
            transform.rotation = Quaternion.Slerp(moveStartRotation, moveEndRotation, t);

            if (moveT >= 1f)
            {
                move.FinishClimbMove(moveEndCrouched, moveExitVelocity);
                DebugStatus = "";
            }
        }

        // ---------------------------------------------------------------- helpers

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero;
        }

        static bool IsWall(RaycastHit hit, bool needClimbable)
        {
            return Mathf.Abs(hit.normal.y) < 0.35f &&
                   (!needClimbable || hit.collider.GetComponentInParent<Climbable>() != null);
        }

        static bool ProbeWall(Vector3 feet, float height, Vector3 facing, float distance, bool needClimbable, out RaycastHit hit)
        {
            Vector3 origin = feet + Vector3.up * height - facing * 0.1f;
            return Physics.Raycast(origin, facing, out hit, distance + 0.1f, Mask, QueryTriggerInteraction.Ignore) &&
                   IsWall(hit, needClimbable);
        }
    }
}
