using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum KeyColor { Gold, Silver }

// Связка ключей игрока на текущем уровне + иконки ключей на экране.
// Ключи не переносятся между уровнями: при каждой загрузке уровня KeyRing очищается в Awake.
public class KeyRing : MonoBehaviour
{
    [SerializeField] private Image goldIcon;
    [SerializeField] private Image silverIcon;
    // Прозрачность иконки ключа, который ещё не найден
    [SerializeField, Range(0f, 1f)] private float missingAlpha = 0.25f;

    private static readonly HashSet<KeyColor> carried = new HashSet<KeyColor>();
    private static readonly HashSet<KeyColor> used = new HashSet<KeyColor>();
    private static KeyRing instance;

    private void Awake()
    {
        instance = this;
        carried.Clear();
        used.Clear();
        Refresh();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    public static bool Has(KeyColor key) => carried.Contains(key);

    public static void Add(KeyColor key)
    {
        carried.Add(key);
        RefreshInstance();
    }

    public static void Use(KeyColor key)
    {
        carried.Remove(key);
        used.Add(key);
        RefreshInstance();
    }

    private static void RefreshInstance()
    {
        if (instance != null)
        {
            instance.Refresh();
        }
    }

    private void Refresh()
    {
        UpdateIcon(goldIcon, KeyColor.Gold);
        UpdateIcon(silverIcon, KeyColor.Silver);
    }

    private void UpdateIcon(Image icon, KeyColor key)
    {
        if (icon == null)
        {
            return;
        }

        // Использованный ключ убираем с экрана, ненайденный — показываем полупрозрачным
        icon.enabled = !used.Contains(key);
        Color c = icon.color;
        c.a = carried.Contains(key) ? 1f : missingAlpha;
        icon.color = c;
    }
}
