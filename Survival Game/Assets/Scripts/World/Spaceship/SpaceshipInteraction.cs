using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// Handles the player's interaction with the spaceship.
/// Allows the player to repair the spaceship by delivering the required component and complete the game.
/// Tells the player (typewriter message) when they try to repair without a Repair Component.
public class SpaceshipInteraction : MonoBehaviour
{

    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private GridInventory playerInventory;
    [SerializeField] private QuestManager questManager;
    [SerializeField] private GameObject interactionPoint;
    [SerializeField] private GameObject winScreen;
    [SerializeField] private InventoryToggle inventoryToggle;

    [Header("Settings")]
    [SerializeField] private float interactionDistance = 4f;

    [Header("Messages")]
    [SerializeField] private string missingComponentMessage = "Repair Component needed to repair the ship.";

    private bool repaired = false;

    /// True once the ship has been repaired.
    public bool IsRepaired => repaired;

    /// True while the player is close enough to use the repair table.
    /// Shared so the table highlight and the repair check use the same distance.
    public bool IsPlayerInRange
    {
        get
        {
            if (player == null || interactionPoint == null)
            {
                return false;
            }

            float distance = Vector3.Distance(player.position, interactionPoint.transform.position);
            return distance <= interactionDistance;
        }
    }

    /// Checks whether the player can interact with the spaceship.
    /// Prevents further interactions once the spaceship has been repaired.
    /// Attempts to repair the spaceship when the player presses the interaction button.
    private void Update()
    {
        if (repaired)
        {
            return;
        }

        if (InputManager.instance == null)
        {
            return;
        }

        InputAction interact = InputManager.instance.interactAction;

        if (interact == null)
        {
            return;
        }

        if (interact.WasPressedThisFrame())
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            TryRepairSpaceship();
        }
    }

    /// Checks whether the player can repair the spaceship.
    /// Requires the player to be within range, at the correct quest stage, and carrying a repair component.
    /// If the repair component is missing, shows a typewriter message explaining what is needed.
    /// Completes the quest, displays the win screen, and pauses the game after a successful repair.
    private void TryRepairSpaceship()
    {
        if (player == null || playerInventory == null ||
            questManager == null || interactionPoint == null)
        {
            return;
        }

        if (!IsPlayerInRange)
        {
            return;
        }

        // Nothing to deliver: tell the player what they need.
        if (playerInventory.Count(ItemType.RepairComponent) <= 0)
        {
            PromptUI.ShowTypewriter(missingComponentMessage);
            return;
        }

        if (questManager.GetCurrentStage() != QuestManager.QuestStage.ReturnToSpaceship)
        {
            return;
        }

        bool removed = playerInventory.RemoveOne(ItemType.RepairComponent);

        if (!removed)
        {
            return;
        }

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