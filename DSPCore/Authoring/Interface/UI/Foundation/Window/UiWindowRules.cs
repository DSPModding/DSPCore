#nullable disable
using System;

namespace DSPCore;

internal static class UiWindowRules
{
    internal static bool ShouldConsumeWindowEscape(bool escape, bool delayedEscape, bool gameRunning,
        bool vanillaWindowActive)
    {
        return escape && !delayedEscape && gameRunning && !vanillaWindowActive;
    }

    internal static bool HasVanillaEscapePriority(bool anyFunctionWindowActive, bool escMenuActive,
        bool fullscreenActive)
    {
        return anyFunctionWindowActive || escMenuActive || fullscreenActive;
    }

    internal static bool TryFindGroupSubpage(
        int groupCount,
        Func<int, string> groupNameAt,
        Func<int, int> groupStartPageAt,
        Func<int, int> groupPageCountAt,
        Func<int, int, string> pageNameAt,
        string groupLabel,
        string subpageLabel,
        out int groupIndex,
        out int pageIndex)
    {
        groupIndex = -1;
        pageIndex = -1;
        if (groupCount <= 0 || groupNameAt == null || groupStartPageAt == null || groupPageCountAt == null ||
            pageNameAt == null)
        {
            return false;
        }

        if (string.IsNullOrEmpty(groupLabel) || string.IsNullOrEmpty(subpageLabel))
        {
            return false;
        }

        for (int g = 0; g < groupCount; g++)
        {
            if (!string.Equals(groupNameAt(g), groupLabel, StringComparison.Ordinal))
            {
                continue;
            }

            int start = groupStartPageAt(g);
            int count = groupPageCountAt(g);
            if (start < 0 || count <= 0)
            {
                return false;
            }

            for (int p = 0; p < count; p++)
            {
                if (!string.Equals(pageNameAt(g, p) ?? string.Empty, subpageLabel, StringComparison.Ordinal))
                {
                    continue;
                }

                groupIndex = g;
                pageIndex = start + p;
                return true;
            }

            return false;
        }

        return false;
    }
}
