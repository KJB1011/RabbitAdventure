using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 상점을 이용할 수 있는 노드
/// 상점 조작시에는 이 화면의 주인인 플레이어(IngameManager.Player)의 움직임이 잠기게 된다.
/// (멀티플레이에서는 플레이어마다 자기 화면에서 상점을 쓰는 것을 전제로 한다)
/// 나가기 버튼 옆에 "보석함" 버튼을 만들어서, 보관한 보석을 언제든 꺼내 박을 수 있게 한다.
/// </summary>
public class ShopNode : NodeBase
{
    [SerializeField] private UISlidePanel _slidePanel;
    [SerializeField] private Button _leaveButton;
    [SerializeField] private Vector2 _gemBoxButtonOffset = new Vector2(-330f, 0f); // 나가기 버튼 기준 보석함 버튼 위치

    private PlayerController _player;
    private Button _gemBoxButton;
    private TMP_Text _gemBoxLabel;

    protected override void OnNodeStart()
    {
        _player = IngameManager.Instance.Player;

        // 상점 진입 시 플레이어 조작 잠금
        _player?.SetControllable(false);

        if (_slidePanel != null)
            _slidePanel.Show();

        _leaveButton.onClick.AddListener(OnLeaveClicked);

        CreateGemBoxButton();
        if (SkillGemManager.Instance != null)
        {
            SkillGemManager.Instance.OnGemsChanged -= HandleGemsChanged;
            SkillGemManager.Instance.OnGemsChanged += HandleGemsChanged;
        }
        RefreshGemBoxLabel();
    }

    // 나가기 버튼을 복제해서 옆에 보석함 버튼을 만든다 (모양을 맞추기 위해).
    // 상점 노드 여러 개가 같은 상점 화면을 쓰므로, 이미 만든 버튼이 있으면 그것을 이 노드에 다시 연결한다
    private void CreateGemBoxButton()
    {
        if (_leaveButton == null) return;
        const string ButtonName = "GemBoxButton";

        var parent = _leaveButton.transform.parent;
        var existing = parent.Find(ButtonName);
        GameObject go;
        if (existing != null) go = existing.gameObject;
        else
        {
            go = Instantiate(_leaveButton.gameObject, parent);
            go.name = ButtonName;
            ((RectTransform)go.transform).anchoredPosition = ((RectTransform)_leaveButton.transform).anchoredPosition + _gemBoxButtonOffset;
        }

        _gemBoxButton = go.GetComponent<Button>();
        _gemBoxButton.onClick = new Button.ButtonClickedEvent();
        _gemBoxButton.onClick.AddListener(OnGemBoxClicked);
        _gemBoxButton.interactable = true;
        _gemBoxLabel = go.GetComponentInChildren<TMP_Text>(true);
    }

    private void OnGemBoxClicked()
    {
        if (UIGemSocket.IsOpen || SkillGemManager.Instance == null) return;
        SkillGemManager.Instance.OpenStorage(_player, RefreshGemBoxLabel);
    }

    private void HandleGemsChanged(PlayerController player)
    {
        if (player == _player) RefreshGemBoxLabel();
    }

    private void RefreshGemBoxLabel()
    {
        if (_gemBoxLabel == null) return;
        var gems = SkillGemManager.Instance;
        int count = gems != null ? gems.GetStored(_player).Count : 0;
        int size = gems != null ? gems.StorageSize : 0;
        _gemBoxLabel.text = $"보석함 ({count}/{size})";
    }

    private void OnLeaveClicked()
    {
        _leaveButton.onClick.RemoveListener(OnLeaveClicked);
        if (_gemBoxButton != null) _gemBoxButton.interactable = false;

        // 조작 해제
        _player?.SetControllable(true);

        if (_slidePanel != null)
            _slidePanel.Hide(() => Complete());
        else
            Complete();
    }

    private void OnDisable()
    {
        _leaveButton.onClick.RemoveListener(OnLeaveClicked);
        if (SkillGemManager.Instance != null) SkillGemManager.Instance.OnGemsChanged -= HandleGemsChanged;

        // 혹시 비정상 종료 시에도 조작 잠금 해제
        _player?.SetControllable(true);
    }
}
