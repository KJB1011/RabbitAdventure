/// <summary>
/// 여러 스크립트가 같이 쓰는 enum 모음. 쓰는 쪽에서 "using static Defines;"로 불러온다.
/// </summary>
public class Defines
{
    public enum SKILL
    {
        MAIN = 0, SUB, SUPER, SPECIAL
    }

    // 스킬에 박는 보석. 같은 보석 3개를 박으면 그 보석에 정해진 강화가 붙는다 (SkillGemManager)
    public enum GemType
    {
        None = 0,
        Ruby,      // 피해 증가
        Sapphire,  // 쿨타임·마나 감소 (기본기는 공격 속도)
        Emerald,   // 범위 증가
        Diamond,   // 치명타 확률·치명타 피해 증가
    }

    // 공격 종류 → 스킬
    public static SKILL ToSkill(AttackType type) => type switch
    {
        AttackType.Dash => SKILL.SUB,
        AttackType.Super => SKILL.SUPER,
        AttackType.Special => SKILL.SPECIAL,
        _ => SKILL.MAIN,
    };

    // 플레이어 공격 종류 (아티팩트 발동 조건 구분용)
    public enum AttackType
    {
        Basic,   // 좌클릭 기본 공격
        Dash,
        Super,   // Q 스킬
        Special,
    }

    public enum ITEM
    {
        GOLD = 0,
        HP,
        ATKUP,
        RANGEUP,
        CRITRATEUP,
        GEM,        // 스킬 보석 (종류는 ItemPickup.SetGem으로 따로 정한다)
    }

    // 토끼 검사 기본기 모양 (PlayerAttack이 그리고, 숙련도 강화가 바꾼다)
    public enum BasicStyle
    {
        Normal,
        Thrust,       // 찌르기
        TripleSlash,  // 3연타
        Crescent,     // 초승달 베기
        SwordWave,    // 검기 베기
    }

    /// <summary>
    /// 스킬 숙련도 강화 종류. 강화 데이터(SkillUpgradeSO)에 숫자로 저장되므로,
    /// 숫자를 바꾸면 강화 데이터 에셋(3.Datas/SO/SkillUpgrades)의 type 값도 같이 바꿔야 한다.
    /// 캐릭터 → 스킬(기본기·회피기·특수기·필살기) 순서, 스킬마다 4개씩.
    /// </summary>
    public enum SkillUpgradeType
    {
        None = 0,

        // ══ 토끼 검사 (RabbitSwordSkills에서 처리) ══
        // ── 기본기 ──
        MainThrust = 1,           // 찌르기: 좁고 긴 찌르기, 공격 속도 증가
        MainTripleSlash = 2,      // 3연타: 스슥-삭!
        MainCrescent = 3,         // 초승달 베기: 크게 한 번
        MainSwordWave = 4,        // 검기 베기: 앞으로 날아가는 검기 (원거리)
        // ── 회피기 ──
        DashGale = 5,             // 질풍베기: 빠르게 돌진하며 지나간 자리의 적에게 피해
        DashDoubleCharge = 6,     // 연속 도약: 회피기 2회 충전
        DashEmpower = 7,          // 도약의 일격: 회피기 후 다음 공격 강화
        DashShield = 8,           // 방패 돌진: 짧고 빠르게 돌진하며 앞쪽 적 탄환을 반사 (최대 5개, 각 20%)
        // ── 특수기 ──
        SuperCharge = 9,          // 모아베기: 누르는 동안 3단계 차징
        SuperSpin = 10,           // 회전베기: 주변 3회 베기 + 탄환 제거
        SuperParry = 11,          // 받아치기: 자세 중 맞으면 반격 (성공 시 쿨타임 감소)
        SuperSwordPlant = 12,     // 검 꽂기: 설치형 지속 피해
        // ── 필살기 ──
        SpecialMultiSlash = 13,   // 연속 일섬: 적을 멈추고 자세를 잡은 뒤 화면을 가르며 연속 베기
        SpecialFlashDash = 14,    // 섬광 질주
        SpecialSkySplit = 15,     // 하늘 가르기
        SpecialSpiritBlade = 16,  // 영검 해방

        // ══ 토끼 총잡이 (RabbitGunnerSkills에서 처리) ══
        // ── 기본기 ──
        GunExtendedMag = 17,      // 확장 탄창: 6발 → 10발, 재장전 2초 → 2.5초
        GunCritRefund = 18,       // 탄 회수: 치명타 확률 +10%, 치명타가 터지면 총알 1발 회수
        GunHomingShot = 19,       // 유도탄: 커서에 가장 가까운 적을 쫓는 빠른 유도탄
        GunChargeShot = 20,       // 차지샷: 누르고 있다가 놓으면 3발을 쓰는 관통 500% 저격탄
        // ── 회피기 ──
        GunIncendiary = 21,       // 특수탄 장전: 구르기로 장전하면 맨 위 3발이 소이탄 (화상)
        GunBackstep = 22,         // 백스텝 산탄: 커서 반대쪽으로 구르며 커서 쪽으로 산탄 5발
        GunCasingBomb = 23,       // 탄피 폭탄: 구른 자리에 1초 뒤 터지는 폭탄
        GunQuickDraw = 24,        // 퀵 드로우: 구르기 후 3초 안의 첫 발은 확정 치명타 + 관통
        // ── 특수기 ──
        GunOverdrive = 25,        // 오버드라이브: 속사의 처음 1초는 총알을 쓰지 않음 (그 뒤는 원래 속사)
        GunDumpShot = 26,         // 탄창 비우기 일격: 1초 조준 후 남은 탄 × 120% 관통 저격
        GunTurret = 27,           // 포탑: 플레이어 발밑에 설치, 가까운 적에게 유도탄
        GunGrenade = 28,          // 수류탄: 커서 위치로 던져 1초 뒤 500% 폭발
        // ── 필살기 ──
        GunFinale = 29,           // 마무리 일제사격: 쌍권총이 끝나면 즉시 재장전 + 그 탄을 모두 연사
        GunSniper = 30,           // 저격: 화면이 어두워지고 이동 불가, 3초 안에 커서 위치로 아주 강한 한 발
        GunGatling = 31,          // 당근 개틀링: 총알 무제한, 꾹 눌러 예열 후 연사 (특수기 사용 불가)
        GunAirstrike = 32,        // 당근 폭격: 커서 위치에 3초 동안 포탄이 쏟아짐

        // ══ 토끼 마법사 (RabbitMageSkills에서 처리) ══
        // ── 기본기 ──
        MageManaDrain = 33,       // 마나 흡수
        MageEnergyBolt = 34,      // 에너지 볼트
        MageCombo = 35,           // 연속 적중
        MageSeeker = 36,          // 추적 마법
        // ── 회피기 ──
        MageArcaneHaste = 37,     // 비전 가속
        MageTeleportMastery = 38, // 텔레포트 마스터리
        MageWisp = 39,            // 위습 소환 (텔레포트 대신)
        MageMoodSwing = 40,       // 기분 전환
        // ── 특수기 ──
        MageOrbExplode = 41,      // 폭발 마력탄
        MageOrbSplit = 42,        // 분열 마력탄
        MageOrbOrbit = 43,        // 궤도 마력탄
        MageOrbDecay = 44,        // 마력 붕괴
        // ── 필살기 ──
        MageStarRain = 45,        // 별의 비
        MageArchmage = 46,        // 대마도사 각성
        MageChargeCannon = 47,    // 차지 캐논
        MageJudgement = 48,       // 천벌의 빛

        // ══ 보관 (지금은 어느 캐릭터 목록에도 없음) ══
        DashBlink = 100,          // 순간이동: 즉시 이동 + 도착 지점 주변 탄환 제거 (나중에 마법사 토끼용)
    }
}
