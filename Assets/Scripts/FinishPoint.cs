
using UnityEngine;

public class FinishPoint : MonoBehaviour
{
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private LevelCompleteUI levelCompleteUI;

    private bool hasTriggered;

    private void Awake()
    {
        if (levelCompleteUI == null)
            levelCompleteUI = FindAnyObjectByType<LevelCompleteUI>();
    }

    private void Start()
    {
        // Nếu màn chơi đang dùng hệ thống nhiều chặng & Boss (StageLevelManager),
        // vô hiệu hóa FinishPoint tĩnh giữa đường để tránh tự thắng sớm trước khi đánh xong Boss.
        StageLevelManager stageMgr = FindAnyObjectByType<StageLevelManager>();
        if (stageMgr != null && stageMgr.enabled)
        {
            gameObject.SetActive(false);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggered || !other.CompareTag(playerTag))
            return;

        StageLevelManager stageMgr = FindAnyObjectByType<StageLevelManager>();
        if (stageMgr != null && stageMgr.enabled)
        {
            gameObject.SetActive(false);
            return;
        }

        if (levelCompleteUI == null)
        {
            levelCompleteUI = FindAnyObjectByType<LevelCompleteUI>();
        }

        if (levelCompleteUI == null)
        {
            Debug.LogError(
                "FinishPoint: LevelCompleteUI is not assigned!",
                this
            );
            return;
        }

        hasTriggered = true;
        levelCompleteUI.ShowCompletePanel();
    }

    [ContextMenu("TEST: Show Complete Panel")]
    private void TestShowCompletePanel()
    {
        if (levelCompleteUI != null)
        {
            levelCompleteUI.ShowCompletePanel();
        }
        else
        {
            Debug.LogError(
                "FinishPoint: Please assign LevelCompleteUI first!",
                this
            );
        }
    }
}
