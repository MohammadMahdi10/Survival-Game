using System;
using UnityEngine;

/// A tiny message board for "the player just swung". Gathering and combat both
/// announce swings here, and the held item listens, so neither system needs to know
/// about the hand animation. Announcing twice in the same click is harmless.
public static class SwingEvents
{
    /// Raised whenever the player swings.
    public static event Action Swung;

    private static float lastTime = -10f;

    /// Announces a swing. Calls within 0.12 seconds of the last one are ignored.
    public static void Raise()
    {
        // Gathering and combat can both react to one click; only swing once.
        if (Time.unscaledTime - lastTime < 0.12f) return;
        lastTime = Time.unscaledTime;
        Swung?.Invoke();
    }
}
