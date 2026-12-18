using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Minimal HUD drawn with IMGUI (good enough for a greybox; swap for uGUI or UI Toolkit later):
    /// crosshair while aiming, draw charge, arrows, health and stamina, visibility, compass,
    /// enemy awareness icons and floating combat text.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        PlayerMovement move;
        BowController bow;
        Health health;
        StealthVisibility visibility;
        ClimbController climb;
        ThirdPersonCamera cam;

        Texture2D white;
        GUIStyle label, centerLabel, bigLabel, smallLabel, iconLabel, panelStyle;
        // Cached: creating GUIStyles inside OnGUI allocates every frame and causes GC hitches.
        GUIStyle smallCenterLabel, ammoLabel, rightLabel, smallRightLabel;

        static bool Pad => GameManager.Instance != null && GameManager.Instance.Input != null && GameManager.Instance.Input.UsingGamepad;

        public void Init(PlayerMovement movement, BowController playerBow, Health playerHealth, StealthVisibility playerVisibility, ClimbController climbController, ThirdPersonCamera playerCamera)
        {
            move = movement;
            bow = playerBow;
            health = playerHealth;
            visibility = playerVisibility;
            climb = climbController;
            cam = playerCamera;
            Arrow.PlayerHit += OnPlayerHit;
        }

        void OnDestroy()
        {
            Arrow.PlayerHit -= OnPlayerHit;
        }

        // ---------------------------------------------------------------- hit marker

        const float HitMarkerTime = 0.25f;
        float hitMarkerStart = -999f;
        bool hitMarkerStrong;

        /// <summary>True for a moment after one of the player's arrows hits something.</summary>
        public bool HitMarkerVisible => Time.realtimeSinceStartup - hitMarkerStart < HitMarkerTime;

        void OnPlayerHit(PlayerHitInfo info)
        {
            hitMarkerStart = Time.realtimeSinceStartup;
            hitMarkerStrong = info.headshot || info.killed;
        }

        void DrawHitMarker()
        {
            if (!HitMarkerVisible) return;

            float t = (Time.realtimeSinceStartup - hitMarkerStart) / HitMarkerTime;
            Color c = hitMarkerStrong ? new Color(1f, 0.25f, 0.2f, 1f - t) : new Color(1f, 1f, 1f, 1f - t);
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float inner = 8f + 4f * t;
            float len = hitMarkerStrong ? 10f : 7f;

            // Four short strokes on the diagonals, drawn by rotating the GUI around the centre.
            Matrix4x4 old = GUI.matrix;
            for (int i = 0; i < 4; i++)
            {
                GUI.matrix = old;
                GUIUtility.RotateAroundPivot(45f + 90f * i, center);
                Fill(new Rect(center.x + inner, center.y - 1f, len, 2f), c);
            }
            GUI.matrix = old;
        }

        void Awake()
        {
            white = new Texture2D(1, 1);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
        }

        void EnsureStyles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { fontSize = 15, normal = { textColor = Color.white } };
            smallLabel = new GUIStyle(label) { fontSize = 12 };
            centerLabel = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            bigLabel = new GUIStyle(centerLabel) { fontSize = 24, fontStyle = FontStyle.Bold };
            iconLabel = new GUIStyle(centerLabel) { fontSize = 26, fontStyle = FontStyle.Bold };
            panelStyle = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.UpperLeft, normal = { textColor = Color.white }, padding = new RectOffset(10, 10, 8, 8) };
            smallCenterLabel = new GUIStyle(smallLabel) { alignment = TextAnchor.MiddleCenter };
            ammoLabel = new GUIStyle(label) { fontSize = 20, alignment = TextAnchor.MiddleRight };
            rightLabel = new GUIStyle(label) { alignment = TextAnchor.MiddleRight };
            smallRightLabel = new GUIStyle(smallLabel) { alignment = TextAnchor.MiddleRight };
        }

        void OnGUI()
        {
            if (move == null || cam == null || cam.Cam == null) return;
            EnsureStyles();

            DrawEnemyIcons();
            DrawPopups();
            DrawCompass();
            DrawCrosshair();
            DrawHitMarker();
            DrawVitals();
            DrawArrows();
            DrawMessages();
            DrawHelp();
            DrawDebug();
        }

        // ---------------------------------------------------------------- world-space

        bool WorldToGui(Vector3 world, out Vector2 gui)
        {
            Vector3 s = cam.Cam.WorldToScreenPoint(world);
            gui = new Vector2(s.x, Screen.height - s.y);
            return s.z > 0f;
        }

        void DrawEnemyIcons()
        {
            foreach (var enemy in EnemyBrain.All)
            {
                if (enemy == null || enemy.IsDead) continue;
                if (!WorldToGui(enemy.transform.position + Vector3.up * 2.35f, out Vector2 p)) continue;

                string icon = null;
                Color color = Color.white;
                switch (enemy.State)
                {
                    case AwarenessState.Suspicious: icon = "?"; color = new Color(1f, 0.9f, 0.2f); break;
                    case AwarenessState.Searching: icon = "?"; color = new Color(1f, 0.55f, 0.1f); break;
                    case AwarenessState.Alerted: icon = "!"; color = new Color(1f, 0.2f, 0.15f); break;
                }

                if (icon != null) Shadowed(new Rect(p.x - 20f, p.y - 30f, 40f, 32f), icon, iconLabel, color);

                // Detection meter fills under the icon.
                if (enemy.State != AwarenessState.Alerted && enemy.Meter > 0.02f)
                {
                    Rect bar = new Rect(p.x - 18f, p.y + 2f, 36f, 5f);
                    Fill(bar, new Color(0f, 0f, 0f, 0.6f));
                    Fill(new Rect(bar.x, bar.y, bar.width * enemy.Meter, bar.height), Color.Lerp(new Color(1f, 0.9f, 0.2f), new Color(1f, 0.2f, 0.15f), enemy.Meter));
                }

                if (enemy.GetComponent<PoisonEffect>() != null)
                    Shadowed(new Rect(p.x - 30f, p.y + 6f, 60f, 18f), "poisoned", smallCenterLabel, new Color(0.5f, 1f, 0.4f));
            }
        }

        void DrawPopups()
        {
            var list = DamagePopups.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var popup = list[i];
                float age = Time.time - popup.spawnTime;
                if (age > DamagePopups.Lifetime)
                {
                    list.RemoveAt(i);
                    continue;
                }
                if (!WorldToGui(popup.worldPosition + Vector3.up * (0.3f + age * 0.8f), out Vector2 p)) continue;
                Color c = popup.color;
                c.a = 1f - age / DamagePopups.Lifetime;
                Shadowed(new Rect(p.x - 100f, p.y - 12f, 200f, 24f), popup.text, centerLabel, c);
            }
        }

        // ---------------------------------------------------------------- screen-space

        void DrawCompass()
        {
            float width = 360f;
            float x0 = Screen.width * 0.5f - width * 0.5f;
            Fill(new Rect(x0, 10f, width, 22f), new Color(0f, 0f, 0f, 0.35f));

            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (int i = 0; i < names.Length; i++)
            {
                float delta = Mathf.DeltaAngle(cam.Yaw, i * 45f);
                if (Mathf.Abs(delta) > 90f) continue;
                float x = Screen.width * 0.5f + delta / 90f * width * 0.5f;
                Shadowed(new Rect(x - 15f, 10f, 30f, 22f), names[i], centerLabel, i % 2 == 0 ? Color.white : new Color(1f, 1f, 1f, 0.6f));
            }
            Fill(new Rect(Screen.width * 0.5f - 1f, 30f, 2f, 6f), Color.white);
        }

        void DrawCrosshair()
        {
            if (bow == null || !bow.IsAiming) return;

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            // Gap shows the current spread cone (half-angle converted to pixels).
            float halfAngle = (bow.CurrentSpread * 0.5f + bow.Sway) * Mathf.Deg2Rad;
            float pixelsPerRadian = Screen.height * 0.5f / Mathf.Tan(cam.Cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float gap = Mathf.Max(3f, Mathf.Tan(halfAngle) * pixelsPerRadian);
            float len = 7f;
            Color c = bow.IsDrawing ? Color.white : new Color(1f, 1f, 1f, 0.4f);

            Fill(new Rect(cx - gap - len, cy - 1f, len, 2f), c);
            Fill(new Rect(cx + gap, cy - 1f, len, 2f), c);
            Fill(new Rect(cx - 1f, cy - gap - len, 2f, len), c);
            Fill(new Rect(cx - 1f, cy + gap, 2f, len), c);
            Fill(new Rect(cx - 1f, cy - 1f, 2f, 2f), c);

            // Draw charge.
            Rect bar = new Rect(cx - 30f, cy + 26f, 60f, 4f);
            Fill(bar, new Color(0f, 0f, 0f, 0.5f));
            Fill(new Rect(bar.x, bar.y, bar.width * bow.Charge, bar.height), bow.Charge >= 1f ? new Color(1f, 0.85f, 0.3f) : Color.white);

            if (bow.AimHitSomething)
                Shadowed(new Rect(cx + 14f, cy + 8f, 80f, 18f), $"{bow.AimDistance:0} m", smallLabel, new Color(1f, 1f, 1f, 0.7f));
        }

        void DrawVitals()
        {
            float x = 20f, y = Screen.height - 90f;
            Bar(new Rect(x, y, 220f, 14f), health.Normalized, new Color(0.85f, 0.2f, 0.2f), $"Health {Mathf.CeilToInt(health.Current)}");
            if (move.climbStaminaEnabled)
                Bar(new Rect(x, y + 22f, 220f, 10f), move.Stamina, new Color(0.3f, 0.75f, 0.35f), null);

            // Visibility: a subtle eye meter.
            float v = visibility.Visibility;
            Bar(new Rect(x, y + 42f, 220f, 8f), v, Color.Lerp(new Color(0.3f, 0.4f, 0.6f), new Color(1f, 0.95f, 0.7f), v), null);
            string notes = "Visibility";
            if (visibility.InGrass) notes += " · grass";
            if (visibility.InShadow) notes += " · shadow";
            Shadowed(new Rect(x, y + 52f, 300f, 18f), notes, smallLabel, new Color(1f, 1f, 1f, 0.75f));
        }

        void DrawArrows()
        {
            if (bow == null || bow.CurrentType == null) return;

            float w = 240f;
            float x = Screen.width - w - 20f, y = Screen.height - 95f;
            ArrowType type = bow.CurrentType;
            Shadowed(new Rect(x, y, w, 24f), $"{type.displayName}  x{bow.GetAmmo(type)}", ammoLabel, type.color);
            Shadowed(new Rect(x, y + 26f, w, 20f), $"Nock: {bow.ArrowCount} arrow{(bow.ArrowCount > 1 ? "s" : "")}", rightLabel, Color.white);

            string others = "";
            foreach (var t in bow.ArrowTypes)
                if (t != type) others += $"{t.displayName} x{bow.GetAmmo(t)}   ";
            Shadowed(new Rect(x - 100f, y + 48f, w + 100f, 18f), others + (Pad ? "(LB/RB)" : "(Q/E)"), smallRightLabel, new Color(1f, 1f, 1f, 0.6f));
        }

        void DrawMessages()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            string msg = gm.Message;
            if (!string.IsNullOrEmpty(msg))
                Shadowed(new Rect(0f, Screen.height * 0.25f, Screen.width, 40f), msg, bigLabel, Color.white);

            if (GameManager.PlayerIsDead)
            {
                float left = Mathf.Max(0f, gm.restartDelayAfterDeath - (Time.time - gm.DeathTime));
                Shadowed(new Rect(0f, Screen.height * 0.25f + 40f, Screen.width, 30f), $"Restarting in {left:0}... ({(Pad ? "Back/View" : "R")} to restart now)", centerLabel, Color.white);
            }

            if (!PlayerInputHandler.CursorLockedStatic && !Pad)
                Shadowed(new Rect(0f, Screen.height * 0.5f + 60f, Screen.width, 30f), "Click to resume (Esc frees the mouse)", centerLabel, new Color(1f, 1f, 1f, 0.8f));
        }

        void DrawHelp()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            if (!gm.ShowHelp)
            {
                Shadowed(new Rect(20f, 14f, 240f, 20f), Pad ? "Start / Menu  controls" : "F1  controls", smallLabel, new Color(1f, 1f, 1f, 0.6f));
                return;
            }

            if (Pad)
            {
                const string padText =
                    "MOVE  Left stick   ·   Look  Right stick   ·   Sprint  click Left stick\n" +
                    "Crouch  B / Circle   ·   Jump / climb / mantle  A / Cross   ·   Roll  X / Square\n" +
                    "Climbing a wall, ladder or rope: Left stick move · A jump off · B let go\n" +
                    "Hanging on a ledge: stick left/right shimmy · up or A pull up · down drop\n" +
                    "\n" +
                    "Aim + draw  hold LT / L2   ·   Shoot  let go of LT / L2\n" +
                    "Arrows to nock (1/2/3)  D-pad up / down\n" +
                    "Arrow type  LB / RB or D-pad left / right\n" +
                    "Walk over stuck arrows to pick them up\n" +
                    "\n" +
                    "Back / View restart  ·  Start / Menu help  ·  keyboard F2 stamina, F3 debug";
                GUI.Box(new Rect(20f, 40f, 600f, 210f), padText, panelStyle);
                return;
            }

            const string text =
                "MOVE  WASD   ·   Sprint  Shift   ·   Crouch  Ctrl / C   ·   Roll  Alt / V\n" +
                "Jump / climb / mantle  Space   (jump at brown walls to climb)\n" +
                "Climbing a wall, ladder or rope: WASD move · Space jump off · Ctrl let go\n" +
                "Hanging on a ledge: A/D shimmy · W or Space pull up · S drop\n" +
                "\n" +
                "Aim + draw  hold Right mouse   ·   Shoot  let go of Right mouse\n" +
                "Arrows to nock (1/2/3)  Mouse wheel while aiming\n" +
                "Arrow type  Q / E   ·   Walk over stuck arrows to pick them up\n" +
                "\n" +
                "R restart  ·  F1 help  ·  F2 climbing stamina  ·  F3 debug  ·  Esc free mouse";
            GUI.Box(new Rect(20f, 40f, 540f, 200f), text, panelStyle);
        }

        void DrawDebug()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.ShowDebug) return;

            string text =
                $"State: {move.State}{(climb != null && climb.DebugStatus.Length > 0 ? " (" + climb.DebugStatus + ")" : "")}\n" +
                $"Speed: {move.HorizontalSpeed:0.0} m/s   Sprint: {move.IsSprinting}\n" +
                $"Visibility: {visibility.Visibility:0.00}   Stamina: {move.Stamina:0.00}\n" +
                $"Charge: {bow.Charge:0.00}  Spread: {bow.CurrentSpread:0.0}°  Sway: {bow.Sway:0.0}°\n" +
                $"Kills: {gm.Kills}   Alerts: {gm.Alerts}   Detected: {gm.WasDetected}   Time: {gm.RunTime:0}s\n" +
                $"Last noise: {(Time.time - NoiseSystem.LastNoiseTime < 2f ? NoiseSystem.LastNoise.kind + " r=" + NoiseSystem.LastNoise.radius.ToString("0.0") : "-")}";

            foreach (var enemy in EnemyBrain.All)
                if (enemy != null) text += $"\n{enemy.Label}: {(enemy.IsDead ? "dead" : enemy.State + " " + enemy.Meter.ToString("0.00"))}";

            GUI.Box(new Rect(Screen.width - 340f, 40f, 320f, 230f), text, panelStyle);
        }

        // ---------------------------------------------------------------- primitives

        void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        void Bar(Rect r, float value, Color color, string text)
        {
            Fill(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), new Color(0f, 0f, 0f, 0.6f));
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value), r.height), color);
            if (!string.IsNullOrEmpty(text))
                Shadowed(new Rect(r.x + 4f, r.y - 3f, r.width, r.height + 6f), text, smallLabel, Color.white);
        }

        static void Shadowed(Rect r, string text, GUIStyle style, Color color)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, color.a * 0.8f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }
    }
}
