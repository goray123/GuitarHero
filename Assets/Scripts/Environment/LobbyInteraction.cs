using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider2D))]
public class LobbyInteraction : MonoBehaviour
{
    [SerializeField] private string interactionName;
    [Tooltip("비워 두면 클릭 로그만 출력")]
    [SerializeField] private string sceneToLoad;
    [Tooltip("플레이어가 구역 안에서 위 방향키로 상호작용")]
    [SerializeField] private bool allowUpArrow;
    [SerializeField] private bool opensEffectorMenu;
    [SerializeField] private bool opensSkillMenu;
    [SerializeField] private bool opensBossMenu;
    [SerializeField] private bool allowEKey;
    [Tooltip("상호작용 구역 바깥에서도 E키를 사용할 수 있는 거리")]
    [SerializeField, Min(0f)] private float interactionPadding = 0.35f;
    [SerializeField] private Vector2 keyPromptOffset = new Vector2(-1.03f, 0.9f);
    [SerializeField] private TextAsset dialogue;

    private BoxCollider2D clickArea;
    private PlayerMovement player;
    private bool transitioning;
    private GameObject keyPrompt;
    private RectTransform dialoguePrompt;
    private bool HasKeyboardInteraction => opensEffectorMenu || opensSkillMenu || opensBossMenu || allowEKey || dialogue != null;
    public bool IsPlayerNearby => player != null && clickArea != null &&
        clickArea.bounds.SqrDistance(player.transform.position) <= interactionPadding * interactionPadding;

    private void Awake()
    {
        clickArea = GetComponent<BoxCollider2D>();
        player = FindFirstObjectByType<PlayerMovement>();
        if (opensEffectorMenu || opensSkillMenu || opensBossMenu || allowEKey)
            keyPrompt = LobbyKeyPrompt.Create(transform, keyPromptOffset);
        if (dialogue != null)
            dialoguePrompt = NpcDialogue.CreatePrompt(transform, keyPromptOffset + new Vector2(0.79f, 0f));
    }

    private void Update()
    {
        bool blocked = EffectorMenu.BlocksWorldInput;
        bool nearby = HasKeyboardInteraction && IsPlayerNearby && !blocked && IsNearestInteraction();
        if (keyPrompt != null) keyPrompt.SetActive(nearby);
        if (dialoguePrompt != null) dialoguePrompt.gameObject.SetActive(nearby);
        if (blocked) return;
        var keyboard = Keyboard.current;
        if (nearby && dialogue != null && keyboard != null && keyboard.fKey.wasPressedThisFrame)
        {
            OpenDialogue();
            return;
        }
        if (nearby && keyPrompt != null && keyboard != null && keyboard.eKey.wasPressedThisFrame)
        {
            Interact();
            if (keyPrompt != null) keyPrompt.SetActive(false);
            return;
        }
        if (allowUpArrow && Keyboard.current != null && Keyboard.current.upArrowKey.wasPressedThisFrame &&
            player != null && clickArea.OverlapPoint(player.transform.position))
        {
            Interact();
            return;
        }

        Pointer pointer = Pointer.current;
        if (pointer == null || !pointer.press.wasPressedThisFrame) return;
        Camera viewCamera = Camera.main;
        if (viewCamera == null || !viewCamera.pixelRect.Contains(pointer.position.ReadValue())) return;
        if (nearby && dialoguePrompt != null &&
            RectTransformUtility.RectangleContainsScreenPoint(dialoguePrompt, pointer.position.ReadValue(), viewCamera))
        {
            OpenDialogue();
            return;
        }
        Vector2 point = viewCamera.ScreenToWorldPoint(pointer.position.ReadValue());
        if (clickArea.OverlapPoint(point)) Interact();
    }

    private void OnDisable()
    {
        if (keyPrompt != null) keyPrompt.SetActive(false);
        if (dialoguePrompt != null) dialoguePrompt.gameObject.SetActive(false);
    }

    private void OpenDialogue()
    {
        if (!NpcDialogue.TryOpen(dialogue, player)) return;
        dialoguePrompt.gameObject.SetActive(false);
        if (keyPrompt != null) keyPrompt.SetActive(false);
    }

    private bool IsNearestInteraction()
    {
        float distance = Mathf.Abs(player.transform.position.x - transform.position.x);
        foreach (var other in FindObjectsByType<LobbyInteraction>(FindObjectsSortMode.InstanceID))
        {
            if (other == this || !other.isActiveAndEnabled || !other.HasKeyboardInteraction || !other.IsPlayerNearby) continue;
            float otherDistance = Mathf.Abs(player.transform.position.x - other.transform.position.x);
            if (otherDistance < distance || (Mathf.Approximately(otherDistance, distance) && other.GetInstanceID() < GetInstanceID())) return false;
        }
        return true;
    }

    public void Interact()
    {
        if (transitioning || EffectorMenu.BlocksWorldInput) return;
        if (opensBossMenu) { EffectorMenu.ShowBosses(); return; }
        if (opensSkillMenu) { EffectorMenu.ShowSkills(); return; }
        if (opensEffectorMenu) { EffectorMenu.Show(); return; }
        Debug.Log($"[로비] {interactionName} 상호작용", this);
        if (string.IsNullOrEmpty(sceneToLoad)) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneToLoad))
        {
            Debug.LogError($"[로비] 빌드 씬 목록에서 {sceneToLoad} 씬을 찾을 수 없습니다.", this);
            return;
        }

        transitioning = true;
        SceneManager.LoadScene(sceneToLoad, LoadSceneMode.Single);
    }
}
