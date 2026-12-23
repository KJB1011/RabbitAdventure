using System;
using System.Collections;
using UnityEngine;
using static Defines;

/// <summary>
/// 캐릭터마다 다른 스킬(기본기·특수기·필살기)과 숙련도 강화의 공통 틀.
/// 플레이어 프리팹에 PlayerController와 함께 붙이고, 캐릭터별로 이 클래스를 상속해서 만든다.
///   - RabbitSwordSkills  : 토끼 검사
///   - RabbitGunnerSkills : 토끼 총잡이
///   - RabbitMageSkills   : 토끼 마법사 (마나로 스킬을 쓴다)
/// 캐릭터마다 스킬과 강화 동작을 한 클래스에 둔다 (필드는 "X" / "X 강화: 이름" 헤더, 코드는 같은 이름의 구역).
///
/// PlayerController가 맡는 것 : 이동, HP, 쿨타임, 입력, 회피기(구르기)의 공통 동작, 무적, 쓰러짐
/// 이 클래스가 맡는 것        : 기본기·특수기·필살기를 "어떻게" 쓰는지 + 회피기·피격·적중 때 캐릭터별로 덧붙는 효과
///
/// PlayerController는 특정 캐릭터의 클래스를 모르고, 아래 훅(virtual 멤버)만 부른다.
/// 기본값은 "아무 효과 없음"이므로, 캐릭터는 필요한 것만 재정의하면 된다.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public abstract class CharacterSkills : MonoBehaviour
{
    protected PlayerController Player { get; private set; }

    protected virtual void Awake() => Player = GetComponent<PlayerController>();

    /// <summary>플레이어가 생성되고 이름 등을 설정할 때 (PlayerController.SetInitChar)</summary>
    public virtual void OnInit() { }

    /// <summary>
    /// 공격 중에도 조준(공격 방향)이 커서를 계속 따라갈지.
    /// 검사는 휘두르는 도중 방향이 바뀌면 안 되므로 false, 총잡이는 모으기·속사 중에도 총이 커서를 따라가야 하므로 true
    /// </summary>
    public virtual bool KeepAimingWhileAttacking => false;

    /// <summary>
    /// 칼끝 일격(아티팩트)을 이 캐릭터만의 방식으로 판정할지.
    /// null이면 기본 방식(공격 범위 바깥쪽으로 맞혔는지), true/false면 그 결과를 쓴다.
    /// 총잡이: 지금 맞히는 탄이 "정밀 사격"(커서가 적 피격 원 가운데)인지
    /// </summary>
    public virtual bool? IsTipHit => null;

    // ── 기본기 ──
    /// <summary>지금 기본기를 쓸 수 있는지 (총잡이: 총알이 있고 재장전 중이 아닐 때)</summary>
    public virtual bool CanUseBasic => true;
    /// <summary>기본기 쿨타임 배율 (총잡이 쌍권총: 0.5)</summary>
    public virtual float BasicCooldownScale => 1f;
    /// <summary>기본기 실행. 공격이 끝나면 onDone을 불러야 한다 (공격 중 상태 해제)</summary>
    public abstract void StartBasic(Action onDone);

    /// <summary>공격을 시작할 때 "다음 공격 강화"를 소모하고 배율을 돌려준다 (검사 도약의 일격: 1.3, 없으면 1)</summary>
    public virtual float ConsumeAttackEmpower() => 1f;

    // ── 특수기 ──
    public virtual bool CanUseSuper => true;
    /// <summary>특수기 동작 (공격 중 상태 설정·해제까지 이 코루틴이 맡는다)</summary>
    public abstract IEnumerator SuperRoutine();

    // ── 필살기 ──
    /// <summary>필살기 동작 (공격 중 상태 설정·해제까지 이 코루틴이 맡는다)</summary>
    public abstract IEnumerator SpecialRoutine();

    /// <summary>true면 필살기가 쿨타임 대신 게이지로 충전된다 (검사 투지 충전)</summary>
    public virtual bool UsesSpecialGauge => false;
    /// <summary>게이지가 덜 찬 비율 (스킬 아이콘을 가리는 양, 0 = 가득)</summary>
    public virtual float SpecialGaugeShadow => 0f;
    /// <summary>가득 차기까지 남은 양 (UI에 숫자로 표시)</summary>
    public virtual float SpecialGaugeLeft => 0f;
    /// <summary>게이지가 가득이면 비우고 true</summary>
    public virtual bool TryUseSpecialGauge() => true;

    // ── 회피기 (공통 동작 + 캐릭터별 추가 효과) ──
    /// <summary>지금 회피기를 쓸 수 있는지 (충전·쿨타임과 별개로. 마법사: 마나가 충분할 때)</summary>
    public virtual bool CanUseDash => true;
    /// <summary>회피기 거리 배율 (검사 질풍베기·방패 돌진)</summary>
    public virtual float DashDistanceRate => 1f;
    /// <summary>회피기 시간 배율 (작을수록 빠름)</summary>
    public virtual float DashDurationRate => 1f;
    /// <summary>true면 공통 회피기 대신 DashOverrideRoutine을 쓴다 (예: 순간이동)</summary>
    public virtual bool OverridesDash => false;
    /// <summary>공통 회피기를 대신하는 동작 (OverridesDash가 true일 때만 불린다)</summary>
    public virtual IEnumerator DashOverrideRoutine() { yield break; }
    /// <summary>true면 회피기가 커서 반대쪽으로 최대 거리만큼 (총잡이 백스텝 산탄)</summary>
    public virtual bool DashAwayFromCursor => false;
    /// <summary>회피기로 박차고 나가는 자리의 이펙트 (null이면 없음)</summary>
    public virtual string DashStartVfx => "DashDustVFX";
    /// <summary>회피기가 출발하는 순간 (총잡이: 산탄 발사, 탄피 폭탄 설치 / 검사: 질풍베기 준비)</summary>
    public virtual void OnDashStarted(Vector2 startPos) { }
    /// <summary>회피기 방향이 정해진 순간 (검사 방패 돌진: 방패를 그 방향 앞에 든다)</summary>
    public virtual void OnDashAim(Vector2 dir) { }
    /// <summary>회피기로 움직이는 매 프레임 (검사 질풍베기: 지나가는 자리의 적을 벤다)</summary>
    public virtual void OnDashMoving() { }
    /// <summary>회피기가 끝난 순간 (총잡이: 재장전 / 검사: 도약의 일격 준비)</summary>
    public virtual void OnDashFinished() { }

    // ── 피격 · 적중 ──
    /// <summary>맞기 직전에 불린다. true면 피해 대신 막은 것으로 처리 (검사 받아치기)</summary>
    public virtual bool TryBlockHit() => false;
    /// <summary>이 플레이어의 공격이 적에게 맞을 때마다 (검사 투지 충전 게이지)</summary>
    public virtual void OnEnemyHit() { }

    // ── 숙련도 강화 ──
    /// <summary>
    /// 이 캐릭터의 강화를 켠다. 처리했으면 true (false면 PlayerController가 경고를 남긴다).
    /// 어떤 캐릭터가 어떤 강화를 고를 수 있는지는 SkillGemManager의 트랙(characterId)에서 정한다.
    /// </summary>
    public virtual bool ApplyUpgrade(SkillUpgradeType type) => false;

    /// <summary>켰던 강화를 끈다 (숙련도로 다른 강화로 바꿀 때). 처리했으면 true</summary>
    public virtual bool RemoveUpgrade(SkillUpgradeType type) => false;

    // ── 상태 정리 ──
    /// <summary>노드 이동 시작 (진행 중인 스킬 정리)</summary>
    public virtual void OnNodeMove() { }
    /// <summary>노드 재시작·부활 (게임오버 후)</summary>
    public virtual void OnResetState() { }
}
