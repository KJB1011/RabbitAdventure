using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 상점을 이용할 수 있는 노드
/// 상인(ShopNPC)이 서 있고, 말을 걸면 상점이 열린다. 닫아도 몇 번이고 다시 열 수 있다.
/// 싸울 상대가 없으므로 시작하자마자 노드를 끝내서, 출구 포털이 처음부터 열려 있다.
/// 상점이 열려 있는 동안에는 이 화면의 주인인 플레이어(IngameManager.Player)의 움직임이 잠긴다.
/// (멀티플레이에서는 플레이어마다 자기 화면에서 상점을 쓰는 것을 전제로 한다)
/// 닫기 버튼 옆에 "보석함" 버튼을 만들어서, 보관한 보석을 언제든 꺼내 박을 수 있게 한다.
/// </summary>
public class ShopNode : NodeBase
{
    [SerializeField] private UISlidePanel _slidePanel;
    [SerializeField] private Button _leaveButton; // 상점 닫기
    [SerializeField] private Vector2 _gemBoxButtonOffset = new Vector2(-330f, 0f); // 닫기 버튼 기준 보석함 버튼 위치

    [Header("상인")]
    [SerializeField] private ShopNPC _npcPrefab;
    [SerializeField] private Vector2 _npcPosition = new Vector2(1f, 1.2f);

    private static ShopNode _current;
    /// <summary>지금 상점 구역에 있는지 (여기서는 보석을 부수는 대신 판다)</summary>
    public static bool IsActive => _current != null;

    private ShopNPC _npc;
    private bool _isOpen;
    private PlayerController _player;
    private Button _gemBoxButton;
    private TMP_Text _gemBoxLabel;

    protected override void OnNodeStart()
    {
        _current = this;

        if (_npcPrefab != null)
        {
            _npc = Instantiate(_npcPrefab, _npcPosition, Quaternion.identity);
            _npc.Init(OpenShop);
        }
        else Debug.LogWarning("[ShopNode] _npcPrefab이 연결되지 않아 상점을 열 수 없습니다.", this);

        Complete(); // 포털을 바로 연다
    }

    private void OpenShop()
    {
        if (_isOpen) return;
        _isOpen = true;

        _player = IngameManager.Instance.Player;
        _player?.SetControllable(false);

        SoundManager.Instance.PlaySFXPitch("SFX/Gen_TipPing", 1.1f, 0.6f);
        if (_slidePanel != null)
            _slidePanel.Show();

        _leaveButton.onClick.AddListener(CloseShop);

        CreateGemBoxButton();
        if (SkillGemManager.Instance != null)
        {
            SkillGemManager.Instance.OnGemsChanged -= HandleGemsChanged;
            SkillGemManager.Instance.OnGemsChanged += HandleGemsChanged;
        }
        RefreshGemBoxLabel();
    }

    // 닫기 버튼을 복제해서 옆에 보석함 버튼을 만든다 (모양을 맞추기 위해).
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

    private void CloseShop()
    {
        if (!_isOpen) return;
        _isOpen = false;

        _leaveButton.onClick.RemoveListener(CloseShop);
        if (_gemBoxButton != null) _gemBoxButton.interactable = false;
        if (SkillGemManager.Instance != null) SkillGemManager.Instance.OnGemsChanged -= HandleGemsChanged;

        if (_slidePanel != null) _slidePanel.Hide();
        if (_player != null) _player.SetControllable(true);
    }

    private void OnDisable()
    {
        CloseShop(); // 열린 채로 노드가 꺼져도 조작 잠금이 남지 않게
        if (_npc != null) Destroy(_npc.gameObject);
        if (_current == this) _current = null;
    }
}
