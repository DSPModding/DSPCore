using System;

namespace DSPCore;

internal static class PlanetThemeRuntime
{
    public static void Apply()
    {
        var modifiers = DspCore.PlanetThemes.GetOrdered();
        if (modifiers.Count == 0) return;

        var themes = LDB.themes?.dataArray;
        if (themes == null || themes.Length == 0) return;

        for (int m = 0; m < modifiers.Count; m++)
        {
            var entry = modifiers[m];
            for (int i = 0; i < themes.Length; i++)
            {
                var theme = themes[i];
                if (theme == null) continue;
                if (entry.ThemeId.HasValue && theme.ID != entry.ThemeId.Value) continue;

                try
                {
                    entry.Modifier(theme);
                }
                catch (Exception ex)
                {
                    DspCore.Errors.ReportException(entry.OwnerModGuid, ex,
                        new ErrorDiagnosticContext(ProtoId: theme.ID, Note: $"PlanetTheme modifier failed on theme {theme.ID}"));
                }
            }
        }
    }
}
