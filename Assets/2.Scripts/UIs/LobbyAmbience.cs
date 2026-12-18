using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 로비 배경 분위기: 반짝이는 별, 달빛 빛무리, 실루엣 뒤 달빛, 떠다니는 반딧불, 마우스 패럴랙스.
/// 모두 시작할 때 코드로 만들고, 씬에 미리 놓인 배경(산·달·실루엣)은 움직이기만 한다.
/// </summary>
public class LobbyAmbience : MonoBehaviour
{
    [System.Serializable]
    public class ParallaxLayer
    {
        public Transform target;
        [Tooltip("마우스가 화면 끝에 있을 때 움직이는 거리 (월드 단위)")]
        public float strength = 0.2f;
        [HideInInspector] public Vector3 basePos;
    }

    [Header("그림")]
    [SerializeField] Sprite _starSprite;
    [SerializeField] Sprite _glowSprite;

    [Header("별 (월드, 산 뒤)")]
    [SerializeField] int _starCount = 60;
    [SerializeField] int _starSortingOrder = -10;
    [Tooltip("별이 뜨는 화면 높이 범위 (0 = 아래, 1 = 위)")]
    [SerializeField] Vector2 _starHeight = new Vector2(0.35f, 1f);
    [SerializeField] Vector2 _starSize = new Vector2(0.06f, 0.16f);
    [SerializeField] Color _starColor = new Color(1f, 0.95f, 0.85f);

    [Header("달")]
    [SerializeField] SpriteRenderer _moon;
    [SerializeField] Color _moonColor = new Color(1f, 0.97f, 0.86f);
    [SerializeField] Color _moonGlowColor = new Color(1f, 0.9f, 0.75f, 0.35f);
    [SerializeField] float _moonGlowSize = 4f;
    [Tooltip("달빛 빛무리 그리기 순서 (산 뒤, 별 앞)")]
    [SerializeField] int _moonGlowOrder = -4;

    [Header("실루엣 뒤 달빛 (UI)")]
    [SerializeField] Image _backlight;
    [SerializeField] Color _backlightColor = new Color(0.85f, 0.75f, 1f, 0.35f);

    [Header("반딧불 (UI)")]
    [SerializeField] RectTransform _fireflyRoot;
    [SerializeField] int _fireflyCount = 26;
    [SerializeField] Vector2 _fireflySize = new Vector2(10f, 26f);
    [SerializeField] float _fireflySpeed = 25f;
    [SerializeField] Color[] _fireflyColors =
    {
        new Color(1f, 0.92f, 0.55f),
        new Color(0.75f, 1f, 0.7f),
        new Color(1f, 0.7f, 0.9f),
    };

    [Header("마우스 패럴랙스")]
    [SerializeField] List<ParallaxLayer> _layers = new();
    [Tooltip("UI 쪽 (실루엣·반딧불) 움직임. 화면 끝에서의 픽셀 거리")]
    [SerializeField] RectTransform _uiParallax;
    [SerializeField] float _uiStrength = 30f;
    [SerializeField] float _followSpeed = 3f;
    [Tooltip("패럴랙스로 움직여도 가장자리가 보이지 않게 배경을 키우는 배율")]
    [SerializeField] float _layerOverscale = 1.06f;

    class Firefly
    {
        public RectTransform rt;
        public Image img;
        public Vector2 pos;
        public float seed;
        public float speed;
    }

    readonly List<Firefly> _fireflies = new();
    Vector2 _uiBase;
    Vector2 _mouse;      // -1 ~ 1, 부드럽게 따라간다
    Vector2 _uiSize;

    void Start()
    {
        foreach (var layer in _layers)
        {
            if (layer.target == null) continue;
            layer.basePos = layer.target.position;
            layer.target.localScale *= _layerOverscale;
        }
        if (_uiParallax != null) _uiBase = _uiParallax.anchoredPosition;

        MakeStars();
        MakeMoonGlow();
        MakeBacklight();
        MakeFireflies();
    }

    // ── 별 ──────────────────────────────────────────────────────
    void MakeStars()
    {
        var cam = Camera.main;
        if (cam == null || _starSprite == null) return;
        var root = new GameObject("Stars").transform;
        root.SetParent(transform, false);

        for (int i = 0; i < _starCount; i++)
        {
            Vector3 p = cam.ViewportToWorldPoint(new Vector3(Random.value, Random.Range(_starHeight.x, _starHeight.y), 0f));
            p.z = 0f;
            var go = new GameObject("Star");
            go.transform.SetParent(root, false);
            go.transform.position = p;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _starSprite;
            sr.sortingOrder = _starSortingOrder;
            float size = Random.Range(_starSize.x, _starSize.y);
            go.transform.localScale = Vector3.one * (size / _starSprite.bounds.size.x);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));

            // 저마다 다른 박자로 반짝인다
            var c = _starColor;
            c.a = Random.Range(0.25f, 0.6f);
            sr.color = c;
            sr.DOFade(Random.Range(0.8f, 1f), Random.Range(0.6f, 1.8f))
              .SetDelay(Random.Range(0f, 2f)).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(go);
        }
        _layers.Add(new ParallaxLayer { target = root, strength = 0.05f, basePos = root.position });
    }

    // ── 달 ──────────────────────────────────────────────────────
    void MakeMoonGlow()
    {
        if (_moon == null || _glowSprite == null) return;
        _moon.color = _moonColor;

        // 달 오브젝트가 꺼져 있어도(하늘 그림에 달이 그려진 경우) 그 자리에 빛무리를 둔다
        var go = new GameObject("MoonGlow");
        go.transform.SetParent(_moon.transform.parent, false);
        go.transform.position = _moon.transform.position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = _glowSprite;
        sr.sortingLayerID = _moon.sortingLayerID;
        sr.sortingOrder = _moonGlowOrder;
        sr.color = _moonGlowColor;
        // 달 크기와 상관없이 월드 크기로 맞춘다
        float world = _moonGlowSize / Mathf.Max(0.01f, _glowSprite.bounds.size.x);
        Vector3 parent = go.transform.parent != null ? go.transform.parent.lossyScale : Vector3.one;
        go.transform.localScale = new Vector3(world / parent.x, world / parent.y, 1f);

        go.transform.DOScale(go.transform.localScale * 1.12f, 2.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(go);
        sr.DOFade(_moonGlowColor.a * 0.6f, 2.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(go);
    }

    // ── 실루엣 뒤 달빛 ──────────────────────────────────────────
    void MakeBacklight()
    {
        if (_backlight == null) return;
        if (_glowSprite != null) _backlight.sprite = _glowSprite;
        _backlight.raycastTarget = false;
        _backlight.color = new Color(_backlightColor.r, _backlightColor.g, _backlightColor.b, 0f);
        _backlight.DOFade(_backlightColor.a, 2f).SetDelay(0.6f).OnComplete(() =>
        {
            if (_backlight == null) return;
            _backlight.DOFade(_backlightColor.a * 0.6f, 3f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(_backlight.gameObject);
        }).SetLink(_backlight.gameObject);
    }

    // ── 반딧불 ──────────────────────────────────────────────────
    void MakeFireflies()
    {
        if (_fireflyRoot == null || _glowSprite == null) return;
        _uiSize = _fireflyRoot.rect.size;
        for (int i = 0; i < _fireflyCount; i++)
        {
            var go = new GameObject("Firefly", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_fireflyRoot, false);
            float size = Random.Range(_fireflySize.x, _fireflySize.y);
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = _glowSprite;
            img.raycastTarget = false;
            var c = _fireflyColors.Length > 0 ? _fireflyColors[Random.Range(0, _fireflyColors.Length)] : Color.white;
            c.a = 0f;
            img.color = c;
            img.DOFade(Random.Range(0.5f, 0.95f), Random.Range(0.8f, 1.6f)).SetDelay(Random.Range(0f, 3f))
               .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(go);

            var f = new Firefly
            {
                rt = rt,
                img = img,
                pos = new Vector2(Random.Range(-0.5f, 0.5f) * _uiSize.x, Random.Range(-0.5f, 0.3f) * _uiSize.y),
                seed = Random.Range(0f, 100f),
                speed = _fireflySpeed * Random.Range(0.6f, 1.4f),
            };
            rt.anchoredPosition = f.pos;
            _fireflies.Add(f);
        }
    }

    void Update()
    {
        // 마우스 위치 (-1 ~ 1)
        Vector2 target = Vector2.zero;
        if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
        {
            Vector2 m = Mouse.current.position.ReadValue();
            target = new Vector2(m.x / Screen.width * 2f - 1f, m.y / Screen.height * 2f - 1f);
            target = Vector2.ClampMagnitude(target, 1.5f);
        }
        _mouse = Vector2.Lerp(_mouse, target, 1f - Mathf.Exp(-_followSpeed * Time.deltaTime));

        // 마우스 반대쪽으로 밀리면 가까운 층일수록 많이 움직여 깊이가 느껴진다
        foreach (var layer in _layers)
            if (layer.target != null)
                layer.target.position = layer.basePos - (Vector3)(_mouse * layer.strength);
        if (_uiParallax != null)
            _uiParallax.anchoredPosition = _uiBase - _mouse * _uiStrength;

        MoveFireflies();
    }

    // 반딧불: 노이즈를 따라 천천히 위로 떠다니다가 위로 빠지면 아래에서 다시 나온다
    void MoveFireflies()
    {
        float t = Time.time;
        float halfW = _uiSize.x * 0.5f + 30f, halfH = _uiSize.y * 0.5f + 30f;
        foreach (var f in _fireflies)
        {
            float a = (Mathf.PerlinNoise(f.seed, t * 0.15f) - 0.5f) * Mathf.PI * 2.4f;
            Vector2 dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a) * 0.6f + 0.4f);
            f.pos += dir * f.speed * Time.deltaTime;
            if (f.pos.y > halfH) f.pos = new Vector2(Random.Range(-halfW, halfW), -halfH);
            if (f.pos.x > halfW) f.pos.x = -halfW;
            else if (f.pos.x < -halfW) f.pos.x = halfW;
            f.rt.anchoredPosition = f.pos;
        }
    }
}
