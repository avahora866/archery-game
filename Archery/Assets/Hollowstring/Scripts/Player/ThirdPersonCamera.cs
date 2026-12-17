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

        [Header("Offsets (right, up, back) from the pivot")]
        public Vector3 exploreOffset = new Vector3(0.45f, 0.2f, -4.2f);
        public Vector3 aimOffset = new Vector3(0.65f, 0.05f, -1.6f);
        public float exploreFov = 62f;
        public float aimFov = 44f;
        public float fullDrawZoom = 4f;
        public float blendSpeed = 7f;

        [Header("Collision")]
        public float collisionRadius = 0.2f;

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

        public Ray AimRay => Cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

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

        /// <summary>The point under the crosshair, ignoring the player.</summary>
        public Vector3 GetAimPoint(float maxDistance, int mask, out bool hitSomething)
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
            return origin + ray.direction * maxDistance;
        }

        void LateUpdate()
        {
            if (target == null) return;

            float sens = sensitivity * Mathf.Lerp(1f, aimSensitivityMultiplier, aimBlend);
            Vector2 look = input != null ? input.Look : Vector2.zero;
            Yaw += look.x * sens;
            Pitch = Mathf.Clamp(Pitch - look.y * sens - recoil, minPitch, maxPitch);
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
            Vector3 desired = shoulder + rotation * new Vector3(0f, 0f, offset.z);
            Vector3 final = CastFrom(shoulder, desired);

            transform.SetPositionAndRotation(final, rotation);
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
