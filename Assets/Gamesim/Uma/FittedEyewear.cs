using System;
using Gamesim.Presentation;
using UnityEngine;

namespace Gamesim.Uma
{
    /// <summary>One authored mesh baked into the head bone's local space for one playable race.</summary>
    public sealed class FittedEyewear : ScriptableObject
    {
        public const string Prefix = "gs-fitted-";
        internal const string HolderName = "Gamesim fitted eyewear";
        public string id, label, race;
        [Tooltip("Offer this design for manual selection in the character creator. Enable on every playable body fit.")]
        public bool offerInCreator;
        public Mesh mesh;
        public Material[] materials;
        public Sprite thumbnail;
        public Vector3 leftEye, rightEye;

        public bool Complete => id != null && id.StartsWith(Prefix, StringComparison.Ordinal) && id.Length > Prefix.Length
            && !string.IsNullOrWhiteSpace(label) && !string.IsNullOrEmpty(race) && mesh != null && mesh.vertexCount > 0
            && materials != null && materials.Length > 0 && materials.Length == mesh.subMeshCount
            && Array.TrueForAll(materials, material => material != null) && thumbnail != null
            && HasEyeSpan(rightEye - leftEye);

        private static bool HasEyeSpan(Vector3 axis)
        {
            float lengthSquared = axis.sqrMagnitude;
            return lengthSquared > 1e-8f && !float.IsInfinity(lengthSquared);
        }

        internal GrownPiece Attach(Transform head) => GrownPiece.AttachShared(head, HolderName, id, mesh, materials);

        /// <summary>Maps the two baked markers to the live eye centres in head-local space.
        /// Uniform scaling preserves the frame's shape for any direction of the baked eye line.</summary>
        public bool TryAlignment(Vector3 left, Vector3 right, out Pose pose, out float scale)
        {
            var baked = rightEye - leftEye;
            var current = right - left;
            pose = Pose.identity;
            scale = 1f;
            if (!HasEyeSpan(baked) || !HasEyeSpan(current)) return false;
            scale = current.magnitude / baked.magnitude;
            var turn = Quaternion.FromToRotation(baked, current);
            pose = new Pose(left - turn * (leftEye * scale), turn);
            return true;
        }

        internal void Align(Animator rig, Transform frame)
        {
            var left = rig.GetBoneTransform(HumanBodyBones.LeftEye);
            var right = rig.GetBoneTransform(HumanBodyBones.RightEye);
            if (left == null || right == null) return;
            var head = frame.parent;
            if (!TryAlignment(head.InverseTransformPoint(left.position), head.InverseTransformPoint(right.position),
                    out var pose, out float scale)) return;
            frame.SetLocalPositionAndRotation(pose.position, pose.rotation);
            frame.localScale = Vector3.one * scale;
        }
    }
}
