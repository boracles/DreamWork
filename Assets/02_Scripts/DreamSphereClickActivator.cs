using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class DreamSphereClickActivator : MonoBehaviour
{
    public Camera targetCamera;
    public string splineChildName = "Spline";

    void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
    }

    void Update()
    {
        bool clicked = false;

#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            clicked = true;
#else
        if (Input.GetMouseButtonDown(0))
            clicked = true;
#endif

        if (!clicked) return;

#if ENABLE_INPUT_SYSTEM
        Vector2 mousePos = Mouse.current.position.ReadValue();
#else
        Vector2 mousePos = Input.mousePosition;
#endif

        Ray ray = targetCamera.ScreenPointToRay(mousePos);

        if (Physics.Raycast(ray, out RaycastHit hit))
        {
            Transform clickedObject = hit.transform;

            if (clickedObject.name.StartsWith("DreamSphere"))
            {
                ActivateSplineAndGrow(clickedObject);
            }
        }
    }

    void ActivateSplineAndGrow(Transform dreamSphere)
    {
        Transform spline = dreamSphere.Find(splineChildName);

        if (spline == null)
        {
            Debug.LogWarning($"{dreamSphere.name} 안에 {splineChildName} 자식 오브젝트가 없습니다.");
            return;
        }

        // 1. Spline 활성화
        spline.gameObject.SetActive(true);

        // 2. Spline에 붙어 있는 GrowthRateController 찾기
        GrowthRateController growth = spline.GetComponent<GrowthRateController>();

        if (growth == null)
        {
            Debug.LogWarning($"{spline.name}에 GrowthRateController가 없습니다.");
            return;
        }

        // 3. Growth 실행
        growth.ResetGrowth();
        growth.PlayGrowth();
    }
}