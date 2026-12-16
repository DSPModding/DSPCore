using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

internal static class NewGameUiProjection
{
    private const string StretchPath = "UI Root/Overlay Canvas/Galaxy Select/setting-group/stretch-transform";
    private const string TemplateName = "sandbox-mode";
    private const float RowSpacing = 36f;

    private static readonly Dictionary<string, UIToggle> ToggleByOptionId = new(StringComparer.Ordinal);
    private static readonly List<GameObject> InjectedRows = new();
    private static readonly Dictionary<Transform, Vector3> OriginalPositions = new();
    private static bool syncing;

    internal static void Rebuild(UIGalaxySelect galaxySelect)
    {
        ClearInjectedRows();
        if (galaxySelect == null) return;

        var states = NewGameRuntime.GetToggleStates();
        if (states.Length == 0) return;

        var template = FindTemplate(galaxySelect);
        if (template == null || template.transform.parent == null)
        {
            DspCore.Logger?.LogWarning("DSPCore new-game options could not locate the galaxy select sandbox-mode toggle template.");
            return;
        }

        var parent = template.transform.parent;
        var templateIndex = template.transform.GetSiblingIndex();
        var templatePosition = template.transform.localPosition;

        for (var i = 0; i < states.Length; i++)
        {
            var row = CreateRow(template, parent, states[i], templatePosition, i);
            if (row != null) InjectedRows.Add(row);
        }

        var inserted = InjectedRows.Count;
        if (inserted == 0) return;

        for (var i = templateIndex + 1; i < parent.childCount; i++)
        {
            var child = parent.GetChild(i);
            if (child == null || InjectedRows.Contains(child.gameObject)) continue;
            OriginalPositions[child] = child.localPosition;
            child.localPosition += new Vector3(0f, -RowSpacing * inserted, 0f);
        }
    }

    internal static void Sync(UIGalaxySelect galaxySelect)
    {
        if (galaxySelect == null || ToggleByOptionId.Count == 0) return;

        syncing = true;
        try
        {
            foreach (var pair in ToggleByOptionId)
            {
                var toggle = pair.Value;
                if (toggle == null) continue;

                var value = NewGameRuntime.IsEnabled(pair.Key);
                if (toggle.isOn != value) toggle.isOn = value;
            }
        }
        finally
        {
            syncing = false;
        }
    }

    private static GameObject? CreateRow(GameObject template, Transform parent, NewGameToggleState state, Vector3 templatePosition, int index)
    {
        var clone = UnityEngine.Object.Instantiate(template, parent, false);
        if (clone == null) return null;

        clone.name = "dspcore-newgame-" + state.Id;
        clone.SetActive(true);

        var localizer = clone.GetComponent<Localizer>();
        if (localizer != null) UnityEngine.Object.DestroyImmediate(localizer);

        var title = ModResources.Translate(state.Title, fallback: state.Title);
        var tip = ModResources.Translate(state.Tip, fallback: state.Tip);

        var label = clone.GetComponent<Text>();
        if (label != null) label.text = title;

        var button = clone.GetComponentInChildren<UIButton>(true);
        if (button != null)
        {
            button.tips.tipTitle = title;
            button.tips.tipText = tip;
        }

        var toggle = clone.GetComponentInChildren<UIToggle>(true);
        if (toggle == null || toggle.toggle == null)
        {
            DspCore.Logger?.LogWarning("DSPCore new-game option " + state.Id + " could not resolve its UIToggle component.");
            UnityEngine.Object.DestroyImmediate(clone);
            return null;
        }

        // 克隆会带上原版沙盒开关的持久监听，先移除再绑定本选项。
        toggle.toggle.onValueChanged = new Toggle.ToggleEvent();
        syncing = true;
        try
        {
            toggle.isOn = state.Value;
        }
        finally
        {
            syncing = false;
        }

        var optionId = state.Id;
        toggle.toggle.onValueChanged.AddListener(value =>
        {
            if (syncing) return;
            NewGameRuntime.SetEnabled(optionId, value);
        });

        ToggleByOptionId[optionId] = toggle;
        clone.transform.localPosition = new Vector3(templatePosition.x, templatePosition.y - RowSpacing * (index + 1), templatePosition.z);
        return clone;
    }

    private static GameObject? FindTemplate(UIGalaxySelect galaxySelect)
    {
        var stretch = GameObject.Find(StretchPath);
        if (stretch != null)
        {
            var row = stretch.transform.Find(TemplateName);
            if (row != null) return row.gameObject;
        }

        var sandboxToggle = galaxySelect.sandboxToggle;
        if (sandboxToggle == null) return null;

        var current = sandboxToggle.transform;
        while (current != null && current.parent != null)
        {
            if (current.parent.name == "stretch-transform") return current.gameObject;
            current = current.parent;
        }

        return null;
    }

    private static void ClearInjectedRows()
    {
        foreach (var pair in OriginalPositions)
            if (pair.Key != null) pair.Key.localPosition = pair.Value;
        OriginalPositions.Clear();
        ToggleByOptionId.Clear();
        for (var i = 0; i < InjectedRows.Count; i++)
        {
            var row = InjectedRows[i];
            if (row != null) UnityEngine.Object.DestroyImmediate(row);
        }

        InjectedRows.Clear();
    }
}
