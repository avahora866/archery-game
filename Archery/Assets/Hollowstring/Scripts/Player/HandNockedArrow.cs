using UnityEngine;

namespace Hollowstring
{
    /// <summary>
    /// For a character holding the bow in its hand: shows an arrow on the string while drawing,
    /// from the draw hand (the nock) through the bow's grip, tipped in the current arrow type's
    /// colour. Shots leave from that arrow's tip, so they visibly come off the bow.
    /// Runs after the Animator, the aim correction and the hand attachment have placed everything.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class HandNockedArrow : MonoBehaviour
    {
        BowController bow;
        Transform drawHand, drawFinger, grip, muzzle, arrow;
        ArrowType shownType;

        public void Init(BowController bowController, Animator animator, Transform bowGrip, Transform shotMuzzle)
        {
            bow = bowController;
            drawHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            drawFinger = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            grip = bowGrip;
            muzzle = shotMuzzle;

            arrow = new GameObject("Nocked Arrow").transform;
            arrow.SetParent(transform, false);
            arrow.gameObject.layer = gameObject.layer;
            arrow.gameObject.SetActive(false);
        }

        /// <summary>The arrow on the string, or null when none is shown.</summary>
        public Transform ShownArrow => arrow != null && arrow.gameObject.activeSelf ? arrow : null;

        void LateUpdate()
        {
            if (bow == null || drawHand == null || grip == null) return;

            // The nock sits between the draw hand and its fingers, where the string is held.
            Vector3 nock = drawFinger != null ? Vector3.Lerp(drawHand.position, drawFinger.position, 0.6f) : drawHand.position;
            Vector3 toGrip = grip.position - nock;
            Vector3 dir = toGrip.sqrMagnitude > 1e-4f ? toGrip.normalized : transform.forward;
            Vector3 tip = nock + dir * Arrow.Length;

            muzzle.SetPositionAndRotation(tip, Quaternion.LookRotation(dir));

            bool show = bow.IsAiming && bow.IsDrawing && bow.CurrentType != null;
            if (arrow.gameObject.activeSelf != show) arrow.gameObject.SetActive(show);
            if (!show) return;

            if (shownType != bow.CurrentType)
            {
                shownType = bow.CurrentType;
                for (int i = arrow.childCount - 1; i >= 0; i--) Destroy(arrow.GetChild(i).gameObject);
                Arrow.BuildVisual(arrow, shownType.color);
                GameLayers.SetLayerRecursively(arrow.gameObject, gameObject.layer);
            }
            // The arrow's origin is its tip; it extends back to the nock.
            arrow.SetPositionAndRotation(tip, Quaternion.LookRotation(dir));
        }
    }
}
