using UnityEditor.Experimental.GraphView;
using UnityEditor.PackageManager;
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
    [SerializeField] private Selectable firstMainButton;
    [SerializeField] private Selectable firstImportButton;
    [SerializeField] private Selectable firstOptionsButton;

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
        bool cancel = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame);

        if (cancel && mainPanel != null && !mainPanel.activeSelf)
            OpenMain();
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

    private void ShowOnly(GameObject targetPanel, Selectable defaultButton)
    {
        if (mainPanel != null) mainPanel.SetActive(targetPanel == mainPanel);
        if (musicImportPanel != null) musicImportPanel.SetActive(targetPanel == musicImportPanel);
        if (optionsPanel != null) optionsPanel.SetActive(targetPanel == optionsPanel);

        if (EventSystem.current != null && defaultButton != null)
            EventSystem.current.SetSelectedGameObject(defaultButton.gameObject);
    }
}
