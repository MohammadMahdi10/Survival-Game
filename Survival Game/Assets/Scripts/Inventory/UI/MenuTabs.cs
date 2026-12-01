using System;
using UnityEngine;
using UnityEngine.UI;

/// The tab bar at the top of the E menu. Each tab shows one page (Inventory,
/// Crafting, Stats) and hides the others. The menu always opens on the first
/// tab so the player always starts somewhere predictable.
public class MenuTabs : MonoBehaviour
{
    [Serializable]
    public class Tab
    {
        public Button button;
        public GameObject page;
    }

    [SerializeField] private Tab[] tabs;
    [SerializeField] private Color activeColour = new Color(0.95f, 0.75f, 0.2f);
    [SerializeField] private Color inactiveColour = new Color(0.35f, 0.35f, 0.35f);

    private void Awake()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i; // copy, so each button keeps its own index
            tabs[i].button.onClick.AddListener(() => Show(index));
        }
    }

    private void OnEnable() => Show(0);

    public void Show(int index)
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].page.SetActive(i == index);

            if (tabs[i].button.targetGraphic is Image image)
                image.color = i == index ? activeColour : inactiveColour;
        }
    }
}