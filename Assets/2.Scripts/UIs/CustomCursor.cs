using UnityEngine;

/// <summary>
/// 커서를 따라다니는 스프라이트를 조정해주는 스크립트
/// </summary>
public class CustomCursor : MonoBehaviour
{
    RectTransform _rect;
    Canvas _parentCanvas;

    public float followSpeed = 25f;

    // 결과창·설명창 같은 다른 Canvas보다 항상 앞에 그린다
    const int TopSortingOrder = 1000;

    void Awake()
    {
        _rect = GetComponent<RectTransform>();
        _parentCanvas = transform.parent != null ? transform.parent.GetComponentInParent<Canvas>() : null;

        if (!TryGetComponent(out Canvas own)) own = gameObject.AddComponent<Canvas>();
        own.overrideSorting = true;
        own.sortingOrder = TopSortingOrder;
    }

    void Start()
    {
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Confined;
    }

    void Update()
    {
        Vector2 localPos;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            _parentCanvas.transform as RectTransform,
            Input.mousePosition,
            _parentCanvas.worldCamera,
            out localPos
        );

        _rect.anchoredPosition = Vector2.Lerp(
            _rect.anchoredPosition,
            localPos,
            Time.unscaledDeltaTime * followSpeed
        );
    }

    void OnDisable()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }
}