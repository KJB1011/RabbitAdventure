using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 버튼에 마우스를 올리면 살짝 커지며 흔들리고, 누르면 꾹 눌린다
/// </summary>
public class UIButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] float _hoverScale = 1.08f;
    [SerializeField] float _pressScale = 0.94f;
    [SerializeField] float _wobble = 4f;

    Vector3 _base = Vector3.one;
    bool _hover;

    void Awake() => _base = transform.localScale == Vector3.zero ? Vector3.one : transform.localScale;

    /// <summary>등장 연출이 크기를 바꾼 뒤 기준 크기를 다시 잡을 때</summary>
    public void SetBaseScale(Vector3 scale) => _base = scale;

    void ScaleTo(float k, float time, Ease ease)
    {
        transform.DOKill();
        transform.DOScale(_base * k, time).SetEase(ease).SetLink(gameObject);
    }

    public void OnPointerEnter(PointerEventData e)
    {
        _hover = true;
        ScaleTo(_hoverScale, 0.18f, Ease.OutBack);
        transform.localRotation = Quaternion.identity;
        transform.DOPunchRotation(new Vector3(0f, 0f, _wobble), 0.35f, 8, 0.6f).SetLink(gameObject);
    }

    public void OnPointerExit(PointerEventData e)
    {
        _hover = false;
        ScaleTo(1f, 0.15f, Ease.OutQuad);
        transform.localRotation = Quaternion.identity;
    }

    public void OnPointerDown(PointerEventData e) => ScaleTo(_pressScale, 0.06f, Ease.OutQuad);

    public void OnPointerUp(PointerEventData e) => ScaleTo(_hover ? _hoverScale : 1f, 0.2f, Ease.OutBack);

    void OnDisable()
    {
        transform.DOKill();
        transform.localScale = _base;
        transform.localRotation = Quaternion.identity;
        _hover = false;
    }
}
