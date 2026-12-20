using System;

namespace DSPCore;

internal static class MegaStructureUiState
{
    internal const string SelectedPrefix = "✓  ";

    internal static string ToggleLabel(bool selected, string? label) =>
        (selected ? SelectedPrefix : string.Empty) + (label ?? string.Empty);

    internal static string ResolveFailure(string? reason, string fallback) =>
        string.IsNullOrWhiteSpace(reason) ? fallback : reason!;

    internal static bool NeedsRefresh(bool sameTarget, bool panelAlive, bool contentChanged, bool languageChanged) =>
        !sameTarget || !panelAlive || contentChanged || languageChanged;

    internal static float ClampScroll(float offset, float contentHeight, float viewportHeight)
    {
        if (!IsFinite(offset) || offset <= 0f) return 0f;
        float max = contentHeight - viewportHeight;
        if (!IsFinite(max) || max <= 0f) return 0f;
        return offset >= max ? max : offset;
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
