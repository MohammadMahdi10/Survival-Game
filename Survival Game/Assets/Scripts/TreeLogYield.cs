using UnityEngine;

public static class TreeLogYield
{
    public static int FromHeight(float height)
    {
        return Mathf.Clamp(Mathf.CeilToInt(height / 2f), 1, 12);
    }
}
