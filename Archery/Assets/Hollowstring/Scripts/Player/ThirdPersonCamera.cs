using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Orbit camera that blends to an over-the-shoulder view while aiming. Aiming always uses the
    /// camera's centre ray, never the character, so a first-person view can be added later without
    /// rewriting the bow code (Cinemachine can replace this rig the same way).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ThirdPersonCamera : MonoBehaviour
    {
        [Header("Look")]
        public float sensitivity = 0.1f;
        public float aimSensitivityMultiplier = 0.6f;
        public float minPitch = -70f;
        public float maxPitch = 75f;

        [Header("Gamepad look (degrees per second at full stick)")]
        public float stickYawSpeed = 240f;
        public float stickPitchSpeed = 160f;
        [Tooltip("Exponent applied to stick deflection: higher gives finer control near the centre.")]
        public float stickResponse = 2f;
        public bool invertStickY = false;

        [Header("Offsets (right, up, back) from the pivot")]
        public Vector3 exploreOffset = new Vector3(0.45f, 0.2f, -4.2f);
        public Vector3 aimOffset = new Vector3(0.65f, 0.05f, -1.6f);
        public float exploreFov = 62f;
        public float aimFov = 44f;
        public float fullDrawZoom = 4f;
        public float blendSpeed = 7f;

        [Header("Collision")]
        public float collisionRadius = 0.2f;
        [Tooltip("How fast the camera eases back out after an obstacle stops blocking it.")]
        public float collisionRecoverSpeed = 5f;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public bool AimMode { get; set; }
        /// <summary>0..1 draw charge, for a slight zoom at full draw.</summary>
        public float DrawCharge { get; set; }
        public Camera Cam { get; private set; }

        PlayerMovement target;
        PlayerInputHandler input;
        float aimBlend;
        float recoil;
        Vector3 smoothedPivot;
        float currentDistance = -1f;

        /// <summary>The crosshair ray. Built from the unshaken view, so camera shake never moves a shot.</summary>
        public Ray AimRay => new Ray(aimOrigin, aimRotation * Vector3.forward);

        Vector3 aimOrigin;
        Quaternion aimRotation = Quaternion.identity;

        public void Init(PlayerMovement player, PlayerInputHandler playerInput)
        {
            target = player;
            input = playerInput;
            Cam = GetComponent<Camera>();
            Cam.nearClipPlane = 0.1f;
            Yaw = player.transform.eulerAngles.y;
            Pitch = 10f;
            smoothedPivot = player.CameraPivot;
            LateUpdate();
        }

        public void AddRecoil(float degrees) => recoil += degrees;

        /// <summary>A short rotational shake, in degrees, that fades over about a quarter of a second.</summary>
        public void AddShake(float amount) => shake = Mathf.Max(shake, amount);

        float shake;
        const float ShakeFadeTime = 0.25f;

        /// <summary>
        /// The point under the crosshair, ignoring the player: whatever the crosshair ray hits within
        /// maxDistance, or, when it hits nothing, the point fallbackDistance along it.
        /// </summary>
        public Vector3 GetAimPoint(float maxDistance, float fallbackDistance, int mask, out bool hitSomething)
        {
            Ray ray = AimRay;
            // Start the ray at the player's depth so things between the camera and the player are ignored.
            float skip = Vector3.Dot(target.CameraPivot - ray.origin, ray.direction);
            skip = Mathf.Max(0f, skip - 0.5f);
            Vector3 origin = ray.origin + ray.direction * skip;

            if (Physics.Raycast(origin, ray.direction, out RaycastHit hit, maxDistance, mask, QueryTriggerInteraction.Ignore))
            {
                hitSomething = true;
                return hit.point;
            }
            hitSomething = false;
            return origin + ray.direction * fallbackDistance;
        }

        void LateUpdate()
        {
            if (target == null) return;

            float aimMultiplier = Mathf.Lerp(1f, aimSensitivityMultiplier, aimBlend);
            float sens = sensitivity * aimMultiplier;
            Vector2 look = input != null ? input.Look : Vector2.zero;
            Vector2 stick = input != null ? input.LookStick : Vector2.zero;

            // Stick: curve the deflection for fine aiming, then turn it into degrees per second.
            float deflection = Mathf.Clamp01(stick.magnitude);
            if (deflection > 0f) stick = stick / deflection * Mathf.Pow(deflection, stickResponse);
            float stickYaw = stick.x * stickYawSpeed * aimMultiplier * Time.deltaTime;
            float stickPitch = stick.y * stickPitchSpeed * aimMultiplier * Time.deltaTime * (invertStickY ? -1f : 1f);

            Yaw += look.x * sens + stickYaw;
            Pitch = Mathf.Clamp(Pitch - look.y * sens - stickPitch - recoil, minPitch, maxPitch);
            recoil = 0f;

            aimBlend = Mathf.MoveTowards(aimBlend, AimMode ? 1f : 0f, blendSpeed * Time.deltaTime);
            float blend = Mathf.SmoothStep(0f, 1f, aimBlend);

            // Smooth vertical pivot movement (crouching, stepping) but keep horizontal tight.
            Vector3 pivotTarget = target.CameraPivot;
            smoothedPivot.x = pivotTarget.x;
            smoothedPivot.z = pivotTarget.z;
            smoothedPivot.y = Mathf.Lerp(smoothedPivot.y, pivotTarget.y, 1f - Mathf.Exp(-12f * Time.deltaTime));

            Quaternion rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 offset = Vector3.Lerp(exploreOffset, aimOffset, blend);

            // Shoulder point first (so the camera never ends up inside a wall beside the player),
            // then pull back from the shoulder.
            Vector3 shoulder = smoothedPivot + rotation * new Vector3(offset.x, offset.y, 0f);
            shoulder = CastFrom(smoothedPivot, shoulder);
            // Pull in at once when something blocks the view, but ease back out so the camera
            // doesn't pop as the player brushes past posts and corners.
            Vector3 back = rotation * Vector3.back;
            float wanted = -offset.z;
            float allowed = wanted;
            if (Physics.SphereCast(shoulder, collisionRadius, back, out RaycastHit hit, wanted, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                allowed = Mathf.Max(0f, hit.distance - 0.05f);
            if (currentDistance < 0f || allowed < currentDistance)
                currentDistance = allowed;
            else
                currentDistance = Mathf.Lerp(currentDistance, allowed, 1f - Mathf.Exp(-collisionRecoverSpeed * Time.deltaTime));
            Vector3 final = shoulder + back * currentDistance;

            // Shake only tilts what you see. AimRay uses the unshaken rotation, so a shot loosed
            // mid-shake still flies where the crosshair was. Unscaled time, so it plays out during a hit-stop.
            Quaternion viewRotation = rotation;
            if (shake > 0f)
            {
                Vector2 wobble = Random.insideUnitCircle * shake;
                viewRotation = rotation * Quaternion.Euler(wobble.y, wobble.x, 0f);
                shake = Mathf.Max(0f, shake - Time.unscaledDeltaTime / ShakeFadeTime);
            }
            transform.SetPositionAndRotation(final, viewRotation);
            aimOrigin = final;
            aimRotation = rotation;
            Cam.fieldOfView = Mathf.Lerp(exploreFov, aimFov - fullDrawZoom * DrawCharge, blend);
        }

        Vector3 CastFrom(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.001f) return to;

            if (Physics.SphereCast(from, collisionRadius, delta / distance, out RaycastHit hit, distance, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                return from + delta / distance * Mathf.Max(0f, hit.distance - 0.05f);
            return to;
        }
    }
}
