using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 적에게 걸린 디버프(화상·젖음·열상 등)를 관리하고, 머리 위에 아이콘 + 남은 시간을 띄운다.
/// 적 오브젝트에 처음 디버프가 걸릴 때 EnemyBase.Debuffs가 자동으로 붙인다 (프리팹 수정 필요 없음).
///
///   화상 : 지속 시간 동안 일정 간격(TickInterval)마다 피해 (다시 걸면 시간이 새로 시작, 피해는 더 센 쪽)
///   젖음 : 지속 시간 동안 받는 피해 증가 (EnemyBase.DamageTaken이 DamageTakenMultiplier를 곱한다)
///   마력 붕괴 : 젖음처럼 받는 피해 증가 (마법사 특수기 강화)
///   열상 : 화상처럼 지속 피해. 걸려 있는 동안 총잡이 기본기에 맞으면 추가 피해 (추가 피해는 RabbitGunnerSkills가 준다)
/// ExtendAll로 걸려 있는 모든 디버프의 시간을 늘릴 수 있다 (디버프 관련 효과·아티팩트용).
///
/// 디버프는 적에게 걸리는 것이라 어느 플레이어의 공격이든 함께 적용된다 (멀티플레이).
/// 아이콘 그림은 Resources/UI/Debuff_Burn, Debuff_Wet, Debuff_Decay, Debuff_Bleed.
/// </summary>
public class EnemyDebuffs : MonoBehaviour
{
    public enum Kind { Burn, Wet, Decay, Bleed }

    const float TickInterval = 0.25f;
    const float IconSize = 0.42f;      // 아이콘 한 칸 크기 (월드 단위)
    const float IconGap = 0.08f;
    const float HeadMargin = 0.35f;    // 적 그림 위쪽 끝에서 아이콘까지

    static readonly Color BurnTextColor = new Color(1f, 0.55f, 0.25f);
    public static readonly Color BleedTextColor = new Color(1f, 0.35f, 0.45f);

    class Entry
    {
        public Kind kind;
        public float until;
        public float value;        // 화상·열상: 한 틱 피해, 젖음: 받는 피해 증가 비율 (0.3 = +30%)
        public Defines.AttackType? source; // 지속 피해를 어느 공격의 피해로 집계할지 (null이면 기타)
        public float nextTick;
        public SpriteRenderer icon;
        public TextMeshPro timeText;
        public int shownSec = -1;
    }

    EnemyBase _enemy;
    readonly List<Entry> _entries = new();

    void Awake() => _enemy = GetComponent<EnemyBase>();

    /// <summary>걸린 디버프 하나당 받는 피해 증가 (사냥꾼의 눈 아티팩트가 더하고 뺀다)</summary>
    public static float BonusPerDebuff;

    /// <summary>받는 피해 배율 (젖음·마력 붕괴의 비율 + 디버프 수 × BonusPerDebuff + 1)</summary>
    public float DamageTakenMultiplier
    {
        get
        {
            float m = 1f + _entries.Count * BonusPerDebuff;
            foreach (var e in _entries)
                if (e.kind == Kind.Wet || e.kind == Kind.Decay) m += e.value;
            return m;
        }
    }

    public bool Has(Kind kind) => Find(kind) != null;

    /// <summary>걸려 있는 디버프 수 (디버프 관련 효과용)</summary>
    public int Count => _entries.Count;

    /// <summary>마력 붕괴: duration초 동안 받는 피해 +bonus</summary>
    public void ApplyDecay(float duration, float bonus) => Apply(Kind.Decay, duration, bonus);

    /// <summary>걸려 있는 모든 디버프의 남은 시간을 add초 늘린다 (남은 시간은 maxRemaining초를 넘지 않게)</summary>
    public void ExtendAll(float add, float maxRemaining)
    {
        float cap = Time.time + maxRemaining;
        foreach (var e in _entries)
            e.until = Mathf.Max(e.until, Mathf.Min(e.until + add, cap));
    }

    /// <summary>화상: duration초 동안 틱마다 tickDamage 피해</summary>
    public void ApplyBurn(float duration, int tickDamage) => Apply(Kind.Burn, duration, tickDamage);

    /// <summary>젖음: duration초 동안 받는 피해 +bonus (0.3 = +30%)</summary>
    public void ApplyWet(float duration, float bonus) => Apply(Kind.Wet, duration, bonus);

    /// <summary>열상: duration초 동안 틱마다 tickDamage 피해 (source 공격의 피해로 집계)</summary>
    public void ApplyBleed(float duration, int tickDamage, Defines.AttackType source) => Apply(Kind.Bleed, duration, tickDamage, source);

    void Apply(Kind kind, float duration, float value, Defines.AttackType? source = null)
    {
        if (_enemy == null || _enemy.IsDead) return;
        var e = Find(kind);
        if (e == null)
        {
            e = new Entry { kind = kind, nextTick = Time.time + TickInterval };
            CreateIcon(e);
            _entries.Add(e);
            LayoutIcons();
        }
        e.until = Time.time + duration;     // 다시 걸면 시간이 새로 시작
        e.value = Mathf.Max(e.value, value); // 세기는 더 센 쪽
        e.source = source;
    }

    Entry Find(Kind kind)
    {
        foreach (var e in _entries) if (e.kind == kind) return e;
        return null;
    }

    void Update()
    {
        if (_entries.Count == 0) return;
        if (_enemy == null || _enemy.IsDead) { ClearAll(); return; }

        bool removed = false;
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            var e = _entries[i];

            // 화상·열상 틱 (지속 시간이 끝나는 프레임까지 밀린 틱은 모두 처리)
            if (e.kind == Kind.Burn || e.kind == Kind.Bleed)
            {
                while (Time.time >= e.nextTick && e.nextTick <= e.until)
                {
                    e.nextTick += TickInterval;
                    int dmg = Mathf.Max(1, Mathf.RoundToInt(e.value));
                    _enemy.DamageTaken(dmg, e.source);
                    if (DamageTextManager.Instance != null)
                        DamageTextManager.Instance.ShowColored(dmg, e.kind == Kind.Bleed ? BleedTextColor : BurnTextColor, 0.7f, transform.position);
                    if (_enemy.IsDead) { ClearAll(); return; }
                }
            }

            float left = e.until - Time.time;
            if (left <= 0f)
            {
                DestroyIcon(e);
                _entries.RemoveAt(i);
                removed = true;
                continue;
            }

            // 남은 시간 (초, 올림) — 바뀔 때만 글씨를 다시 만든다
            int sec = Mathf.CeilToInt(left);
            if (sec != e.shownSec && e.timeText != null)
            {
                e.shownSec = sec;
                e.timeText.SetText("{0}", sec);
            }
        }
        if (removed) LayoutIcons();
    }

    void LateUpdate()
    {
        if (_entries.Count > 0) LayoutIcons(); // 적이 움직이거나 커져도 머리 위에 붙어 있게
    }

    /// <summary>모든 디버프를 지우고 아이콘을 없앤다 (죽었을 때 등)</summary>
    public void ClearAll()
    {
        foreach (var e in _entries) DestroyIcon(e);
        _entries.Clear();
    }

    void OnDisable() => ClearAll();

    // ── 머리 위 아이콘 ───────────────────────────────────────

    void CreateIcon(Entry e)
    {
        var sprite = Resources.Load<Sprite>(e.kind switch
        {
            Kind.Burn => "UI/Debuff_Burn",
            Kind.Wet => "UI/Debuff_Wet",
            Kind.Bleed => "UI/Debuff_Bleed",
            _ => "UI/Debuff_Decay",
        });
        var go = new GameObject($"Debuff_{e.kind}");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        var body = _enemy != null ? _enemy.CharSprite : null;
        if (body != null) sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = 30;
        if (sprite != null) go.transform.localScale = Vector3.one * (IconSize / Mathf.Max(0.01f, sprite.bounds.size.x));
        e.icon = sr;

        // 남은 시간 숫자 (아이콘 오른쪽 아래)
        var textGo = new GameObject("Time");
        textGo.transform.SetParent(go.transform, false);
        var tmp = textGo.AddComponent<TextMeshPro>();
        tmp.fontSize = 2.2f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = Color.white;
        tmp.outlineWidth = 0.25f;
        tmp.outlineColor = new Color32(20, 16, 30, 255);
        tmp.sortingLayerID = sr.sortingLayerID;
        tmp.sortingOrder = 31;
        tmp.rectTransform.sizeDelta = new Vector2(1f, 0.5f);
        e.timeText = tmp;
        // 아이콘 크기와 상관없이 글씨 크기가 같게 (부모 크기의 역수)
        float inv = 1f / Mathf.Max(0.0001f, go.transform.localScale.x);
        textGo.transform.localScale = Vector3.one * inv;
        textGo.transform.localPosition = new Vector3(0.22f * inv, -0.2f * inv, 0f);
    }

    void DestroyIcon(Entry e)
    {
        if (e.icon != null) Destroy(e.icon.gameObject);
        e.icon = null;
        e.timeText = null;
    }

    // 아이콘들을 적 머리 위에 가로로 나란히
    void LayoutIcons()
    {
        if (_entries.Count == 0) return;
        Vector3 basePos = transform.position;
        float top = basePos.y + 1f;
        var body = _enemy != null ? _enemy.CharSprite : null;
        if (body != null)
        {
            top = body.bounds.max.y;
            basePos.x = body.bounds.center.x;
        }

        float width = _entries.Count * IconSize + (_entries.Count - 1) * IconGap;
        float x = basePos.x - width * 0.5f + IconSize * 0.5f;
        foreach (var e in _entries)
        {
            if (e.icon != null) e.icon.transform.position = new Vector3(x, top + HeadMargin, 0f);
            x += IconSize + IconGap;
        }
    }
}
