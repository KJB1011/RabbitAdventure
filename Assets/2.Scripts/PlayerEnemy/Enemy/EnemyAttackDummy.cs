using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 연습방의 공격하는 허수아비 (받아치기·방패 돌진·회피 연습용).
/// 가까이 가서 F키를 누르면 공격을 켜고 끈다. 켜져 있으면 예고 뒤 가장 가까운 플레이어에게 탄을 한 발씩 쏜다.
/// 연습용이므로 맞아도 체력은 줄지 않는다 (맞는 연출과 피격 무적은 실제와 같다).
/// </summary>
public class EnemyAttackDummy : EnemyTrainingDummy
{
    [Header("공격")]
    [SerializeField] float _attackInterval = 1.6f;  // 쏜 뒤 다음 예고까지
    [SerializeField] float _warnTime = 0.5f;        // 붉어지는 예고 시간
    [SerializeField] float _bulletSpeed = 7f;
    [SerializeField] string _bulletId = "VFX/TestBullet";

    [Header("켜기·끄기")]
    [SerializeField] Key _toggleKey = Key.F;
    [SerializeField] float _interactRadius = 2.2f;
    [SerializeField] Color _onTint = new Color(1f, 0.75f, 0.75f);   // 공격이 켜져 있을 때
    [SerializeField] Color _warnTint = new Color(1f, 0.25f, 0.25f); // 쏘기 직전

    bool _attackOn;
    Coroutine _attackRoutine;
    TextMeshPro _guide; // 발밑 안내 글씨

    // 맞은 플레이어의 체력을 바로 채워 주기 위한 구독
    readonly Dictionary<PlayerController, System.Action> _healers = new();

    protected override void Awake()
    {
        base.Awake();
        if (DpsText == null) return;
        _guide = Instantiate(DpsText, DpsText.transform.parent);
        _guide.name = "GuideText";
        _guide.transform.localPosition = new Vector3(0f, -1.55f, 0f);
        _guide.horizontalAlignment = HorizontalAlignmentOptions.Center;
        _guide.fontSize = 3f;
        _guide.text = "";
    }

    protected override void Update()
    {
        base.Update();
        WatchPlayers();

        var player = IngameManager.Instance != null ? IngameManager.Instance.Player : null; // 이 화면의 플레이어
        bool near = player != null && player.IsControllable
                    && Vector2.Distance(player.transform.position, transform.position) <= _interactRadius;
        if (near && Keyboard.current != null && Keyboard.current[_toggleKey].wasPressedThisFrame) Toggle();

        string guide = near ? $"[{_toggleKey}] 공격 {(_attackOn ? "끄기" : "켜기")}"
                     : _attackOn ? "공격 중" : "공격 허수아비";
        if (_guide != null && _guide.text != guide) _guide.text = guide;
    }

    void Toggle()
    {
        SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", _attackOn ? 0.8f : 1.2f, 0.6f);
        if (_attackOn) { StopAttack(); return; }
        _attackOn = true;
        SetTint(_onTint);
        _attackRoutine = StartCoroutine(AttackRoutine());
    }

    /// <summary>공격을 멈추고 날아가던 탄도 지운다 (F키, 연습방을 떠날 때)</summary>
    public void StopAttack()
    {
        if (!_attackOn) return;
        ResetAttack();
        VFXManager.Instance.ClearAllBullets(); // 연습방에서 탄을 쏘는 것은 이 허수아비뿐
    }

    void ResetAttack()
    {
        _attackOn = false;
        if (_attackRoutine != null) StopCoroutine(_attackRoutine);
        _attackRoutine = null;
        SetTint(Color.white);
    }

    IEnumerator AttackRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(_attackInterval);

            // 창을 열어 조작할 수 없는 동안에는 쏘지 않는다
            var target = PlayerController.GetNearestAlive(transform.position);
            if (target == null || !target.IsControllable) continue;

            // 예고: 점점 붉어진다
            FaceTo(target.transform.position);
            float t = 0f;
            while (t < _warnTime)
            {
                t += Time.deltaTime;
                SetTint(Color.Lerp(_onTint, _warnTint, t / _warnTime));
                yield return null;
            }
            SetTint(_onTint);
            if (target == null) continue;

            Vector2 from = transform.position;
            Vector2 to = (Vector2)target.transform.position - from;
            Vector2 dir = to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.down;
            Vector2 muzzle = from + dir * Mathf.Min(0.8f, to.magnitude * 0.5f); // 붙어 있어도 플레이어를 지나쳐서 나오지 않게
            VFXManager.Instance.FireBullet(_bulletId, muzzle, dir * _bulletSpeed);
            SoundManager.Instance.PlaySFX("SFX/BulletFire");
        }
    }

    void SetTint(Color color)
    {
        if (CharSprite != null) CharSprite.color = color;
    }

    // OnDamaged는 체력이 깎인 직후, 쓰러짐을 판단하기 전에 오므로 여기서 채우면 연습 중에 쓰러지지 않는다
    // (캐릭터를 바꾸면 플레이어가 새로 생기므로 계속 확인한다)
    void WatchPlayers()
    {
        foreach (var p in PlayerController.All)
        {
            if (p == null || _healers.ContainsKey(p)) continue;
            var player = p;
            System.Action heal = () => player.RecoverHp(1);
            player.OnDamaged += heal;
            _healers[player] = heal;
        }
    }

    void OnDisable()
    {
        ResetAttack();
        foreach (var pair in _healers)
            if (pair.Key != null) pair.Key.OnDamaged -= pair.Value;
        _healers.Clear();
    }
}
