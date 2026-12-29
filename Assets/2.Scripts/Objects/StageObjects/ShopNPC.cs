using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 상점 노드에 서 있는 상인. 이 화면의 플레이어가 가까이 와서 F키를 누르면 상점을 연다 (몇 번이고 다시 열 수 있다).
/// ShopNode가 만들고 Init으로 "말을 걸면 할 일"을 넘겨준다.
/// </summary>
public class ShopNPC : MonoBehaviour
{
    [SerializeField] SpriteRenderer _sprite;

    [Header("말 걸기")]
    [SerializeField] Key _interactKey = Key.F;
    [SerializeField] float _interactRadius = 2.2f;

    [Header("머리 위 글씨")]
    [SerializeField] TMP_FontAsset _labelFont;
    [SerializeField] float _labelFontSize = 3f;
    [SerializeField] float _labelHeight = 1.15f;
    [SerializeField] Color _labelColor = Color.white;
    [SerializeField] Color _nearLabelColor = new Color(1f, 0.85f, 0.35f);

    [Header("숨쉬기")]
    [SerializeField] float _breathSpeed = 2.5f;
    [SerializeField] float _breathAmount = 0.015f;

    TextMeshPro _label;
    System.Action _onInteract;

    public void Init(System.Action onInteract) => _onInteract = onInteract;

    void Awake()
    {
        var go = new GameObject("Label");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, _labelHeight, 0f);
        _label = go.AddComponent<TextMeshPro>();
        if (_labelFont != null) _label.font = _labelFont;
        _label.fontSize = _labelFontSize;
        _label.alignment = TextAlignmentOptions.Center;
        _label.textWrappingMode = TextWrappingModes.NoWrap;
        _label.sortingOrder = _sprite.sortingOrder + 4; // 플레이어보다 위
        ShowGuide(false);
    }

    void Update()
    {
        float breath = Mathf.Sin(Time.time * _breathSpeed) * _breathAmount;
        _sprite.transform.localScale = new Vector3(1f - breath, 1f + breath, 1f);

        var player = IngameManager.Instance != null ? IngameManager.Instance.Player : null; // 이 화면의 플레이어
        if (player == null) return;

        Vector2 toPlayer = player.transform.position - transform.position;
        _sprite.flipX = toPlayer.x < 0f; // 그림은 오른쪽을 본다

        // 창이 열려 있거나 구역을 옮기는 중이면 조작할 수 없으므로 말도 걸 수 없다
        bool near = player.IsControllable && toPlayer.magnitude <= _interactRadius;
        ShowGuide(near);
        if (near && Keyboard.current != null && Keyboard.current[_interactKey].wasPressedThisFrame)
            _onInteract?.Invoke();
    }

    void ShowGuide(bool near)
    {
        string text = near ? $"[{_interactKey}] 상점 열기" : "떠돌이 상인";
        if (_label.text == text) return;
        _label.text = text;
        _label.color = near ? _nearLabelColor : _labelColor;
    }
}
