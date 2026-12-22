using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuUI : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject caseSelectPanel;
    [SerializeField] private GameObject loadGamePanel;
    [SerializeField] private GameObject settingsPanel;


    public void displayMenu()
    {
        caseSelectPanel.SetActive(false);
        loadGamePanel.SetActive(false);
        settingsPanel.SetActive(false);
    }

    // mở case select
    public void selectStartNewCase()
    {
        caseSelectPanel.SetActive(true);
        loadGamePanel.SetActive(false);
        settingsPanel.SetActive(false);
    }

    // mở load panel
    public void selectLoad()
    {
        caseSelectPanel.SetActive(false);
        loadGamePanel.SetActive(true);
        settingsPanel.SetActive(false);
    }

    // mở setting panel
    public void openSettings()
    {
        caseSelectPanel.SetActive(false);
        loadGamePanel.SetActive(false);
        settingsPanel.SetActive(true);
    }

    // Bắt đầu vụ án mới: Case 1
    // ─────────────────────────────────────────────────────────────────────
    // [QUANG SỬA - Save/Load] 15/12/2026
    // Trước đây:  SceneManager.LoadScene("Investigation-Case 1");
    // Giờ đi qua SaveLoadManager.StartNewCase() để:
    //   1) Xóa sạch dữ liệu vụ án cũ còn sót lại từ lần chơi trước
    //      (từ khóa, nghi phạm, ngày giờ, chìa khóa, ghi chú, thời gian chơi)
    //   2) Nạp scene qua SceneLoader (đúng Sequence Diagram)
    // Nếu không tìm thấy SaveLoadManager (vd: thiếu object Managers trong scene) thì nạp scene như cũ.
    //
    // LƯU Ý: nút LOAD trong Load panel KHÔNG còn gọi hàm này nữa.
    //        Nút đó do SaveLoadPanelUI tự xử lý (tải đúng ô lưu đã chọn).
    // ─────────────────────────────────────────────────────────────────────
    public void loadToCase1()
    {
        SaveLoadManager saveLoad = Object.FindFirstObjectByType<SaveLoadManager>();
        if (saveLoad != null)
        {
            saveLoad.StartNewCase(GameConstants.SCENE_CASE_1);
        }
        else
        {
            Debug.LogWarning("[MainMenuUI] Không tìm thấy SaveLoadManager → nạp scene trực tiếp, dữ liệu cũ có thể còn sót.");
            SceneManager.LoadScene(GameConstants.SCENE_CASE_1);
        }
    }

    // button return dùng chung cho tất cả quay lại main menu 
    public void backToMainMenu()
    {
        displayMenu();
    }


    public void selectExit()
    {
        Debug.Log("Exit Game");
        Application.Quit();
    }
}