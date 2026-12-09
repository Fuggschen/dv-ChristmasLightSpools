using System;
using System.Collections.Generic;
using DV;
using DV.CabControls;
using DV.Interaction;
using UnityEngine;

namespace ChristmasLightSpools.Game
{
    // Capsules along the strand on the Interactable layer. The hammer (GadgetRemover) finds the gadget
    // through them, and a runtime cab button on them takes the empty-hand click.
    public static class StrandHitbox
    {
        public const float DefaultRadius = 0.025f;
        private const float SegmentLength = 0.5f;

        public static GameObject Create(Transform parent, Vector3[] localPoints, Action onClicked, float radius = DefaultRadius)
        {
            int layer = Layers.DVLayer.Interactable.ToInt();

            // Components added to an inactive object set themselves up on activation.
            var root = new GameObject("[christmas light strand hitbox]");
            root.SetActive(false);
            root.layer = layer;
            root.transform.SetParent(parent, false);

            var capsules = new List<GameObject>();
            int start = 0;
            for (int i = 1; i < localPoints.Length; i++)
            {
                bool last = i == localPoints.Length - 1;
                if (!last && Vector3.Distance(localPoints[start], localPoints[i]) < SegmentLength) continue;
                capsules.Add(CreateCapsule(root.transform, localPoints[start], localPoints[i], layer, radius));
                start = i;
            }

            var spec = root.AddComponent<DV.CabControls.Spec.Button>();
            spec.createRigidbody = false;
            spec.useJoints = false;
            // Nothing moves when pressed.
            spec.pushLocalOffset = Vector3.zero;
            spec.colliderGameObjects = capsules.ToArray();
            // VRTK throws for a runtime button without poses.
            spec.handPosesOverride = new InteractionHandPoses();
            spec.disableTouchUse = true;
            root.SetActive(true);

            var control = root.GetComponent<ButtonBase>();
            if (control != null)
            {
                control.Used += onClicked;
            }
            else
            {
                Main.Error("Light strand hitbox did not become a button; clicking it will do nothing");
            }
            return root;
        }

        private static GameObject CreateCapsule(Transform parent, Vector3 from, Vector3 to, int layer, float radius)
        {
            var go = new GameObject("capsule");
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (from + to) * 0.5f;
            Vector3 direction = to - from;
            if (direction.sqrMagnitude > 1e-8f)
            {
                go.transform.localRotation = Quaternion.LookRotation(direction);
            }

            var capsule = go.AddComponent<CapsuleCollider>();
            // Along local Z, where LookRotation points.
            capsule.direction = 2;
            capsule.radius = radius;
            capsule.height = direction.magnitude + 2f * radius;
            return go;
        }
    }
}
