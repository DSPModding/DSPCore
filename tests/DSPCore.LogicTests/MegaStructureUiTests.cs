using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static class MegaStructureUiTests
{
    internal static void Run()
    {
        const string key = "mod.ui-tests:structure";
        bool visible = false;
        var mod = DspCore.Bind("mod.ui-tests", ModKind.Standard);
        var builder = mod.CreateMegaStructure("structure", "UI Test")
            .Description("ui.description").Icon("icons/ui").Icon(1101).Order(2).CountSwarmEnergy()
            .RequireEmptySphere(false).AddReceiverProduct(1101, 1000L)
            .OnEditorStarChanged((_, shown) => visible = shown)
            .FormatOverview(_ => "overview").FormatSphereInfo(_ => "sphere").FormatPowerDesc(_ => "power")
            .FormatPowerLabels(_ => new MegaStructurePowerLabels { Label2 = "Power", ShowLegend4 = false });
        False(MegaStructures.GetAll().Any(d => d.Key == key), "builder is not visible before registration");
        var descriptor = builder.Register();
        builder.Order(9).AddReceiverProduct(1102, 2000L);
        True(descriptor.Key == key && descriptor.OwnerModGuid == "mod.ui-tests", "mod supplies owner and key");
        True(descriptor.DescriptionKey == "ui.description" && descriptor.IconPath == "icons/ui" && descriptor.IconId == 1101, "display options");
        True(descriptor.CountSwarmEnergy && !descriptor.RequireEmptySphere, "power and assignment options");
        True(descriptor.Order == 2 && descriptor.ReceiverProducts.Count == 1, "builder edits leave registration unchanged");

        var second = DspCore.Bind("mod.ui-other", ModKind.Standard);
        var other = second.CreateMegaStructure("structure", "Other").AddReceiverProduct(1101, 9000L).Register();
        var initialMenu = MegaStructures.GetAll();
        int versionBeforeRefresh = MegaStructureRuntime.Version;
        mod.RefreshMegaStructureEditor();
        True(MegaStructureRuntime.Version > versionBeforeRefresh, "RefreshMegaStructureEditor bumps the local refresh version");

        int revisionBeforeUpdate = MegaStructures.Revision;
        int versionBeforeUpdate = MegaStructureRuntime.Version;
        True(
            mod.UpdateReceiverProducts(descriptor.Key, products => products.Select(p => p with { ProductHeat = p.ProductHeat * 2 }).ToArray()),
            "receiver products update succeeds");
        True(MegaStructures.Revision > revisionBeforeUpdate, "receiver update bumps the structure revision");
        True(MegaStructureRuntime.Version > versionBeforeUpdate, "receiver update bumps the local refresh version");
        var updated = MegaStructures.GetAll().Single(d => d.Key == key);
        True(descriptor.ReceiverProducts[0].ProductHeat == 1000L && updated.ReceiverProducts[0].ProductHeat == 2000L,
            "receiver updates create a new read-only view");
        True(updated.ReceiverProducts is System.Collections.Generic.IList<MegaStructureReceiverProduct> { IsReadOnly: true },
            "updated products cannot be changed through a collection cast");
        True(initialMenu.Single(d => d.Key == key).ReceiverProducts.Single().ProductHeat == 1000L, "already open menu retains original values");
        True(MegaStructures.GetAll().Single(d => d.Key == other.Key).ReceiverProducts.Single().ProductHeat == 9000L,
            "matching product and local key in another mod are unaffected");
        True(mod.UpdateReceiverProducts(key, products => products.Select(p => p with { ProductHeat = p.ProductHeat + 13 }).ToArray()),
            "second edit reads the last published products");
        True(MegaStructures.GetAll().Single(d => d.Key == key).ReceiverProducts.Single().ProductHeat == 2013L,
            "consecutive edits compose without leaking the draft's extra product");
        updated.OnEditorStarChanged?.Invoke(null, true);
        True(visible && updated.FormatOverview?.Invoke(null!) == "overview" && updated.FormatSphereInfo?.Invoke(null!) == "sphere"
            && updated.FormatPowerDesc?.Invoke(null!) == "power", "editor callbacks survive receiver product updates");
        True(
            updated.FormatPowerLabels?.Invoke(null!) is { Label2: "Power", ShowLegend4: false },
            "power label override survives receiver product updates");

        MegaStructures.GetAll().Single(d => d.Key == key).OnEditorStarChanged?.Invoke(null, false);
        False(visible, "latest menu can hide the previous editor after multiple edits");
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
