using TMPro;
using UnityEngine;

/// <summary>
/// 상점 UI 안에 배치되어 있는 플레이어 스탯 표시 패널을 담당하는 스크립트.
/// 이 화면의 주인인 플레이어(IngameManager.Player)의 스탯을 보여준다.
/// </summary>
public class UIShopPlayerStats : MonoBehaviour
{
    [SerializeField] PlayerController _player; // 비워 두면 열릴 때 IngameManager.Player로 채운다

    [Header("스탯 TMP 연결")]
    [SerializeField] TextMeshProUGUI _hpText;
    [SerializeField] TextMeshProUGUI _atkText;
    [SerializeField] TextMeshProUGUI _critRateText;
    [SerializeField] TextMeshProUGUI _rangeText;

    void OnEnable()
    {
        // 플레이어를 먼저 찾은 뒤 표시한다 (캐릭터를 바꾸면 플레이어 오브젝트가 바뀌므로 열릴 때마다 다시 찾는다)
        if (IngameManager.Instance != null && IngameManager.Instance.Player != null)
            _player = IngameManager.Instance.Player;
        Refresh();
    }

    public void Refresh()
    {
        if (_player == null) return;

        if (_hpText != null)
            _hpText.text = $"{_player.CurrentHp} / {_player.MaxHp}";

        if (_atkText != null)
            _atkText.text = $"{_player.Atk:F0}";

        if (_critRateText != null)
            _critRateText.text = $"{_player.CritRate:F1}%";

        if (_rangeText != null)
            _rangeText.text = $"{_player.RangeMultiplier:F1}";
    }
}