#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

internal static class NewGameUiGroupVisibility
{
    internal static void Hide(GameObject? target, Dictionary<GameObject, bool> hiddenGroups)
    {
        if (hiddenGroups == null) throw new ArgumentNullException(nameof(hiddenGroups));
        if (target == null || hiddenGroups.ContainsKey(target)) return;

        hiddenGroups[target] = target.activeSelf;
        if (target.activeSelf) target.SetActive(false);
    }

    internal static void Restore(Dictionary<GameObject, bool> hiddenGroups)
    {
        if (hiddenGroups == null) throw new ArgumentNullException(nameof(hiddenGroups));

        foreach (var pair in hiddenGroups)
        {
            if (pair.Key != null) pair.Key.SetActive(pair.Value);
        }

        hiddenGroups.Clear();
    }
}
