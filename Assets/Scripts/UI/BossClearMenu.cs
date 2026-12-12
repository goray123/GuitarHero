using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

public class BossClearMenu : MonoBehaviour
{
    [SerializeField] private TMP_Text headingLabel, timeLabel;
    [SerializeField] private UnityEngine.UI.Button lobbyButton, retryButton;
    private readonly List<Behaviour> suspended = new List<Behaviour>();
    private bool paused, leaving;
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

    public static void Show(double seconds)
    {
        if (FindFirstObjectByType<BossClearMenu>() != null) return;
        var menu = Instantiate(Resources.Load<BossClearMenu>("UI/BossClearMenu"));
        menu.timeLabel.text = FormatTime(seconds);
    }

    public static void ShowDefeat()
    {
        if (FindFirstObjectByType<BossClearMenu>() != null) return;
        var menu = Instantiate(Resources.Load<BossClearMenu>("UI/BossClearMenu"));
        menu.headingLabel.text = "패배";
        menu.timeLabel.gameObject.SetActive(false);
        EventSystem.current.SetSelectedGameObject(menu.retryButton.gameObject);
    }

    private void Awake()
    {
        retryScene = SceneManager.GetActiveScene().path;
        if (EventSystem.current == null)
            ownedEvents = new GameObject("Result EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var player = FindFirstObjectByType<PlayerMovement>();
        if (player != null)
        {
            Suspend(player.GetComponent<PlayerHitStop>());
            Suspend(player.GetComponent<PlayerAttack>());
            Suspend(player.GetComponent<PlayerChordStrike>());
            Suspend(player.GetComponent<PlayerGuitarSpin>());
            Suspend(player.GetComponent<PlayerRockAndRoll>());
            Suspend(player.GetComponent<PlayerHealth>());
            Suspend(player);
        }
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        paused = true;
        openedFrame = Time.frameCount;
        waitForRelease = Keyboard.current != null && Keyboard.current.eKey.isPressed;
        lobbyButton.onClick.AddListener(ReturnToLobby);
        retryButton.onClick.AddListener(Retry);
        EventSystem.current.SetSelectedGameObject(lobbyButton.gameObject);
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
        if (keyboard == null || leaving || Time.frameCount == openedFrame) return;
        if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame ||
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
        ReleasePause();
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
