using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-150)]
public partial class Boss2Encounter : MonoBehaviour
{
    public enum Phase { Preparation, Entrance, Combat, Defeat, Cleared, PlayerDefeated }
    public Phase CurrentPhase { get; private set; }

    [Header("Arena")]
    [SerializeField] private PlayerMovement player;
    [SerializeField] private Boss2Combat boss;
    [SerializeField] private Camera view;
    [SerializeField] private BoxCollider2D arenaGate, warmupBoundary;
    [SerializeField, Tooltip("이 X 좌표를 지나면 보스전이 시작됩니다.")] private float entranceX = -1.5f;

    private Canvas overlay;
    private Text preparationLabel;
    private PlayerRhythmGauge rhythm;
    private Boss2EffectLines sceneEffects;
    private Vector2 landingPosition;
    private Vector3 combatCameraPosition;
    private float warmupCameraVelocity;

    private void Start()
    {
        if (player == null || boss == null || view == null || !player.TryGetComponent(out playerHealth) ||
            !player.TryGetComponent(out rhythm))
        {
            enabled = false;
            return;
        }

        landingPosition = new Vector2(boss.transform.position.x, boss.ArenaFloor);
        combatCameraPosition = view.transform.position;
        if (arenaGate != null) arenaGate.enabled = false;
        if (warmupBoundary != null)
            view.transform.position = WarmupCameraPosition();
        playerHealth.Damaged += OnPlayerDamaged;
        playerHealth.Died += OnPlayerDied;
        player.Jumped += OnJumped;
        boss.Defeated += OnBossDefeated;
        sceneEffects = boss.CreateEffects(transform);
        boss.SetEncounterVisibility(false, false);

        overlay = new GameObject("MONK-2Y Encounter HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler))
            .GetComponent<Canvas>();
        overlay.transform.SetParent(transform, false);
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 180;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = .5f;
        preparationLabel = MakeLabel("Preparation instructions", "Q  이펙터     W  연주 스킬     →  전투 구역",
            27, new Vector2(.06f, .84f), new Vector2(.94f, .91f));
        var shadow = preparationLabel.gameObject.AddComponent<Shadow>();
        shadow.effectColor = Color.black;
        shadow.effectDistance = new Vector2(2f, -3f);
    }

    private void Update()
    {
        if (CurrentPhase != Phase.Preparation || EffectorMenu.BlocksWorldInput || Time.timeScale <= 0f) return;

        if (player.transform.position.x >= entranceX && player.IsOnGround)
        {
            StartCoroutine(Enter());
            return;
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.qKey.wasPressedThisFrame) EffectorMenu.Show();
        else if (keyboard.wKey.wasPressedThisFrame) EffectorMenu.ShowSkills();
    }

    private void LateUpdate()
    {
        if (sceneEffects == null) return;
        ApplyCamera();

        if (CurrentPhase == Phase.Preparation)
        {
            if (warmupBoundary != null && Time.timeScale > 0f)
            {
                Vector3 target = WarmupCameraPosition();
                target.x = Mathf.SmoothDamp(view.transform.position.x, target.x, ref warmupCameraVelocity, .16f);
                view.transform.position = target;
            }

            float floor = boss.ArenaFloor + .06f;
            Color marker = Boss2EffectLines.Alpha(Boss2EffectLines.Spark, .78f);
            for (int i = 0; i < 4; i++)
            {
                Vector2 tip = new Vector2(entranceX + i * .29f, floor + .12f);
                sceneEffects.Streak(tip + Vector2.left * .18f - Vector2.up * .13f, tip, .058f, marker, 1);
                sceneEffects.Streak(tip + Vector2.left * .18f + Vector2.up * .13f, tip, .058f, marker, 1);
            }
        }
        else if (CurrentPhase == Phase.Entrance) DrawEntrance();

        sceneEffects.EndFrame();
    }

    private Vector3 WarmupCameraPosition()
    {
        float halfWidth = view.orthographicSize * view.aspect;
        float left = Mathf.Min(warmupBoundary.bounds.max.x + halfWidth, combatCameraPosition.x);
        return new Vector3(Mathf.Clamp(player.transform.position.x + 4f, left, combatCameraPosition.x),
            combatCameraPosition.y, combatCameraPosition.z);
    }

    private Text MakeLabel(string objectName, string content, int size, Vector2 min, Vector2 max)
    {
        RectTransform rect = MakeRect(objectName, min, max);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = boss.BossNameFont;
        label.text = content;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = Mathf.Min(16, size);
        label.resizeTextMaxSize = size;
        label.color = new Color(1f, .94f, .81f);
        label.raycastTarget = false;
        return label;
    }

    private RectTransform MakeRect(string objectName, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(overlay.transform, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        ResetDefeatEffects();
        FinishCinematic();
        RestoreControls();
        sceneEffects?.EndFrame();
        if (overlay != null) overlay.gameObject.SetActive(false);
        if (boss == null || preparationLabel == null) return;
        boss.SetHealthReveal(1f);
        if (CurrentPhase == Phase.Defeat)
        {
            boss.SetPresentationPosition(new Vector2(boss.transform.position.x, boss.ArenaFloor));
            boss.PoseDefeat(DeathFrame(DefeatFrameTimes.Length - 1));
            boss.SetEncounterVisibility(true, false);
            CurrentPhase = Phase.Cleared;
        }
        if (CurrentPhase != Phase.Entrance) return;
        boss.SetPresentationPosition(landingPosition);
        boss.PoseEntranceIdle();
        boss.SetEncounterVisibility(false, false);
        preparationLabel.gameObject.SetActive(true);
        CurrentPhase = Phase.Preparation;
    }

    private void OnEnable()
    {
        if (overlay != null && CurrentPhase != Phase.PlayerDefeated) overlay.gameObject.SetActive(true);
    }
}
