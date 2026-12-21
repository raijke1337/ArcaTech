using UnityEngine;

namespace Arcatech
{

    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    public class SpringSocket : MonoBehaviour
    {
        [Header("Position Spring")] [SerializeField]
        private bool positionSpring = true;

        [SerializeField, Min(0.1f)] private float positionFrequency = 5f;
        [SerializeField, Min(0f)] private float positionDamping = 0.85f;
        [SerializeField, Min(0f)] private float positionInertia = 1f;

        [SerializeField] private Vector3 maxPositionOffset =
            new Vector3(0.005f, 0.015f, 0.005f);

        [Header("Rotation Spring")] [SerializeField]
        private bool rotationSpring = true;

        [SerializeField, Min(0.1f)] private float rotationFrequency = 3.5f;
        [SerializeField, Min(0f)] private float rotationDamping = 0.75f;
        [SerializeField, Min(0f)] private float rotationInertia = 1f;

        [SerializeField] private Vector3 maxRotationOffset =
            new Vector3(5f, 3f, 8f);

        [Header("Simulation")] [SerializeField, Range(1, 16)]
        private int substeps = 4;

        [SerializeField, Min(0.01f)] private float teleportThreshold = 0.5f;
        [SerializeField] private bool simulateWhenEmpty = false;

        private Vector3 restLocalPosition;
        private Quaternion restLocalRotation;

        private Vector3 previousWorldPosition;
        private Quaternion previousWorldRotation;

        private Vector3 positionOffset;
        private Vector3 positionVelocity;

        private Vector3 rotationOffset;
        private Vector3 rotationVelocity;

        private bool initialized;

        private void Awake()
        {
            restLocalPosition = transform.localPosition;
            restLocalRotation = transform.localRotation;

            initialized = true;
            ResetSimulation();
        }

        private void OnEnable()
        {
            if (initialized)
                ResetSimulation();
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;

            if (dt <= 0f)
                return;

            if (!simulateWhenEmpty && transform.childCount == 0)
            {
                ResetSimulation();
                return;
            }

            GetRestWorldPose(
                out Vector3 worldPosition,
                out Quaternion worldRotation
            );

            Vector3 worldDelta =
                worldPosition - previousWorldPosition;

            if (worldDelta.sqrMagnitude >
                teleportThreshold * teleportThreshold || dt > 0.1f)
            {
                ResetSimulation();
                return;
            }

            Quaternion inverseRotation = Quaternion.Inverse(worldRotation);

            // Preserve the spring state when the reference frame rotates.
            Quaternion frameDelta =
                inverseRotation * previousWorldRotation;

            positionOffset = frameDelta * positionOffset;
            positionVelocity = frameDelta * positionVelocity;

            rotationOffset = frameDelta * rotationOffset;
            rotationVelocity = frameDelta * rotationVelocity;

            // Translational inertia.
            Vector3 localDelta = inverseRotation * worldDelta;

            if (positionSpring)
                positionOffset -= localDelta * positionInertia;
            else
                positionOffset = positionVelocity = Vector3.zero;

            // Rotational inertia.
            Quaternion rotationDelta =
                inverseRotation * previousWorldRotation;

            Vector3 angularDelta = ToRotationVector(rotationDelta);

            if (rotationSpring)
                rotationOffset += angularDelta * rotationInertia;
            else
                rotationOffset = rotationVelocity = Vector3.zero;

            previousWorldPosition = worldPosition;
            previousWorldRotation = worldRotation;

            int steps = Mathf.Max(1, substeps);
            float stepDt = dt / steps;

            for (int i = 0; i < steps; i++)
            {
                if (positionSpring)
                {
                    SimulateSpring(
                        ref positionOffset,
                        ref positionVelocity,
                        positionFrequency,
                        positionDamping,
                        stepDt
                    );

                    ApplyLimits(
                        ref positionOffset,
                        ref positionVelocity,
                        maxPositionOffset
                    );
                }

                if (rotationSpring)
                {
                    SimulateSpring(
                        ref rotationOffset,
                        ref rotationVelocity,
                        rotationFrequency,
                        rotationDamping,
                        stepDt
                    );

                    ApplyLimits(
                        ref rotationOffset,
                        ref rotationVelocity,
                        maxRotationOffset
                    );
                }
            }

            Vector3 worldOffset = worldRotation * positionOffset;

            Vector3 parentSpaceOffset = transform.parent != null
                ? transform.parent.InverseTransformVector(worldOffset)
                : worldOffset;

            transform.localPosition =
                restLocalPosition + parentSpaceOffset;

            transform.localRotation =
                restLocalRotation * FromRotationVector(rotationOffset);
        }

        public void ResetSimulation()
        {
            if (!initialized)
                return;

            positionOffset = Vector3.zero;
            positionVelocity = Vector3.zero;

            rotationOffset = Vector3.zero;
            rotationVelocity = Vector3.zero;

            transform.localPosition = restLocalPosition;
            transform.localRotation = restLocalRotation;

            GetRestWorldPose(
                out previousWorldPosition,
                out previousWorldRotation
            );
        }

        private void GetRestWorldPose(
            out Vector3 position,
            out Quaternion rotation)
        {
            Transform parent = transform.parent;

            if (parent != null)
            {
                position = parent.TransformPoint(restLocalPosition);
                rotation = parent.rotation * restLocalRotation;
            }
            else
            {
                position = restLocalPosition;
                rotation = restLocalRotation;
            }
        }

        private static void SimulateSpring(
            ref Vector3 offset,
            ref Vector3 velocity,
            float frequency,
            float damping,
            float dt)
        {
            float omega = 2f * Mathf.PI * frequency;
            float stiffness = omega * omega;
            float drag = 2f * damping * omega;

            // Implicit spring integration.
            float denominator =
                1f + drag * dt + stiffness * dt * dt;

            velocity =
                (velocity - stiffness * offset * dt) / denominator;

            offset += velocity * dt;
        }

        private static void ApplyLimits(
            ref Vector3 offset,
            ref Vector3 velocity,
            Vector3 limits)
        {
            for (int i = 0; i < 3; i++)
            {
                float limit = Mathf.Abs(limits[i]);

                if (limit == 0f)
                {
                    offset[i] = 0f;
                    velocity[i] = 0f;
                }
                else if (offset[i] > limit)
                {
                    offset[i] = limit;
                    velocity[i] = Mathf.Min(velocity[i], 0f);
                }
                else if (offset[i] < -limit)
                {
                    offset[i] = -limit;
                    velocity[i] = Mathf.Max(velocity[i], 0f);
                }
            }
        }

        private static Vector3 ToRotationVector(Quaternion rotation)
        {
            rotation.ToAngleAxis(out float angle, out Vector3 axis);

            if (angle > 180f)
                angle -= 360f;

            if (Mathf.Abs(angle) < 0.0001f)
                return Vector3.zero;

            return axis * angle;
        }

        private static Quaternion FromRotationVector(Vector3 vector)
        {
            float angle = vector.magnitude;

            if (angle < 0.0001f)
                return Quaternion.identity;

            return Quaternion.AngleAxis(angle, vector / angle);
        }
    }
}