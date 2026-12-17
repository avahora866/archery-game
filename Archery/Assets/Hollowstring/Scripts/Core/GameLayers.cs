using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Layer names and masks used across the prototype. The layers are defined in
    /// ProjectSettings/TagManager.asset (6 Player, 7 Enemy, 8 Arrow).
    /// </summary>
    public static class GameLayers
    {
        public const string PlayerName = "Player";
        public const string EnemyName = "Enemy";
        public const string ArrowName = "Arrow";

        public static int Player => LayerMask.NameToLayer(PlayerName);
        public static int Enemy => LayerMask.NameToLayer(EnemyName);
        public static int Arrow => LayerMask.NameToLayer(ArrowName);

        static int Bit(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            return layer < 0 ? 0 : 1 << layer;
        }

        /// <summary>Static level geometry only: used for line of sight, camera collision and climbing probes.</summary>
        public static int WorldMask => ~(Bit(PlayerName) | Bit(EnemyName) | Bit(ArrowName) | Bit("Ignore Raycast"));

        /// <summary>What the player's arrows (and aim ray) can hit.</summary>
        public static int PlayerArrowMask => ~(Bit(PlayerName) | Bit(ArrowName) | Bit("Ignore Raycast"));

        /// <summary>What enemy arrows can hit.</summary>
        public static int EnemyArrowMask => ~(Bit(EnemyName) | Bit(ArrowName) | Bit("Ignore Raycast"));

        public static void SetLayerRecursively(GameObject go, int layer)
        {
            if (layer < 0) return;
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
        }
    }
}
