using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// Joint references for the low-poly characters (explorer, guardian, sentinels). All limbs hang down the local -Y
    /// axis at rest, so rotating a joint around X swings it forward/back. Rest rotations are captured at Awake.
    /// </summary>
    public class ProceduralRig : MonoBehaviour
    {
        public Transform body;        // whole visual (for bob / roll / death fall)
        public Transform hips, spine, head;
        public Transform armL, armR, forearmL, forearmR;
        public Transform legL, legR, shinL, shinR;
        public Transform weapon;

        Quaternion[] rest;
        Transform[] joints;
        Vector3 bodyRestPos;
        Quaternion bodyRestRot;

        void Awake()
        {
            joints = new[] { hips, spine, head, armL, armR, forearmL, forearmR, legL, legR, shinL, shinR };
            rest = new Quaternion[joints.Length];
            for (int i = 0; i < joints.Length; i++) if (joints[i]) rest[i] = joints[i].localRotation;
            if (body) { bodyRestPos = body.localPosition; bodyRestRot = body.localRotation; }
        }

        /// <summary>Sets a joint's rotation as Euler offsets (degrees) from its rest pose, smoothed.</summary>
        public void Pose(Transform j, Vector3 euler, float sharpness = 14f)
        {
            if (j == null) return;
            int i = System.Array.IndexOf(joints, j);
            if (i < 0) return;
            var targetRot = rest[i] * Quaternion.Euler(euler);
            j.localRotation = sharpness <= 0 ? targetRot : Quaternion.Slerp(j.localRotation, targetRot, 1f - Mathf.Exp(-sharpness * Time.deltaTime));
        }

        public void BodyOffset(Vector3 pos, Vector3 euler, float sharpness = 14f)
        {
            if (body == null) return;
            float k = sharpness <= 0 ? 1f : 1f - Mathf.Exp(-sharpness * Time.deltaTime);
            body.localPosition = Vector3.Lerp(body.localPosition, bodyRestPos + pos, k);
            body.localRotation = Quaternion.Slerp(body.localRotation, bodyRestRot * Quaternion.Euler(euler), k);
        }

        /// <summary>Standard walk/run cycle. swing = degrees; phase in radians.</summary>
        public void Locomotion(float phase, float amount, float armSwing, float legSwing, float lean)
        {
            float s = Mathf.Sin(phase), c = Mathf.Sin(phase + Mathf.PI);
            Pose(legL, new Vector3(-s * legSwing * amount, 0, 0));
            Pose(legR, new Vector3(-c * legSwing * amount, 0, 0));
            Pose(shinL, new Vector3(Mathf.Max(0, Mathf.Sin(phase - 1.2f)) * legSwing * 1.3f * amount, 0, 0));
            Pose(shinR, new Vector3(Mathf.Max(0, Mathf.Sin(phase + Mathf.PI - 1.2f)) * legSwing * 1.3f * amount, 0, 0));
            Pose(armL, new Vector3(-c * armSwing * amount, 0, -6));
            Pose(armR, new Vector3(-s * armSwing * amount, 0, 6));
            Pose(forearmL, new Vector3(-(15 + 25 * amount), 0, 0));
            Pose(forearmR, new Vector3(-(15 + 25 * amount), 0, 0));
            Pose(spine, new Vector3(lean * amount, Mathf.Sin(phase) * 6 * amount, 0));
            Pose(hips, new Vector3(0, -Mathf.Sin(phase) * 5 * amount, 0));
            Pose(head, new Vector3(-lean * 0.5f * amount, 0, 0));
        }
    }
}
