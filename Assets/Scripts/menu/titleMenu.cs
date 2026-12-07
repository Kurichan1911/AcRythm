using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class titleMenu : MonoBehaviour
{
    [Header("シーン遷移")]
    [SerializeField] private string gameSceneName = "prototype";

    [Header("パネル")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject musicImportPanel;
    [SerializeField] private GameObject optionsPanel;

    [Header("ボタン初期設定")]
    [SerializeField] private GameObject firstMainButton;
    [SerializeField] private GameObject firstImportButton;
    [SerializeField] private GameObject firstOptionsButton;

    private GameObject currentPanel;
    private GameObject currentDefaultButton;

    void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        OpenMain();
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        bool cancel = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);

        if (cancel && mainPanel != null && !mainPanel.activeSelf)
        {
            OpenMain();
            return;
        }

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
        {
            if (HasNavigateInput(kb, pad))
                SelectDefaultButton();
        }
    }


    public void OnClickGamestart() { SceneManager.LoadScene(gameSceneName); }
    public void OpenMusicImport() { ShowOnly(musicImportPanel, firstImportButton); }
    public void OpenOptions() { ShowOnly(optionsPanel, firstOptionsButton); }
    public void OpenMain() { ShowOnly(mainPanel, firstMainButton); }
    public void OnClickQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void ShowOnly(GameObject targetPanel, GameObject defaultButton)
    {
        currentPanel = targetPanel;
        currentDefaultButton = defaultButton;

        if (mainPanel != null) mainPanel.SetActive(targetPanel == mainPanel);
        if (musicImportPanel != null) musicImportPanel.SetActive(targetPanel == musicImportPanel);
        if (optionsPanel != null) optionsPanel.SetActive(targetPanel == optionsPanel);

        SelectDefaultButton();
    }

    private void SelectDefaultButton()
    {
        if (EventSystem.current == null) return;

        GameObject btn = currentDefaultButton;
        if (btn == null && currentPanel)
        {
            Selectable first = currentPanel.GetComponentInChildren<Selectable>();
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
        if (kb != null && (kb.wKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame
            || kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame
            || kb.downArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame))
            return true;

        if (pad != null && (pad.dpad.ReadValue().sqrMagnitude > 0.1f
            || pad.leftStick.ReadValue().sqrMagnitude > 0.2f))
            return true;

        return false;
    }
}
