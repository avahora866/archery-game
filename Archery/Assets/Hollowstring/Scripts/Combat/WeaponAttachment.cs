using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// Keeps a weapon in a character's hand. Rather than guessing how a rig's hand bone is oriented,
    /// it rebuilds the grip every frame from where the bones actually are: the fingers give the
    /// direction across the palm, and the thumb gives the axis the weapon runs along out of a fist.
    /// Works with any humanoid rig (Starter Assets, Mixamo) and falls back to the forearm if the
    /// rig has no finger bones.
    /// </summary>
    public class WeaponAttachment : MonoBehaviour
    {
        public enum Kind { Sword, Bow }

        public Kind kind;
        public Transform hand;
        public Transform finger;   // middle finger, first joint
        public Transform thumb;    // thumb, first joint
        public Transform elbow;    // lower arm
        public Transform characterRoot;
        public EnemyBrain brain;

        [Tooltip("How far the blade lifts back during an attack wind-up (degrees).")]
        public float swingRaise = 80f;

        float swing;

        /// <summary>Finds the hand bones on the model and attaches the weapon. Returns false if no hand was found.</summary>
        public static bool Attach(Transform weapon, Animator animator, bool rightHand, Kind kind, Transform characterRoot, EnemyBrain brain)
        {
            Transform hand = null, finger = null, thumb = null, elbow = null;

            if (animator.isHuman)
            {
                hand = animator.GetBoneTransform(rightHand ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                finger = animator.GetBoneTransform(rightHand ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
                thumb = animator.GetBoneTransform(rightHand ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal);
                elbow = animator.GetBoneTransform(rightHand ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            }
            if (hand == null) hand = FindByName(animator.transform, rightHand);
            if (hand == null) return false;
            if (elbow == null) elbow = hand.parent;

            var attachment = weapon.gameObject.AddComponent<WeaponAttachment>();
            attachment.kind = kind;
            attachment.hand = hand;
            attachment.finger = finger;
            attachment.thumb = thumb;
            attachment.elbow = elbow;
            attachment.characterRoot = characterRoot;
            attachment.brain = brain;
            return true;
        }

        static Transform FindByName(Transform root, bool right)
        {
            string[] names = right
                ? new[] { "right_hand", "righthand", "hand_r", "hand.r", "r_hand", "r hand" }
                : new[] { "left_hand", "lefthand", "hand_l", "hand.l", "l_hand", "l hand" };
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                foreach (var candidate in names)
                    if (n.EndsWith(candidate)) return t;
            }
            return null;
        }

        void LateUpdate()
        {
            if (hand == null || characterRoot == null) return;

            // Direction the fingers point (across the palm).
            Vector3 across = finger != null ? finger.position - hand.position : hand.position - (elbow != null ? elbow.position : hand.position - characterRoot.up);
            if (across.sqrMagnitude < 1e-6f) across = -characterRoot.up;
            across.Normalize();

            // The weapon leaves a closed fist on the thumb side.
            Vector3 thumbSide = thumb != null ? thumb.position - hand.position : characterRoot.forward;
            Vector3 axis = thumbSide - Vector3.Dot(thumbSide, across) * across;
            if (axis.sqrMagnitude < 1e-6f) axis = Vector3.ProjectOnPlane(characterRoot.forward, across);
            axis.Normalize();

            Vector3 grip = finger != null ? Vector3.Lerp(hand.position, finger.position, 0.7f) : hand.position + across * 0.08f;

            if (kind == Kind.Sword)
            {
                // Lift the blade back while winding up an attack, then snap down for the strike.
                bool windingUp = brain != null && brain.IsAttacking;
                swing = windingUp
                    ? Mathf.MoveTowards(swing, 1f, Time.deltaTime / 0.35f)
                    : Mathf.MoveTowards(swing, 0f, Time.deltaTime / 0.08f);
                axis = Quaternion.AngleAxis(-swingRaise * swing, characterRoot.right) * axis;

                // Edges line up with the knuckles: the blade's width runs along the finger direction.
                transform.SetPositionAndRotation(grip, Quaternion.LookRotation(axis, Vector3.Cross(axis, across)));
            }
            else
            {
                // Bow: limbs run along the fist's axis. It faces forward and away from the body, so
                // the string is on the body side. With the arm hanging, the thumb points forward and
                // the bow runs front to back, so "away from the body" is the only sensible facing.
                Vector3 outward = Vector3.ProjectOnPlane(hand.position - characterRoot.position, Vector3.up);
                outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : characterRoot.right;
                Vector3 facing = Vector3.ProjectOnPlane(characterRoot.forward + outward * 0.6f, axis);
                if (facing.sqrMagnitude < 1e-6f) facing = Vector3.ProjectOnPlane(characterRoot.up, axis);
                if (facing.sqrMagnitude < 1e-6f) facing = characterRoot.forward;
                transform.SetPositionAndRotation(grip, Quaternion.LookRotation(facing.normalized, axis));
            }
        }
    }
}
