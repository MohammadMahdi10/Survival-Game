using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(100)]
public class SpaceshipInteraction : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private GridInventory playerInventory;
    [SerializeField] private QuestManager questManager;
    [SerializeField] private GameObject interactionPoint;
    [SerializeField] private GameObject winScreen;
    [SerializeField] private InventoryToggle inventoryToggle;
    [SerializeField] private DayNightManager dayNightManager;

    [Header("Settings")]
    [SerializeField] private float interactionDistance = 4f;

    [Header("Messages")]
    [SerializeField] private string missingComponentMessage = "Repair Component needed to repair the ship.";
    [SerializeField] private string tooLateMessage = "The escape window closed at the end of day 10.";

    private bool repaired;
    public bool IsRepaired => repaired;

    public bool IsPlayerInRange => player && interactionPoint &&
        Vector3.Distance(player.position, interactionPoint.transform.position) <= interactionDistance;

    private void Update()
    {
        if (repaired || !InputManager.instance || Cursor.lockState != CursorLockMode.Locked || Time.timeScale <= 0f) return;
        InputAction interact = InputManager.instance.interactAction;
        if (interact != null && interact.WasPressedThisFrame()) TryRepairSpaceship();
    }

    private void TryRepairSpaceship()
    {
        if (repaired || !playerInventory || !questManager || !IsPlayerInRange) return;
        if (!dayNightManager && player.TryGetComponent<PlayerStats>(out var stats))
            dayNightManager = stats.dayNightManager;
        if (!dayNightManager) dayNightManager = FindFirstObjectByType<DayNightManager>();
        if (!dayNightManager)
        {
            Debug.LogError("Assign Day Night Manager on Spaceship Interaction.", this);
            return;
        }
        if (dayNightManager.currentDay > 10)
        {
            PromptUI.ShowTypewriter(tooLateMessage);
            return;
        }
        if (playerInventory.Count(ItemType.RepairComponent) <= 0)
        {
            PromptUI.ShowTypewriter(missingComponentMessage);
            return;
        }
        if (questManager.GetCurrentStage() != QuestManager.QuestStage.ReturnToSpaceship) return;
        if (!inventoryToggle || !winScreen)
        {
            Debug.LogError("Check the inventory toggle and win screen on Spaceship Interaction.", this);
            return;
        }
        if (!playerInventory.RemoveOne(ItemType.RepairComponent)) return;
        transform.rotation = Quaternion.identity;
        interactionPoint.SetActive(false);
        repaired = true;
        PromptUI.HideTypewriter();
        questManager.SpaceshipRepaired();
        inventoryToggle.DisableInventory();
        winScreen.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;
    }
}
