using System.Collections.Generic;
using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Draw, charge and release. Hold right mouse to aim and draw; letting go of it (or left mouse) releases. A longer draw
    /// means more speed and damage up to full draw; holding at full draw for long causes sway.
    /// Supports 1/2/3-arrow multishot with spread cones, and cycling arrow types.
    /// </summary>
    public class BowController : MonoBehaviour
    {
        [System.Serializable]
        public struct MultishotSetting
        {
            public int arrows;
            [Tooltip("Full cone angle in degrees.")]
            public float spread;
            public float drawTime;
            public float damagePerArrow;
        }

        public MultishotSetting[] multishot =
        {
            new MultishotSetting { arrows = 1, spread = 0.5f, drawTime = 0.8f, damagePerArrow = 1.0f },
            new MultishotSetting { arrows = 2, spread = 3f, drawTime = 1.0f, damagePerArrow = 0.8f },
            new MultishotSetting { arrows = 3, spread = 6f, drawTime = 1.2f, damagePerArrow = 0.7f },
        };

        [Header("Release")]
        public float minSpeed = 18f;
        public float maxSpeed = 62f;
        [Tooltip("Damage multiplier at the lowest charge (scales up to 1 at full draw).")]
        public float minChargeDamage = 0.3f;
        public float minChargeToFire = 0.1f;
        public float nockTime = 0.35f;
        public float releaseNoiseRadius = 2.5f;

        [Header("Spread penalties (degrees added to the cone)")]
        public float movingSpread = 1.5f;
        public float airborneSpread = 3f;
        public float hurtSpread = 2f;
        public float hurtSpreadDuration = 1.5f;

        [Header("Sway at full draw")]
        public float swayDelay = 2f;
        public float swayGrowTime = 3f;
        public float maxSway = 1.6f;

        [Header("Pickup")]
        public float pickupRadius = 1.4f;

        [Header("Aim")]
        [Tooltip("When the crosshair is on open sky, arrows aim at a point this far along it. Arrows leave the bow, not " +
                 "the camera, so this is where they cross the crosshair line; a sensible distance keeps holding over a target predictable.")]
        public float aimFallbackDistance = 40f;
        /// <summary>How far the crosshair ray looks for something to aim at.</summary>
        const float AimRange = 500f;

        [Header("Visuals (assigned by the bootstrap)")]
        public Transform bowPivot;
        public Transform nockedArrow;
        public Transform muzzle;

        public List<ArrowType> ArrowTypes { get; } = new List<ArrowType>();
        public ArrowType CurrentType => ArrowTypes.Count > 0 ? ArrowTypes[typeIndex] : null;
        public int ArrowCount => multishot[countIndex].arrows;
        public bool IsAiming { get; private set; }
        public bool IsDrawing { get; private set; }
        public float Charge { get; private set; }
        public float CurrentSpread { get; private set; }
        public float Sway { get; private set; }
        public float AimDistance { get; private set; }
        public bool AimHitSomething { get; private set; }
        public bool DrawSoundPlaying => drawSource != null && drawSource.isPlaying;
        /// <summary>Counts every release, so the character can play its recoil once per shot.</summary>
        public int ShotsFired { get; private set; }

        readonly Dictionary<ArrowType, int> ammo = new Dictionary<ArrowType, int>();
        AudioSource drawSource;
        PlayerInputHandler input;
        PlayerMovement move;
        ThirdPersonCamera cam;
        Health health;

        int typeIndex;
        int countIndex;
        float drawTime;
        float nockTimer;
        float heldAtFullTime;
        bool initialized;

        public void Init(PlayerInputHandler playerInput, PlayerMovement movement, ThirdPersonCamera playerCamera, Health playerHealth, IEnumerable<ArrowType> types)
        {
            input = playerInput;
            move = movement;
            cam = playerCamera;
            health = playerHealth;

            ArrowTypes.Clear();
            ArrowTypes.AddRange(types);
            ArrowTypes.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            foreach (var t in ArrowTypes) ammo[t] = t.startingAmmo;
            initialized = ArrowTypes.Count > 0;

            drawSource = gameObject.AddComponent<AudioSource>();
            drawSource.playOnAwake = false;
            drawSource.spatialBlend = 1f;
            drawSource.minDistance = 3f;
            drawSource.volume = 0.7f;
        }

        void StartDrawSound(MultishotSetting setting)
        {
            AudioClip clip = GameAudio.Get("bow_draw");
            if (clip == null || drawSource == null) return;
            drawSource.clip = clip;
            // Stretch the creak to the draw length, so it ends as the bow reaches full draw.
            drawSource.pitch = Mathf.Clamp(clip.length / Mathf.Max(0.1f, setting.drawTime), 0.6f, 1.6f);
            drawSource.Play();
        }

        void StopDrawSound()
        {
            if (drawSource != null && drawSource.isPlaying) drawSource.Stop();
        }

        public int GetAmmo(ArrowType type) => type != null && ammo.TryGetValue(type, out int n) ? n : 0;

        /// <summary>Sets how many arrows of a type the player carries, kept between 0 and the type's maximum.</summary>
        public void SetAmmo(ArrowType type, int count)
        {
            if (type == null) return;
            ammo[type] = Mathf.Clamp(count, 0, type.maxAmmo);
        }

        void Update()
        {
            if (!initialized) return;

            if (health.IsDead)
            {
                StopDrawSound();
                SetAim(false);
                return;
            }

            if (input.ArrowTypeStep != 0)
            {
                typeIndex = (typeIndex + input.ArrowTypeStep + ArrowTypes.Count) % ArrowTypes.Count;
                ResetDraw();
            }

            PickUpArrows();

            bool aim = input.AimHeld && move.CanAim;
            // Letting go of aim looses the drawn arrow (a tap below the minimum charge just lowers the
            // bow). Aim from where the camera points now, before it leaves aim mode.
            if (!aim && IsAiming && input.AimReleased && IsDrawing && Charge >= minChargeToFire)
            {
                Vector3 releasePoint = cam.GetAimPoint(AimRange, aimFallbackDistance, GameLayers.PlayerArrowMask, out _);
                Fire(multishot[countIndex], releasePoint);
            }
            SetAim(aim);
            if (!aim)
            {
                ResetDraw();
                UpdateVisuals();
                return;
            }

            if (input.ArrowCountStep != 0)
            {
                countIndex = Mathf.Clamp(countIndex + input.ArrowCountStep, 0, multishot.Length - 1);
                ResetDraw();
            }

            var setting = multishot[countIndex];
            bool wasDrawing = IsDrawing;

            if (nockTimer > 0f)
            {
                nockTimer -= Time.deltaTime;
                IsDrawing = false;
            }
            else
            {
                IsDrawing = GetAmmo(CurrentType) > 0;
                if (IsDrawing) drawTime += Time.deltaTime;
            }

            if (IsDrawing && !wasDrawing) StartDrawSound(setting);
            else if (!IsDrawing && wasDrawing) StopDrawSound();

            Charge = IsDrawing ? Mathf.Clamp01(drawTime / setting.drawTime) : 0f;
            heldAtFullTime = IsDrawing ? Mathf.Max(0f, drawTime - setting.drawTime) : 0f;
            Sway = heldAtFullTime > swayDelay ? Mathf.Min(maxSway, (heldAtFullTime - swayDelay) / swayGrowTime * maxSway) : 0f;

            CurrentSpread = setting.spread;
            float speed01 = Mathf.Clamp01(move.HorizontalSpeed / Mathf.Max(0.1f, move.walkSpeed));
            CurrentSpread += movingSpread * speed01;
            if (move.State == MovementState.Airborne) CurrentSpread += airborneSpread;
            if (Time.time - health.LastDamageTime < hurtSpreadDuration) CurrentSpread += hurtSpread;

            Vector3 aimPoint = cam.GetAimPoint(AimRange, aimFallbackDistance, GameLayers.PlayerArrowMask, out bool hit);
            AimHitSomething = hit;
            AimDistance = Vector3.Distance(cam.transform.position, aimPoint);

            cam.DrawCharge = Charge;

            if (input.FirePressed && IsDrawing && Charge >= minChargeToFire)
                Fire(setting, aimPoint);

            UpdateVisuals();
        }

        void SetAim(bool aim)
        {
            IsAiming = aim;
            move.AimMode = aim;
            cam.AimMode = aim;
            if (!aim) cam.DrawCharge = 0f;
        }

        void ResetDraw()
        {
            StopDrawSound();
            drawTime = 0f;
            Charge = 0f;
            IsDrawing = false;
            Sway = 0f;
        }

        void Fire(MultishotSetting setting, Vector3 aimPoint)
        {
            ArrowType type = CurrentType;
            int count = Mathf.Min(setting.arrows, GetAmmo(type));
            if (count <= 0) return;
            ammo[type] -= count;

            Vector3 origin = muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.5f;
            Vector3 baseDir = (aimPoint - origin).normalized;

            // Sway: a slow wobble of the aim at long full-draw holds.
            if (Sway > 0f)
            {
                float t = Time.time * 1.3f;
                float yaw = (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * Sway;
                float pitch = (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2f * Sway;
                baseDir = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, cam.transform.right) * baseDir;
            }

            float speed = Mathf.Lerp(minSpeed, maxSpeed, Charge) * type.speedMultiplier;
            float damage = type.damage * Mathf.Lerp(minChargeDamage, 1f, Charge) * setting.damagePerArrow;
            float halfCone = CurrentSpread * 0.5f;
            Vector3 right = Vector3.Cross(Vector3.up, baseDir).normalized;
            if (right == Vector3.zero) right = cam.transform.right;

            for (int i = 0; i < count; i++)
            {
                Vector3 dir;
                if (count == 1)
                {
                    dir = RandomInCone(baseDir, halfCone);
                }
                else
                {
                    // Fan the arrows across the cone so a multishot visibly spreads, plus some jitter.
                    float fan = Mathf.Lerp(-halfCone * 0.8f, halfCone * 0.8f, i / (float)(count - 1));
                    dir = Quaternion.AngleAxis(fan, Vector3.up) * baseDir;
                    dir = RandomInCone(dir, halfCone * 0.25f);
                }

                Vector3 spawn = origin + right * ((i - (count - 1) * 0.5f) * 0.05f);
                Arrow.Spawn(type, spawn, dir * speed, damage, gameObject, GameLayers.PlayerArrowMask);
            }

            StopDrawSound();
            GameAudio.PlayAt("bow_release", origin, 0.9f);
            GameAudio.PlayAt("arrow_whoosh", origin + baseDir * 2f, 0.5f, 0.1f);

            NoiseSystem.Emit(origin, releaseNoiseRadius, NoiseKind.BowRelease, gameObject);
            cam.AddRecoil(0.3f + 0.4f * Charge);
            ShotsFired++;

            drawTime = 0f;
            Charge = 0f;
            IsDrawing = false;
            nockTimer = nockTime;
        }

        static Vector3 RandomInCone(Vector3 dir, float halfAngle)
        {
            if (halfAngle <= 0f) return dir;
            float angle = halfAngle * Mathf.Sqrt(Random.value);
            float roll = Random.value * 360f;
            Vector3 perpendicular = Vector3.Cross(dir, Vector3.up);
            if (perpendicular.sqrMagnitude < 1e-4f) perpendicular = Vector3.Cross(dir, Vector3.right);
            perpendicular.Normalize();
            return Quaternion.AngleAxis(roll, dir) * Quaternion.AngleAxis(angle, perpendicular) * dir;
        }

        void PickUpArrows()
        {
            Vector3 center = transform.position + Vector3.up * 0.9f;
            for (int i = Arrow.Stuck.Count - 1; i >= 0; i--)
            {
                Arrow arrow = Arrow.Stuck[i];
                if (arrow == null || !arrow.CanPickUp) continue;
                if ((arrow.transform.position - center).sqrMagnitude > pickupRadius * pickupRadius) continue;

                ArrowType type = ArrowTypes.Contains(arrow.Type) ? arrow.Type : ArrowTypes[0];
                if (GetAmmo(type) >= type.maxAmmo) continue;

                SetAmmo(type, GetAmmo(type) + 1);
                DamagePopups.Show(arrow.transform.position, "+1 " + type.displayName, new Color(0.7f, 0.9f, 1f));
                Destroy(arrow.gameObject);
            }
        }

        void UpdateVisuals()
        {
            if (bowPivot != null)
            {
                // Keep the bow at shoulder height as the body crouches.
                Vector3 lp = bowPivot.localPosition;
                lp.y = Mathf.Lerp(lp.y, move.Controller.height * 0.79f, 1f - Mathf.Exp(-12f * Time.deltaTime));
                bowPivot.localPosition = lp;

                // Stand-in for Animation Rigging: the bow arm follows the camera pitch while aiming.
                Quaternion target = IsAiming ? Quaternion.Euler(cam.Pitch, 0f, 0f) : Quaternion.Euler(55f, 0f, -20f);
                bowPivot.localRotation = Quaternion.Slerp(bowPivot.localRotation, target, 1f - Mathf.Exp(-20f * Time.deltaTime));
            }

            if (nockedArrow != null)
            {
                bool show = IsAiming && IsDrawing;
                if (nockedArrow.gameObject.activeSelf != show) nockedArrow.gameObject.SetActive(show);
                if (show)
                {
                    // Origin of the arrow is its tip; pull it back as the draw charges.
                    nockedArrow.localPosition = new Vector3(0f, 0f, Mathf.Lerp(0.55f, 0.25f, Charge));
                }
            }
        }
    }
}
