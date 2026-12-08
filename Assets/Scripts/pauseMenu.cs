using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class pauseMenu : MonoBehaviour
{
    [Header("シーン遷移")]
    [SerializeField] private string titleSceneName = "protoTitle";

    [Header("UI")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject firstSelectedButton;

    [Header("メニュー中に操作を止める対象")]
    [SerializeField] private playerInput input;
    [SerializeField] private playerMove move;

    public bool isOpen { get; private set; }

    void Start()
    {
        SetMenuOpen(false);
    }
    void Update()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        bool togglePressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);

        if (togglePressed)
        {
            SetMenuOpen(!isOpen);
            return;
        }

        if (!isOpen) return;

        if (pad != null && pad.buttonEast.wasPressedThisFrame)
        {
            SetMenuOpen(false);
            return;
        }

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
        {
            if (HasNavigateInput(kb, pad))
                SelectDefaultButton();
        }
    }

    public void OnClickResume()
    {
        SetMenuOpen(false);
    }

    public void OnClickReturnToTitle()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(titleSceneName);
    }

    private void SetMenuOpen(bool open)
    {
        isOpen = open;

        if (pausePanel != null)
            pausePanel.SetActive(open);
        Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = open;

        if (input != null) input.SetInputBlocked(open);
        if (move != null) move.moveBlocked = open;

        if (open)
        {
            SelectDefaultButton();
        }
        else if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void SelectDefaultButton()
    {
        if (EventSystem.current == null)
            return;

        GameObject btn = firstSelectedButton;
        if (btn == null && pausePanel != null)
        {
            Selectable first = pausePanel.GetComponentInChildren<Selectable>();
            if (first != null) btn = first.gameObject;
        }

        if (btn != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(btn);
        }
    }

    private bool HasNavigateInput(Keyboard kb, Gamepad pad)
    {
        if (kb != null && (kb.wKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame
            || kb.dKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame
            || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame))
            return true;

        if (pad != null && (pad.dpad.ReadValue().sqrMagnitude > 0.1f || pad.leftStick.ReadValue().sqrMagnitude > 0.2f))
            return true;

        return false;
    }
}
