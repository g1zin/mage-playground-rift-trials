using UnityEngine;

namespace VFXLab
{
    // Local pose only: the spell owns flight, particles, impact and lifetime.
    public sealed class FireDragonPose : MonoBehaviour
    {
        public Transform leftWing, rightWing, tail, jaw;
        public Transform[] flameAnchors;
        public void Animate(float age)
        {
            float flap = Mathf.Sin(age * 9f);
            leftWing.localRotation = Quaternion.Euler(0, 0, 14f + flap * 27f);
            rightWing.localRotation = Quaternion.Euler(0, 0, -14f - flap * 27f);
            tail.localRotation = Quaternion.Euler(0, Mathf.Sin(age * 5f) * 18f, 0);
            jaw.localRotation = Quaternion.Euler(8f + (Mathf.Sin(age * 5f) + 1f) * 5f, 0, 0);
        }
        public Vector3 FlamePosition(int index) => flameAnchors[index].position;
    }
}
