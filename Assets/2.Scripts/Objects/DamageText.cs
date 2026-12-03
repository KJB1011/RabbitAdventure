using TMPro;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// 데미지 숫자 하나의 연출을 담당합니다.
///
/// 타격감 연출 (2026.12.03):
///   1) 0에서 크게 "팡" 튀어나왔다가(오버슈트) 제 크기로 자리 잡는다
///   2) 처음 한순간 하얗게 번쩍인 뒤 원래 색으로
///   3) 맞은 자리에서 옆으로 살짝 튀어 오르는 포물선 → 마지막에 작아지며 사라진다
///   4) 치명타·필살기는 더 크게 튀고, 기울어진 채 덜덜 떨린다
///   5) 데미지가 클수록(자릿수가 많을수록) 글자가 조금씩 커진다
/// 여러 숫자가 한 자리에 겹치지 않도록 좌우로 조금씩 흩어진다.
/// </summary>
public class DamageText : MonoBehaviour
{
    [Header("일반 타격")]
    [SerializeField] float _normalSize = 3f;
    [SerializeField] Color _normalColor = Color.white;

    [Header("치명타")]
    [SerializeField] float _critSize = 4.5f;
    [SerializeField] Color _critColor = new Color(1f, 0.8f, 0f); // 노란색

    [Header("연출")]
    [SerializeField] float _floatHeight = 1.5f;   // 위로 떠오르는 거리 (포물선의 높이)
    [SerializeField] float _floatDuration = 0.6f; // 떠오르는 시간
    [SerializeField] float _fadeDuration = 0.4f;  // 사라지는 시간
    [SerializeField] float _fadeDelay = 0.3f;     // 사라지기 시작까지 대기

    [Header("타격감")]
    [SerializeField] float _popScale = 1.6f;        // 처음 튀어나올 때 크기 (일반)
    [SerializeField] float _critPopScale = 2.1f;    // 처음 튀어나올 때 크기 (치명타·필살기)
    [SerializeField] float _popTime = 0.07f;        // 튀어나오는 시간
    [SerializeField] float _settleTime = 0.15f;     // 제 크기로 돌아오는 시간
    [SerializeField] float _flashTime = 0.06f;      // 하얗게 번쩍이는 시간
    [SerializeField] float _sideSpread = 0.35f;     // 시작 위치 좌우 흩어짐
    [SerializeField] float _sideDrift = 0.5f;       // 포물선으로 옆으로 밀려나는 거리
    [SerializeField] float _critTilt = 10f;         // 치명타 기울기 (도)
    [SerializeField] float _digitGrow = 0.08f;      // 두 자리를 넘는 한 자리마다 커지는 비율

    TextMeshPro _text;
    System.Action<DamageText> _releaseCallback;
    Sequence _sequence;

    void Awake()
    {
        _text = GetComponent<TextMeshPro>();
    }

    public void Play(int damage, bool isCrit, Vector3 worldPos, System.Action<DamageText> releaseCallback)
    {
        // 큰 숫자일수록 조금 더 크게
        int digits = Mathf.Max(1, Mathf.FloorToInt(Mathf.Log10(Mathf.Max(1, damage))) + 1);
        float grow = 1f + Mathf.Clamp((digits - 2) * _digitGrow, 0f, 0.3f);

        float size = (isCrit ? _critSize : _normalSize) * grow;
        Color color = isCrit ? _critColor : _normalColor;
        Animate(isCrit ? $"{damage}!" : $"{damage}", color, size, isCrit, worldPos, releaseCallback);
    }

    /// <summary>문자열로 표시 (필살기 피해 등 강조용 → 치명타처럼 크게 튄다)</summary>
    public void Play(string content, Color color, float fontSize, Vector3 worldPos,
                     System.Action<DamageText> releaseCallback)
    {
        Animate(content, color, fontSize, true, worldPos, releaseCallback);
    }

    /// <summary>작고 약하게 표시 (화상 틱, 젖음 추가 피해 등 부가 피해)</summary>
    public void PlaySmall(string content, Color color, float sizeScale, Vector3 worldPos,
                          System.Action<DamageText> releaseCallback)
    {
        Animate(content, color, _normalSize * sizeScale, false, worldPos, releaseCallback);
    }

    void Animate(string content, Color color, float fontSize, bool strong, Vector3 worldPos,
                 System.Action<DamageText> releaseCallback)
    {
        _releaseCallback = releaseCallback;
        _sequence?.Kill();
        transform.DOKill();

        // 시작: 맞은 자리 위, 좌우로 조금 흩어진 곳에서 크기 0
        float side = Random.Range(-1f, 1f);
        Vector3 start = worldPos + new Vector3(side * _sideSpread, 0.5f, 0f);
        transform.position = start;
        transform.localScale = Vector3.zero;
        transform.rotation = strong ? Quaternion.Euler(0f, 0f, Random.Range(-_critTilt, _critTilt)) : Quaternion.identity;

        _text.text = content;
        _text.fontSize = fontSize;
        color.a = 1f;
        _text.color = Color.white; // 처음엔 하얗게 번쩍

        float pop = strong ? _critPopScale : _popScale;
        float total = Mathf.Max(_floatDuration, _fadeDelay + _fadeDuration);

        _sequence = DOTween.Sequence();

        // 1) 팡! 튀어나왔다가 제 크기로
        _sequence.Append(transform.DOScale(pop, _popTime).SetEase(Ease.OutQuad));
        _sequence.Append(transform.DOScale(1f, _settleTime).SetEase(Ease.OutBack));

        // 2) 하얀 번쩍임 → 원래 색
        _sequence.Insert(_flashTime, _text.DOColor(color, 0.08f));

        // 3) 옆으로 튀어 오르는 포물선 (끝은 시작보다 조금 위)
        Vector3 end = start + new Vector3((side >= 0f ? 1f : -1f) * _sideDrift, _floatHeight * 0.45f, 0f);
        _sequence.Insert(0f, transform.DOJump(end, _floatHeight * 0.7f, 1, total).SetEase(Ease.OutQuad));

        // 4) 강한 타격은 덜덜 떨림
        if (strong)
            _sequence.Insert(_popTime, transform.DOShakeRotation(0.25f, new Vector3(0f, 0f, 14f), 18, 90f, true));

        // 5) 마지막에 작아지며 사라짐
        _sequence.Insert(_fadeDelay, _text.DOFade(0f, _fadeDuration).SetEase(Ease.InQuad));
        _sequence.Insert(_fadeDelay, transform.DOScale(0.6f, _fadeDuration).SetEase(Ease.InQuad));

        _sequence.OnComplete(() => _releaseCallback?.Invoke(this));
    }

    // 풀로 반납될 때 정리
    public void ReturnCleanup()
    {
        _sequence?.Kill();
        transform.DOKill();
        transform.localScale = Vector3.one;
        transform.rotation = Quaternion.identity;
        gameObject.SetActive(false);
    }
}
