using System;
using UnityEngine;

namespace Black_Hole_Tornado.Scripts
{
    public class SimpleCameraController : MonoBehaviour
    {
        class CameraState 
        {
            public float yaw;
            public float pitch;
            public float roll;
            public float x;
            public float y;
            public float z;

            public void SetFromTransform(Transform t)
            {
                pitch = t.eulerAngles.x;
                yaw = t.eulerAngles.y;
                roll = t.eulerAngles.z;
                x = t.position.x;
                y = t.position.y;
                z = t.position.z;
            }

            public void Translate(Vector3 translation)
            {
                Vector3 rotatedTranslation = Quaternion.Euler(pitch, yaw, roll) * translation;
                x += rotatedTranslation.x;
                y += rotatedTranslation.y;
                z += rotatedTranslation.z;
            }

            public void LerpTowards(CameraState target, float positionLerpPct, float rotationLerpPct)
            {
                yaw = Mathf.Lerp(yaw, target.yaw, rotationLerpPct);
                pitch = Mathf.Lerp(pitch, target.pitch, rotationLerpPct);
                roll = Mathf.Lerp(roll, target.roll, rotationLerpPct);

                x = Mathf.Lerp(x, target.x, positionLerpPct);
                y = Mathf.Lerp(y, target.y, positionLerpPct);
                z = Mathf.Lerp(z, target.z, positionLerpPct);
            }

            public void UpdateTransform(Transform t)
            {
                t.eulerAngles = new Vector3(pitch, yaw, roll);
                t.position = new Vector3(x, y, z);
            }
        }

        CameraState m_TargetCameraState = new CameraState();
        CameraState m_InterpolatingCameraState = new CameraState();

        [Header("Movement Settings")]
        [Tooltip("Base speed of camera movement")]
        public float movementSpeed = 1f;

        [Tooltip("Boost factor adjusted by the scroll wheel")]
        public float boost = 0.2f;

        [Tooltip("Time for smooth position interpolation")]
        public float positionLerpTime = 2.2f;

        [Header("Rotation Settings")]
        [Tooltip("Mouse sensitivity curve")]
        public AnimationCurve mouseSensitivityCurve = new AnimationCurve(new Keyframe(0f, 0.5f, 0f, 5f), new Keyframe(1f, 2.5f, 0f, 0f));

        [Tooltip("Time for smooth rotation interpolation")]
        public float rotationLerpTime = 2.0f;

        [Tooltip("Invert Y-axis for mouse movement")]
        public bool invertY = false;

        [Tooltip("Sensitivity adjustment amount with the scroll wheel")]
        public float scrollSensitivity = 0.1f;

        [Tooltip("Time for mouse sensitivity to reach full value")]
        public float mouseSensitivityAccelerationTime = 1f;

        [Header("Focal Length Settings")]
        [Tooltip("Default focal length value")]
        public float defaultFocalLength = 20.78f;

        [Tooltip("Focal length adjustment speed")]
        public float focalLengthAdjustmentSpeed = 1f;

        [Tooltip("Minimum focal length value")]
        public float minFocalLength = 10f;

        [Tooltip("Maximum focal length value")]
        public float maxFocalLength = 100f;

        private float currentMouseSensitivity = 0.1f;
        private float targetMouseSensitivity = 0.5f;
        private float maxMouseSensitivity;
        private float currentSpeedMultiplier = 1f;
        private float targetSpeedMultiplier = 1f;
        private float speedAdjustmentRate = 1f;
        private Camera mainCamera;
        private float currentFocalLength;

        void OnEnable()
        {
            m_TargetCameraState.SetFromTransform(transform);
            m_InterpolatingCameraState.SetFromTransform(transform);
            maxMouseSensitivity = mouseSensitivityCurve.Evaluate(1f);
            
            // Get the camera component
            mainCamera = GetComponent<Camera>();
            if (mainCamera == null)
            {
                mainCamera = GetComponentInChildren<Camera>();
            }
            
            // Initialize focal length
            if (mainCamera != null)
            {
                currentFocalLength = defaultFocalLength;
                UpdateCameraFocalLength();
            }
            else
            {
                Debug.LogWarning("No camera found on or as child of this GameObject. Focal length control will not work.");
            }
        }

        void UpdateCameraFocalLength()
        {
            if (mainCamera != null)
            {
                // Update the camera's field of view based on focal length
                // FOV = 2 * arctan(sensorSize / (2 * focalLength))
                // Using a standard 35mm sensor height of 24mm
                float sensorHeight = 24f;
                float fovInDegrees = 2f * Mathf.Atan(sensorHeight / (2f * currentFocalLength)) * Mathf.Rad2Deg;
                mainCamera.fieldOfView = fovInDegrees;
            }
        }

        Vector3 GetInputTranslationDirection()
        {
            Vector3 direction = new Vector3();
            if (Input.GetKey(KeyCode.W)) direction += Vector3.forward;
            if (Input.GetKey(KeyCode.S)) direction += Vector3.back;
            if (Input.GetKey(KeyCode.A)) direction += Vector3.left;
            if (Input.GetKey(KeyCode.D)) direction += Vector3.right;
            if (Input.GetKey(KeyCode.Q)) direction += Vector3.down;
            if (Input.GetKey(KeyCode.E)) direction += Vector3.up;
            return direction;
        }

        void Update()
        {
            Vector3 translation = Vector3.zero;
           
            if (Input.GetKey(KeyCode.Escape))
            {
                Application.Quit();
            #if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
            #endif
            }

            if (Input.GetMouseButtonDown(1))
            {
                Cursor.lockState = CursorLockMode.Locked;
            }
            if (Input.GetMouseButtonUp(1))
            {
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.None;
            }

            // Handle focal length control
            if (mainCamera != null)
            {
                // Reset focal length when middle mouse button is pressed
                if (Input.GetMouseButtonDown(2))
                {
                    currentFocalLength = defaultFocalLength;
                    UpdateCameraFocalLength();
                }
                
                // Change focal length with scroll wheel when not adjusting movement speed
                if (!Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetMouseButton(1))
                {
                    float scrollDelta = Input.mouseScrollDelta.y;
                    if (scrollDelta != 0)
                    {
                        currentFocalLength += scrollDelta * focalLengthAdjustmentSpeed;
                        currentFocalLength = Mathf.Clamp(currentFocalLength, minFocalLength, maxFocalLength);
                        UpdateCameraFocalLength();
                    }
                }
            }

            // Gradual mouse sensitivity increase with inertia
            if (Input.GetMouseButton(1))
            {
                var mouseMovement = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y") * (invertY ? 1 : -1));

                // Calculate target sensitivity based on mouse movement
                targetMouseSensitivity = mouseSensitivityCurve.Evaluate(mouseMovement.magnitude);

                // Smooth transition of mouse sensitivity from the current to the target value
                currentMouseSensitivity = Mathf.Lerp(currentMouseSensitivity, targetMouseSensitivity, Time.deltaTime / mouseSensitivityAccelerationTime);

                // Apply smooth rotation to the target camera state
                m_TargetCameraState.yaw += mouseMovement.x * currentMouseSensitivity;
                m_TargetCameraState.pitch += mouseMovement.y * currentMouseSensitivity;
            }
            else
            {
                // Gradually reduce sensitivity when mouse button is released
                currentMouseSensitivity = Mathf.Lerp(currentMouseSensitivity, 0.1f, Time.deltaTime / mouseSensitivityAccelerationTime);
            }

            // Adjust mouse sensitivity with scroll wheel when right mouse button is pressed
            if (Input.GetMouseButton(1) && Input.mouseScrollDelta.y != 0)
            {
                currentMouseSensitivity = Mathf.Clamp(
                    currentMouseSensitivity + (Input.mouseScrollDelta.y * scrollSensitivity),
                    0.1f,
                    maxMouseSensitivity
                );
            }

            // Handle movement speed adjustments with Shift and Alt keys
            if (Input.GetKeyDown(KeyCode.LeftShift)) targetSpeedMultiplier += 1f;
            if (Input.GetKeyDown(KeyCode.LeftAlt)) targetSpeedMultiplier -= 1f;

            if (Input.GetKey(KeyCode.LeftShift))
                targetSpeedMultiplier += speedAdjustmentRate * Time.deltaTime;
            if (Input.GetKey(KeyCode.LeftAlt))
                targetSpeedMultiplier -= speedAdjustmentRate * Time.deltaTime;

            if (!Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.LeftAlt))
                targetSpeedMultiplier = Mathf.MoveTowards(targetSpeedMultiplier, 1f, speedAdjustmentRate * Time.deltaTime);

            targetSpeedMultiplier = Mathf.Max(1f, targetSpeedMultiplier);

            translation = GetInputTranslationDirection() * movementSpeed * targetSpeedMultiplier * Time.deltaTime;
            
            // Only adjust boost with scroll wheel when holding shift
            if (Input.GetKey(KeyCode.LeftShift))
            {
                boost += Input.mouseScrollDelta.y * 0.2f;
            }
            
            translation *= Mathf.Pow(2.0f, boost);

            m_TargetCameraState.Translate(translation);

            var positionLerpPct = 1f - Mathf.Exp((Mathf.Log(1f - 0.99f) / positionLerpTime) * Time.deltaTime);
            var rotationLerpPct = 1f - Mathf.Exp((Mathf.Log(1f - 0.99f) / rotationLerpTime) * Time.deltaTime);
            m_InterpolatingCameraState.LerpTowards(m_TargetCameraState, positionLerpPct, rotationLerpPct);

            m_InterpolatingCameraState.UpdateTransform(transform);
        }
    }
}
