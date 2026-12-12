using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class BossClearMenu : MonoBehaviour
{
    [SerializeField] private TMP_Text headingLabel, timeLabel;
    [SerializeField] private Button lobbyButton, retryButton;
    [SerializeField] private Image backdrop;
    [SerializeField] private GameObject clearPanel;
    private readonly List<Behaviour> suspended = new List<Behaviour>();
    private bool paused, leaving, inputReady, defeat;
    private float previousScale;
    private int openedFrame;
    private bool waitForRelease;
    private string retryScene;
    private GameObject ownedEvents;

    public static string FormatTime(double seconds)
    {
        long ticks = (long)(System.Math.Max(0, seconds) * 100);
        return $"{ticks / 6000:00}:{ticks / 100 % 60:00}:{ticks % 100:00}";
    }

    public static void Show(double seconds, BossStars stars)
    {
        if (FindFirstObjectByType<BossClearMenu>() != null) return;
        var menu = Instantiate(Resources.Load<BossClearMenu>("UI/BossClearMenu"));
        menu.timeLabel.text = FormatTime(seconds);
        for (int i = 0; i < BossProgress.StarCount; i++)
        {
            var icon = BossStarIcon.Create("RunStar" + i, menu.timeLabel.transform.parent,
                new Vector2(.5f, .5f), new Vector2((i - 1) * 36f, -44f), 28f);
            icon.SetEarned(BossProgress.HasStar(stars, i));
        }
        menu.Open(FindFirstObjectByType<PlayerMovement>());
        menu.EnableInput(menu.lobbyButton);
    }

    public static void ShowDefeat(PlayerHealth player, int? bossHealthPercent)
    {
        if (FindFirstObjectByType<BossClearMenu>() != null) return;
        var menu = Instantiate(Resources.Load<BossClearMenu>("UI/BossClearMenu"));
        menu.defeat = true;
        menu.Open(player.GetComponent<PlayerMovement>());
        menu.retryScene = player.gameObject.scene.path;
        EventSystem.current.SetSelectedGameObject(null);
        menu.gameObject.AddComponent<PlayerDeathPresentation>().Play(player, bossHealthPercent,
            menu.backdrop, menu.clearPanel, menu.headingLabel, menu.timeLabel, menu.retryButton, menu.lobbyButton);
    }

    private void Open(PlayerMovement player)
    {
        retryScene = SceneManager.GetActiveScene().path;
        if (EventSystem.current == null)
            ownedEvents = new GameObject("Result EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        if (player != null)
        {
            Suspend(player.GetComponent<PlayerHitStop>());
            Suspend(player.GetComponent<PlayerAttack>());
            Suspend(player.GetComponent<PlayerChordStrike>());
            Suspend(player.GetComponent<PlayerGuitarSpin>());
            Suspend(player.GetComponent<PlayerRockAndRoll>());
            if (!defeat) Suspend(player.GetComponent<PlayerHealth>());
            Suspend(player);
        }
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        paused = true;
        lobbyButton.onClick.AddListener(ReturnToLobby);
        retryButton.onClick.AddListener(Retry);
    }

    internal void EnableRetryInput() => EnableInput(retryButton);

    private void EnableInput(Button selected)
    {
        inputReady = true;
        openedFrame = Time.frameCount;
        waitForRelease = Keyboard.current != null && Keyboard.current.eKey.isPressed;
        EventSystem.current.SetSelectedGameObject(selected.gameObject);
    }

    private void Suspend(Behaviour component)
    {
        if (component == null || !component.enabled) return;
        suspended.Add(component);
        component.enabled = false;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (!inputReady || keyboard == null || leaving || Time.frameCount == openedFrame) return;
        if (defeat)
        {
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame)
                EventSystem.current.SetSelectedGameObject(retryButton.gameObject);
            else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
                EventSystem.current.SetSelectedGameObject(lobbyButton.gameObject);
        }
        else if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame ||
            keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame)
        {
            bool onLobby = EventSystem.current.currentSelectedGameObject == lobbyButton.gameObject;
            EventSystem.current.SetSelectedGameObject((onLobby ? retryButton : lobbyButton).gameObject);
        }
        if (waitForRelease) { waitForRelease = keyboard.eKey.isPressed; return; }
        if (keyboard.eKey.wasPressedThisFrame)
        {
            if (EventSystem.current.currentSelectedGameObject == retryButton.gameObject) Retry();
            else ReturnToLobby();
        }
    }

    public void ReturnToLobby() => Load("Lobby");
    public void Retry() => Load(retryScene);
    private void Load(string scene)
    {
        if (leaving) return;
        leaving = true;
        if (!defeat) ReleasePause();
        SceneManager.LoadScene(scene);
    }
    private void ReleasePause()
    {
        if (!paused) return;
        paused = false;
        Time.timeScale = previousScale > 0f ? previousScale : 1f;
        foreach (var component in suspended) if (component != null) component.enabled = true;
        suspended.Clear();
    }
    private void OnDestroy()
    {
        ReleasePause();
        if (ownedEvents != null) Destroy(ownedEvents);
    }
}
