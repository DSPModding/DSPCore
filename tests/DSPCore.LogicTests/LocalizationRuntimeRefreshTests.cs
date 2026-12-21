using System;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void LocalizationAwakeAndExplicitFallback()
    {
        DspCore.ResetForTests();
        LocalizationRuntime.ResetForTests();
        LocalizationFallbackPolicy.ResetForTests();
        try
        {
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.autzh", "zh-CN", "仅中文", "mod.autzh"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.tie", "zh-CN", "中文", "mod.tie"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.tie", "en-US", "English", "mod.tie"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.weight.a", "zh-CN", "甲", "mod.weight"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.weight.b", "zh-CN", "乙", "mod.weight"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.weight.pick", "zh-CN", "中文", "mod.weight"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.weight.pick", "en-US", "English", "mod.weight"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.declared.pick", "zh-CN", "中文", "mod.declared"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.declared.pick", "en-US", "English", "mod.declared"));
            DspCore.Resources.RegisterModDefaultLanguage("mod.declared", "zh-CN");
            var defaultRevision = DspCore.Resources.LocalizationRevision;
            DspCore.Resources.RegisterModDefaultLanguage(" mod.declared ", "zh-CN");
            Equal(defaultRevision, DspCore.Resources.LocalizationRevision, "same trimmed default language is idempotent");
            DspCore.Resources.RegisterModDefaultLanguage("mod.declared", "en-US");
            True(DspCore.Resources.LocalizationRevision > defaultRevision, "changed default language invalidates localization revision");
            DspCore.Resources.RegisterModDefaultLanguage("mod.declared", "zh-CN");
            Localization.CurrentLanguage = null;
            Localization.CurrentLanguageLCID = 0;

            Equal("仅中文", ModResources.Translate("p08a.autzh"), "Awake language-less lookup uses fallback order");
            Equal("English", ModResources.Translate("p08a.tie"), "Awake tie uses default fallback order");
            Equal("中文", ModResources.Translate("p08a.weight.pick"), "Awake lookup uses most frequent mod language");
            Equal("中文", ModResources.Translate("p08a.declared.pick"), "Awake lookup honors declared mod default language");
            Equal("fallback", ModResources.Translate("p08a.missing", fallback: "fallback"), "explicit fallback returned for missing key");
            Equal("p08a.missing", ModResources.Translate("p08a.missing"), "missing key returns key");
            Equal("仅中文", ModResources.Translate("p08a.autzh", "zh-CN"), "explicit language returns direct entry");
            Equal("fallback", ModResources.Translate("p08a.autzh", "en-US", "fallback"), "explicit language miss uses explicit fallback");
            Equal("仅中文", ModResources.Translate("p08a.autzh", "en-US"), "missing requested language uses the fallback chain");
            False(ModResources.TryTranslate("p08a.autzh", out _, "en-US"), "explicit TryTranslate still detects untranslated keys");
            LocalizationFallbackPolicy.SetActiveOrder("key,mod,en-US,zh-CN");
            Equal("p08a.autzh", ModResources.Translate("p08a.autzh", "en-US"), "raw key stops fallback even with a requested language");
            Equal(string.Empty, DspCore.Resources.Translate(null!), "null key never returns null");
            Equal("fallback", ModResources.Translate("", fallback: "fallback"), "blank key preserves the caller's fallback");
            Equal("fallback", ModResources.Translate("   ", fallback: "fallback"), "whitespace key preserves the caller's fallback");
        }
        finally
        {
            LocalizationFallbackPolicy.ResetForTests();
            LocalizationRuntime.ResetForTests();
            DspCore.ResetForTests();
        }
    }

    private static void ProfilerLocalizedLabels()
    {
        DspCore.ResetForTests();
        LocalizationRuntime.ResetForTests();
        LocalizationFallbackPolicy.ResetForTests();
        try
        {
            DspCore.Resources.RegisterModDefaultLanguage("mod.prof", "zh-CN");
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.prof.cpu", "zh-CN", "处理器", "mod.prof"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.prof.cpu", "en-US", "CPU", "mod.prof"));
            var root = ProfilerRegistry.Register("p08a.prof.root", "mod.prof", "p08a.prof.cpu", null);
            ProfilerRegistry.Register("p08a.prof.child", "mod.prof", "Raw Child", "p08a.prof.root");
            var label = new StringBuilder(256);
            var time = new StringBuilder(256);
            var share = new StringBuilder(256);

            void CheckRows(int language, string expected)
            {
                Localization.CurrentLanguageLCID = language;
                ProfilerRegistry.AppendRows(label.Clear(), time.Clear(), share.Clear(), .01);
                var rows = label.ToString().Split(Environment.NewLine);
                int child = Array.IndexOf(rows, "  Raw Child");
                True(child > 0 && child == Array.LastIndexOf(rows, "  Raw Child"), "one indented child remains attached");
                Equal(expected, rows[child - 1], "parent label follows the active translation");
            }
            CheckRows(Localization.LCID_ZHCN, "处理器");
            CheckRows(Localization.LCID_ENUS, "CPU");
            CheckRows(Localization.LCID_ZHCN, "处理器");
            CheckRows(Localization.LCID_FRFR, "处理器");

            LocalizationFallbackPolicy.SetActiveOrder("en-US,mod,zh-CN,key");
            var revision = DspCore.Resources.LocalizationRevision;
            DspCore.Resources.NotifyLocalizationChanged();
            True(DspCore.Resources.LocalizationRevision > revision, "fallback order changes invalidate localization revision");
            CheckRows(Localization.LCID_FRFR, "CPU");
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.prof.cpu", "fr-FR", "Processeur", "mod.prof"));
            CheckRows(Localization.LCID_FRFR, "Processeur");
            True(root.Entry != null, "profiler handle remains valid");
        }
        finally
        {
            LocalizationFallbackPolicy.ResetForTests();
            LocalizationRuntime.ResetForTests();
            DspCore.ResetForTests();
        }
    }

    private static string PagerButtonText(UiPager pager, string fieldName)
    {
        var field = typeof(UiPager).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null) throw new InvalidOperationException($"pager field {fieldName} exists");
        var refs = (UiPagingWidgets.ButtonRefs)field.GetValue(pager)!;
        return refs.Label.text;
    }

    private static void UpdateLocalizationWatcher(UiLocalizationWatcher watcher)
    {
        var update = typeof(UiLocalizationWatcher).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        if (update == null) throw new InvalidOperationException("pager watcher Update exists");
        update.Invoke(watcher, null);
    }

    private static void PagerLocalizedLabels()
    {
        DspCore.ResetForTests();
        LocalizationRuntime.ResetForTests();
        LocalizationFallbackPolicy.ResetForTests();
        try
        {
            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
            var host = new GameObject("pager-host", typeof(RectTransform));
            var pager = new UiPager((RectTransform)host.transform, "pager", 0f, 0f, 300f, new UiPagerState(8));
            Equal("上一页", PagerButtonText(pager, "previous"), "pager registers default Chinese previous label");
            Equal("下一页", PagerButtonText(pager, "next"), "pager registers default Chinese next label");
            var watcher = pager.Root.gameObject.GetComponent<UiLocalizationWatcher>();
            True(watcher != null, "pager installs localization watcher");

            Localization.CurrentLanguageLCID = Localization.LCID_ENUS;
            UpdateLocalizationWatcher(watcher!);
            Equal("Previous", PagerButtonText(pager, "previous"), "pager refreshes previous label on language switch");
            Equal("Next", PagerButtonText(pager, "next"), "pager refreshes next label on language switch");

            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.pager.custom", "zh-CN", "上页", "mod.pager"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.pager.custom", "en-US", "Prev", "mod.pager"));
            DspCore.Resources.RegisterModDefaultLanguage("mod.pager", "zh-CN");
            pager.PreviousLabel = "p08a.pager.custom";
            Equal("Prev", PagerButtonText(pager, "previous"), "custom pager label resolves in current language");

            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
            UpdateLocalizationWatcher(watcher!);
            Equal("上页", PagerButtonText(pager, "previous"), "custom pager label refreshes on language switch");

            Localization.CurrentLanguageLCID = Localization.LCID_FRFR;
            UpdateLocalizationWatcher(watcher!);
            Equal("上页", PagerButtonText(pager, "previous"), "missing pager language uses mod default");
            LocalizationFallbackPolicy.SetActiveOrder("en-US,zh-CN,mod,key");
            DspCore.Resources.NotifyLocalizationChanged();
            UpdateLocalizationWatcher(watcher!);
            Equal("Prev", PagerButtonText(pager, "previous"), "fallback order revision refreshes pager without language change");

            pager.NextLabel = null!;
            Equal(string.Empty, PagerButtonText(pager, "next"), "null pager label clears text");
            pager.NextLabel = string.Empty;
            Equal(string.Empty, PagerButtonText(pager, "next"), "empty pager label keeps empty text");
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.pager.custom", "fr-FR", "Précédent", "mod.pager"));
            UpdateLocalizationWatcher(watcher!);
            Equal("Précédent", PagerButtonText(pager, "previous"), "late language pack replaces fallback without reopening");
            Equal(string.Empty, PagerButtonText(pager, "next"), "refresh cannot resurrect a cleared label");
        }
        finally
        {
            LocalizationFallbackPolicy.ResetForTests();
            LocalizationRuntime.ResetForTests();
            DspCore.ResetForTests();
        }
    }

    private static void ResearchResultLocalizationRefresh()
    {
        DspCore.ResetForTests();
        LocalizationRuntime.ResetForTests();
        LocalizationFallbackPolicy.ResetForTests();
        UiResearchResultDialogRuntime.Reset();
        UIRoot.instance.uiGame.researchResultTip = null;
        try
        {
            DspCore.Resources.RegisterModDefaultLanguage("mod.res", "zh-CN");
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.res.title", "zh-CN", "标题中文", "mod.res"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.res.title", "en-US", "Title EN", "mod.res"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.res.head", "zh-CN", "正文中文", "mod.res"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.res.head", "en-US", "Head EN", "mod.res"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.res.concl", "zh-CN", "结论中文", "mod.res"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.res.concl", "en-US", "Concl EN", "mod.res"));
            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;

            var root = new GameObject("research-window", typeof(RectTransform));
            var window = root.AddComponent<UIResearchResultWindow>();
            window.inited = true;
            window.windowTrans = (RectTransform)root.transform;
            var titleObject = new GameObject("title-text", typeof(RectTransform));
            titleObject.transform.SetParent(root.transform, false);
            var title = titleObject.AddComponent<Text>();
            title.text = "原版标题";
            var localizer = titleObject.AddComponent<Localizer>();
            localizer.stringKey = "p08a.vanilla.title";
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(localizer.stringKey, "zh-CN", "原版标题", "mod.res"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(localizer.stringKey, "en-US", "Vanilla title", "mod.res"));
            window.functionText = new Text();
            window.conclusionText = new Text();
            UIRoot.instance.uiGame.researchResultTip = window;

            True(UiResearchResultDialogRuntime.ShowMessage("p08a.res.head", "p08a.res.concl", null, "p08a.res.title"),
                "research dialog opens");
            True(window.active, "research dialog is active");
            False(localizer.enabled, "vanilla OnEnable cannot overwrite the custom title");
            Equal("标题中文", title.text, "research title resolves in current language");
            Equal("正文中文", window.functionText.text, "research heading resolves in current language");
            Equal("结论中文", window.conclusionText.text, "research conclusion resolves in current language");

            Localization.CurrentLanguageLCID = Localization.LCID_ENUS;
            UiResearchResultDialogRuntime.Tick();
            Equal("Title EN", title.text, "research title refreshes after language switch");
            Equal("Head EN", window.functionText.text, "research heading refreshes after language switch");
            Equal("Concl EN", window.conclusionText.text, "research conclusion refreshes after language switch");

            window.TechIdForTests = 7;
            UiResearchResultDialogRuntime.Tick();
            True(localizer.enabled, "vanilla title localization resumes after the override");
            Equal("Vanilla title", title.text, "vanilla tech id restores the title in the new language");
            window.functionText.text = "vanilla effect";
            window.conclusionText.text = "vanilla unlock";
            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
            UiResearchResultDialogRuntime.Tick();
            Equal("vanilla effect", window.functionText.text, "old message cannot refresh over a vanilla result");
            Equal("vanilla unlock", window.conclusionText.text, "vanilla conclusion remains owned by the game");
            window.TechIdForTests = 0;

            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
            title.text = "原版标题";
            True(UiResearchResultDialogRuntime.ShowMessage("p08a.res.head", "p08a.res.concl", null, null),
                "research dialog opens without custom title");
            Equal("原版标题", title.text, "empty title restores vanilla title instead of refreshing it");
            Equal("正文中文", window.functionText.text, "titleless dialog still translates body");

            True(UiResearchResultDialogRuntime.ShowMessage("p08a.res.head", "p08a.res.concl", null, "p08a.res.title"),
                "research dialog reopens with custom title");
            Localization.CurrentLanguageLCID = Localization.LCID_FRFR;
            UiResearchResultDialogRuntime.Tick();
            Equal("标题中文", title.text, "missing research language uses mod default");
            Equal("正文中文", window.functionText.text, "missing research heading uses mod default");
            LocalizationFallbackPolicy.SetActiveOrder("en-US,zh-CN,mod,key");
            DspCore.Resources.NotifyLocalizationChanged();
            UiResearchResultDialogRuntime.Tick();
            Equal("Title EN", title.text, "fallback revision refreshes research title");
            Equal("Head EN", window.functionText.text, "fallback revision refreshes research heading");
            Equal("Concl EN", window.conclusionText.text, "fallback revision refreshes research conclusion");
        }
        finally
        {
            UiResearchResultDialogRuntime.Reset();
            UIRoot.instance.uiGame.researchResultTip = null;
            LocalizationFallbackPolicy.ResetForTests();
            LocalizationRuntime.ResetForTests();
            DspCore.ResetForTests();
        }
    }

    private static void VirtualStatsLocalizationRefresh()
    {
        DspCore.ResetForTests();
        LocalizationRuntime.ResetForTests();
        LocalizationFallbackPolicy.ResetForTests();
        VirtualStatsView.Clear();
        GameStatData? stats = null;
        const string sourceKey = "mod.vs:one";
        try
        {
            var game = Stars(2);
            foreach (var star in game.galaxy!.stars!)
            {
                star.displayName = "Star " + star.index;
                star.planets = Array.Empty<PlanetData>();
                star.planetCount = 0;
            }

            stats = new GameStatData { gameData = game };
            stats.production.factoryStatPool = new FactoryProductionStat[8];
            stats.traffic.factoryTrafficPool = new AstroTrafficStat[8];
            VirtualStatsRuntime.Attach(stats);

            DspCore.Resources.RegisterModDefaultLanguage("mod.vs", "zh-CN");
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.vs.planet", "zh-CN", "虚拟星", "mod.vs"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.vs.planet", "en-US", "Virtual Planet", "mod.vs"));
            VirtualStatsRuntime.Register(new VirtualStatSourceDescriptor(sourceKey, "mod.vs", 0, "p08a.vs.planet"));

            var window = new UIStatisticsWindow { isProductionTab = true };
            var combo = new UIComboBox();
            var options = typeof(VirtualStatsView).GetMethod("Options", BindingFlags.Static | BindingFlags.NonPublic);
            if (options == null) throw new InvalidOperationException("VirtualStatsView.Options exists");
            void Refresh() => options.Invoke(null, new object[] { window, combo });

            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
            Refresh();
            True(VirtualStats.TryGetVirtualAstroId(sourceKey, out int id), "test source received an astro id");
            int count = VirtualStatsRuntime.Active.Count;
            True(combo.ItemsData.Contains(id), "the registered source is offered in the filter");
            Equal(count, combo.ItemsData.Count, "each virtual source appended once");
            combo.ItemsData.Add(int.MaxValue);
            combo.Items.Add("other mod");
            Equal("Star 0 · 虚拟星", combo.Items[combo.ItemsData.IndexOf(id)], "virtual dropdown resolves localized name");

            Localization.CurrentLanguageLCID = Localization.LCID_ENUS;
            Refresh();
            Equal(count + 1, combo.ItemsData.Count, "language switch updates instead of duplicating");
            Equal("other mod", combo.Items[combo.ItemsData.IndexOf(int.MaxValue)], "third-party filter survives language switch");
            Equal("Star 0 · Virtual Planet", combo.Items[combo.ItemsData.IndexOf(id)], "virtual dropdown refreshes label after language switch");

            Localization.CurrentLanguageLCID = Localization.LCID_FRFR;
            Refresh();
            Equal("Star 0 · 虚拟星", combo.Items[combo.ItemsData.IndexOf(id)], "missing virtual language uses mod default");
            LocalizationFallbackPolicy.SetActiveOrder("en-US,zh-CN,mod,key");
            DspCore.Resources.NotifyLocalizationChanged();
            Refresh();
            Equal(count + 1, combo.ItemsData.Count, "fallback revision keeps all filters");
            Equal("Star 0 · Virtual Planet", combo.Items[combo.ItemsData.IndexOf(id)], "fallback revision refreshes virtual dropdown label");
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("p08a.vs.planet", "fr-FR", "Planète", "mod.vs"));
            Refresh();
            Refresh();
            Equal("Star 0 · Planète", combo.Items[combo.ItemsData.IndexOf(id)], "direct translation replaces the fallback in place");
            Equal(count + 1, combo.Items.Count, "repeated refresh does not append stale labels");
            Equal("other mod", combo.Items[combo.ItemsData.IndexOf(int.MaxValue)], "peer filter survives a live translation update");
        }
        finally
        {
            VirtualStatsRuntime.Unregister(sourceKey);
            if (stats != null) VirtualStatsRuntime.Detach(stats);
            VirtualStatsView.Clear();
            LocalizationFallbackPolicy.ResetForTests();
            LocalizationRuntime.ResetForTests();
            DspCore.ResetForTests();
        }
    }
}
