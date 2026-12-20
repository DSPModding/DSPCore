using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static class MegaStructureUiTests
{
    internal static void Run()
    {
        const string key = "mod.ui-tests:structure";
        var descriptor = new MegaStructureDescriptor(key, "mod.ui-tests", "UI Test")
        {
            ReceiverProducts = new[] { new MegaStructureReceiverProduct(1101, 1000L) },
            FormatPowerLabels = _ => new MegaStructurePowerLabels(Label2: "Power", ShowLegend4: false)
        };
        MegaStructures.Register(descriptor);

        int versionBeforeRefresh = MegaStructureRuntime.Version;
        MegaStructures.RefreshEditor();
        True(MegaStructureRuntime.Version > versionBeforeRefresh, "RefreshEditor bumps the local refresh version");

        int revisionBeforeUpdate = MegaStructures.Revision;
        int versionBeforeUpdate = MegaStructureRuntime.Version;
        True(
            MegaStructures.UpdateReceiverProducts(key, products => products.Select(p => p with { ProductHeat = p.ProductHeat * 2 }).ToArray()),
            "receiver products update succeeds");
        True(MegaStructures.Revision > revisionBeforeUpdate, "receiver update bumps the structure revision");
        True(MegaStructureRuntime.Version > versionBeforeUpdate, "receiver update bumps the local refresh version");
        var updated = MegaStructures.GetAll().Single(d => d.Key == key);
        True(
            updated.FormatPowerLabels?.Invoke(null!) is { Label2: "Power", ShowLegend4: false },
            "power label override survives receiver product updates");

        var rejected = MegaStructureRuntime.Set(-1, key, false);
        False(rejected.Allowed, "invalid star is rejected");
        True(!string.IsNullOrWhiteSpace(rejected.Reason), "rejection carries a reason for UI display");

        TestStateHelpers();
        TestLocalizedText();
    }

    private static void TestStateHelpers()
    {
        True(MegaStructureUiState.ToggleLabel(true, "Power") == MegaStructureUiState.SelectedPrefix + "Power", "selected row carries the check prefix");
        True(MegaStructureUiState.ToggleLabel(false, "Power") == "Power", "unselected row has no prefix");
        True(MegaStructureUiState.ToggleLabel(false, null) == string.Empty, "missing label becomes empty text");
        True(MegaStructureUiState.ResolveFailure("reason", "fallback") == "reason", "rejection reason overrides fallback");
        True(MegaStructureUiState.ResolveFailure("  ", "fallback") == "fallback", "blank rejection reason uses fallback");
        True(MegaStructureUiState.ResolveFailure(null, "fallback") == "fallback", "null rejection reason uses fallback");

        True(MegaStructureUiState.NeedsRefresh(false, true, false, false), "target change refreshes");
        True(MegaStructureUiState.NeedsRefresh(true, false, false, false), "missing panel refreshes");
        True(MegaStructureUiState.NeedsRefresh(true, true, true, false), "content change refreshes");
        True(MegaStructureUiState.NeedsRefresh(true, true, false, true), "language change refreshes");
        False(MegaStructureUiState.NeedsRefresh(true, true, false, false), "steady state does not refresh");


        True(MegaStructureUiState.ClampScroll(float.NaN, 100f, 50f) == 0f, "NaN scroll clamps to zero");
        True(MegaStructureUiState.ClampScroll(float.PositiveInfinity, 100f, 50f) == 0f, "infinite scroll clamps to zero");
        True(MegaStructureUiState.ClampScroll(-5f, 100f, 50f) == 0f, "negative scroll clamps to zero");
        True(MegaStructureUiState.ClampScroll(10f, 40f, 80f) == 0f, "content shorter than viewport clamps to zero");
        True(MegaStructureUiState.ClampScroll(10f, float.PositiveInfinity, 50f) == 0f, "non-finite content height clamps to zero");
        True(MegaStructureUiState.ClampScroll(20f, 100f, 75f) == 20f, "in-range scroll is preserved");
        True(MegaStructureUiState.ClampScroll(99f, 100f, 75f) == 25f, "overscroll clamps to content bottom");
        True(MegaStructureUiState.ClampScroll(25f, 100f, 75f) == 25f, "bottom scroll is preserved");
    }

    private static void TestLocalizedText()
    {
        var previousLanguage = Localization.CurrentLanguage;
        var previousLcid = Localization.CurrentLanguageLCID;
        try
        {
            Localization.CurrentLanguage = null;
            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
            MegaStructureUiText.RegisterBuiltInLocalizations();
            True(MegaStructureUiText.RequestFailed == "请求失败", "zh-CN failure text");
            True(MegaStructureUiText.IncompatibleMode == "模式不匹配", "zh-CN incompatible text");
            True(MegaStructureUiText.PowerMode == "直接发电", "zh-CN power mode text");
            True(MegaStructureUiText.ApplyPlanet == "应用至全星球", "zh-CN apply planet text");
            True(MegaStructureUiText.Vanilla == "戴森球", "zh-CN vanilla label");

            Localization.CurrentLanguageLCID = Localization.LCID_ENUS;
            True(MegaStructureUiText.RequestFailed == "Request failed", "en-US failure text");
            True(MegaStructureUiText.IncompatibleMode == "Incompatible mode", "en-US incompatible text");
            True(MegaStructureUiText.PowerMode == "Power", "en-US power mode text");
            True(MegaStructureUiText.ApplyPlanet == "Apply to whole planet", "en-US apply planet text");
            True(MegaStructureUiText.Vanilla == "Dyson Sphere", "en-US vanilla label");

            MegaStructureUiText.RegisterBuiltInLocalizations();
            True(MegaStructureUiText.RequestFailed == "Request failed", "re-registering built-in text is idempotent");
        }
        finally
        {
            Localization.CurrentLanguage = previousLanguage;
            Localization.CurrentLanguageLCID = previousLcid;
        }
    }

    private static void True(bool condition, string message)
    {
        if (!condition) throw new Exception("Assertion failed: " + message);
    }

    private static void False(bool condition, string message) => True(!condition, message);
}
