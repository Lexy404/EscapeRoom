using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Fixed foveated rendering: the edges of the lenses, where they are blurry anyway, are drawn in lower detail, which
/// frees the GPU (the dungeon is limited by the cost per pixel). Needs the OpenXR feature "Foveated Rendering" with the
/// SRP API (Project Settings > XR Plug-in Management > OpenXR > Android). Does nothing where it is not supported.
/// </summary>
public static class FoveatedRendering
{
    /// <summary>0 = off, 0.5 = medium, 1 = strongest (on Quest).</summary>
    const float Level = 0.5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        Set(Level);
        // The headset may start a new session after it was taken off.
        Application.focusChanged += focused => { if (focused) Set(Level); };
    }

    static void Set(float level)
    {
        var displays = new List<XRDisplaySubsystem>();
        SubsystemManager.GetSubsystems(displays);
        foreach (var display in displays)
            display.foveatedRenderingLevel = level;
    }
}
