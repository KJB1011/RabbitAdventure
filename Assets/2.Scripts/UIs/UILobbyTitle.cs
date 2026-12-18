using DG.Tweening;
using UnityEngine;

/// <summary>
/// 첫 로비의 전반적인 흐름과 연출을 담당하는 스크립트
/// </summary>
public class UILobbyTitle : MonoBehaviour
{
    [SerializeField] RectTransform titleLogo;
    [SerializeField] CanvasGroup _titleCanvas;

    [SerializeField] GameObject _uiStart;
    [SerializeField] GameObject _uiOptionWindow;
    [SerializeField] GameObject _uiModeSelectWindow;   // 싱글플레이 / 멀티플레이 고르는 창
    [SerializeField] TMPro.TMP_Text _modeNoticeText;    // "준비 중이에요" 같은 안내 (비워 둬도 됨)
    [Tooltip("메뉴 창 위의 글자 로고 (등장할 때 통통 튀어나온다)")]
    [SerializeField] RectTransform _logo;

    [Header("버튼 등장")]
    [SerializeField] float _buttonPopDelay = 0.6f;
    [SerializeField] float _buttonPopInterval = 0.08f;

    [Header("페이지 전환 설정")]
    [SerializeField] float _slideOffset = 800f;
    [SerializeField] float _outDuration = 0.35f;
    [SerializeField] float _inDuration = 0.4f;
    [SerializeField] Ease _outEase = Ease.InQuad;
    [SerializeField] Ease _inEase = Ease.OutBack;

    Vector2 _startOrigin;

    void Start()
    {
        _startOrigin = _uiStart.GetComponent<RectTransform>().anchoredPosition;

        _uiStart.SetActive(false);
        _uiOptionWindow.SetActive(false);
        _uiModeSelectWindow.SetActive(false);
        if (_modeNoticeText != null) _modeNoticeText.alpha = 0f;

        // 모든 버튼에 마우스를 올리면 반응하는 연출을 붙인다
        foreach (var button in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!button.TryGetComponent(out UIButtonJuice _)) button.gameObject.AddComponent<UIButtonJuice>();

        SoundManager.Instance.FadeInBGM("BGM/LobbyBGM", 3f);
        StartEffect();
    }

    // 창 안의 버튼들이 하나씩 통통 튀어나온다
    void PopButtons(GameObject window, float delay)
    {
        int i = 0;
        foreach (var button in window.GetComponentsInChildren<UnityEngine.UI.Button>())
        {
            var t = button.transform;
            t.DOKill();
            t.localScale = Vector3.zero;
            t.DOScale(Vector3.one, 0.35f).SetDelay(delay + _buttonPopInterval * i++).SetEase(Ease.OutBack).SetLink(button.gameObject);
        }
    }

    void PopLogo(float delay)
    {
        if (_logo == null) return;
        _logo.DOKill();
        _logo.localScale = Vector3.zero;
        _logo.localRotation = Quaternion.Euler(0f, 0f, -8f);
        _logo.DOScale(Vector3.one, 0.6f).SetDelay(delay).SetEase(Ease.OutBack).SetLink(_logo.gameObject);
        _logo.DOLocalRotate(Vector3.zero, 0.8f).SetDelay(delay).SetEase(Ease.OutElastic).SetLink(_logo.gameObject);
    }

    public void StartEffect()
    {
        _uiStart.SetActive(true);

        titleLogo.anchoredPosition = new Vector2(400, 200);
        _titleCanvas.alpha = 0;

        Sequence seq = DOTween.Sequence();
        seq.Append(titleLogo.DOAnchorPos(new Vector2(400, 0), 1.0f).SetEase(Ease.OutBounce));
        seq.Join(_titleCanvas.DOFade(1, 1.5f).SetDelay(0.5f));
        PopLogo(0.5f);
        PopButtons(_uiStart, _buttonPopDelay + 0.3f);
        seq.OnComplete(() =>
        {
            titleLogo.DOLocalMoveY(10, 2.0f)
                     .SetRelative()
                     .SetLoops(-1, LoopType.Yoyo)
                     .SetEase(Ease.InOutSine);
        });
    }

    // ── 버튼 공통 ─────────────────────────────────────────────

    private void PlayButtonSFX()
    {
        SoundManager.Instance?.PlaySFX("SFX/Button");
    }

    // ── 페이지 전환 ───────────────────────────────────────────

    private void SlideOutToUp(GameObject targetUI, System.Action onComplete = null)
    {
        RectTransform target = targetUI.GetComponent<RectTransform>();
        Vector2 exitPos = target.anchoredPosition + Vector2.up * _slideOffset;
        target.DOAnchorPos(exitPos, _outDuration)
              .SetEase(_outEase)
              .OnComplete(() =>
              {
                  target.gameObject.SetActive(false);
                  onComplete?.Invoke();
              });
    }

    private void SlideOutToDown(GameObject targetUI, System.Action onComplete = null)
    {
        RectTransform target = targetUI.GetComponent<RectTransform>();
        Vector2 exitPos = target.anchoredPosition + Vector2.down * _slideOffset;
        target.DOAnchorPos(exitPos, _outDuration)
              .SetEase(_outEase)
              .OnComplete(() =>
              {
                  target.gameObject.SetActive(false);
                  onComplete?.Invoke();
              });
    }

    private void SlideInFromDown(GameObject targetUI, System.Action onComplete = null)
    {
        RectTransform target = targetUI.GetComponent<RectTransform>();
        target.anchoredPosition = _startOrigin + Vector2.down * _slideOffset;
        target.gameObject.SetActive(true);
        PopButtons(targetUI, _inDuration * 0.5f);

        target.DOAnchorPos(_startOrigin, _inDuration)
              .SetEase(_inEase)
              .OnComplete(() => onComplete?.Invoke());
    }

    private void SlideInFromUp(GameObject targetUI, System.Action onComplete = null)
    {
        RectTransform target = targetUI.GetComponent<RectTransform>();
        target.anchoredPosition = _startOrigin + Vector2.up * _slideOffset;
        target.gameObject.SetActive(true);
        PopButtons(targetUI, _inDuration * 0.5f);

        target.DOAnchorPos(_startOrigin, _inDuration)
              .SetEase(_inEase)
              .OnComplete(() => onComplete?.Invoke());
    }

    // ── 버튼 이벤트 ──────────────────────────────────────────

    // 게임 시작 → 모드 선택 창 (옵션 창처럼 위로 빠지고 아래에서 올라온다)
    public void ClickPlayButton()
    {
        PlayButtonSFX();
        SlideOutToUp(_uiStart, () => SlideInFromDown(_uiModeSelectWindow));
    }

    // 싱글플레이: 캐릭터·닉네임은 인게임 연습방의 왼쪽 포털에서 고르므로 바로 인게임으로 간다
    // (닉네임은 이 컴퓨터에 저장해 둔 값, 처음이면 "토끼")
    public void ClickSinglePlayButton()
    {
        PlayButtonSFX();
        RememberManager.Instance.GameStart(RememberManager.Instance.Nickname);
    }

    // 멀티플레이: 아직 준비 중
    public void ClickMultiPlayButton()
    {
        PlayButtonSFX();
        if (_modeNoticeText == null) return;
        _modeNoticeText.DOKill();
        _modeNoticeText.alpha = 1f;
        _modeNoticeText.DOFade(0f, 0.6f).SetDelay(1.2f);
    }

    public void ClickModeBackButton()
    {
        PlayButtonSFX();
        SlideOutToDown(_uiModeSelectWindow, () => SlideInFromUp(_uiStart));
    }
    public void ClickOptionButton()
    {
        PlayButtonSFX();
        SlideOutToUp(_uiStart, () => SlideInFromDown(_uiOptionWindow));
    }

    public void ClickQuitButton()
    {
        PlayButtonSFX();
        RememberManager.Instance.OpenExitWindow();
    }

    public void ClickOptionOKButton()
    {
        PlayButtonSFX();
        SlideOutToDown(_uiOptionWindow, () => SlideInFromUp(_uiStart));
    }
}