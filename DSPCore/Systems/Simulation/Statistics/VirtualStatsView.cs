using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

// Only statistics methods see this dense projection. Never insert synthetic planets into the galaxy.
internal static class VirtualStatsView
{
    private const string NebulaPluginGuid = "dsp.nebula-multiplayer";
    private static readonly HashSet<int> projectedIds = new();
    private static readonly Dictionary<int, PlanetData> planets = new();
    private static readonly Dictionary<StarData, PlanetData[]> byStar = new();
    private static int revision = -1, realCount;
    private static int projectionLanguageId = int.MinValue;
    private static int projectionRevision = -1;
    private static UIComboBox? optionCombo;
    private static int optionLanguageId = int.MinValue;
    private static int optionRevision = -1;
    private static int optionStatsRevision = -1;
    private static FactoryProductionStat[] dense = Array.Empty<FactoryProductionStat>();
    private static Func<int>? externalFactoryCount;

    internal static void Clear()
    {
        revision = -1;
        projectionLanguageId = int.MinValue;
        projectionRevision = -1;
        optionCombo = null;
        projectedIds.Clear();
        optionLanguageId = int.MinValue;
        optionRevision = -1;
        optionStatsRevision = -1;
        planets.Clear();
        byStar.Clear();
        dense = Array.Empty<FactoryProductionStat>();
    }

    private static int RealCount(GameData data)
    {
        int count = externalFactoryCount != null && ReferenceEquals(data, GameMain.data)
            ? externalFactoryCount()
            : data.factoryCount;
        return count > 0 ? count : 0;
    }

    private static void Ensure()
    {
        var owner = VirtualStatsRuntime.Owner;
        if (owner == null || VirtualStatsRuntime.Active.Count == 0)
        {
            if (dense.Length != 0) Clear();
            return;
        }
        var data = owner.gameData;
        int currentRealCount = RealCount(data);
        var language = ResourceRegistry.ResolveCurrentLanguageId();
        var localizationRevision = DspCore.Resources.LocalizationRevision;
        if (revision == VirtualStatsRuntime.Revision && realCount == currentRealCount &&
            projectionLanguageId == language && projectionRevision == localizationRevision) return;
        planets.Clear();
        byStar.Clear();
        projectionLanguageId = language;
        projectionRevision = localizationRevision;
        realCount = currentRealCount;
        var pool = owner.production.factoryStatPool;
        int copyCount = Math.Min(realCount, pool.Length);
        dense = new FactoryProductionStat[realCount + VirtualStatsRuntime.Active.Count];
        Array.Copy(pool, dense, copyCount);
        var lists = new Dictionary<StarData, List<PlanetData>>();
        foreach (var entry in VirtualStatsRuntime.Active)
        {
            var star = data.galaxy!.stars![entry.Source.StarIndex];
            if (!lists.TryGetValue(star, out var list)) lists.Add(star, list = new List<PlanetData>(star.planets));
            int index = realCount + planets.Count;
            var displayName = ModResources.Translate(entry.Source.DisplayNameKey, fallback: entry.Source.DisplayNameKey);
            var planet = new PlanetData { id = entry.Id, star = star, name = displayName, factoryIndex = index };
            dense[index] = entry.Production;
            planets.Add(entry.Id, planet);
            list.Add(planet);
        }
        foreach (var pair in lists) byStar.Add(pair.Key, pair.Value.ToArray());
        revision = VirtualStatsRuntime.Revision;
    }

    private static FactoryProductionStat[] Pool(ProductionStatistics stats)
    {
        Ensure();
        return dense.Length == 0 ? stats.factoryStatPool : dense;
    }

    private static PlanetData Planet(GalaxyData galaxy, int id)
    {
        if (id < 1000000000) return galaxy.PlanetById(id)!;
        Ensure();
        return planets.TryGetValue(id, out var planet) ? planet : null!;
    }

    private static PlanetData[] Planets(StarData star)
    {
        Ensure();
        return byStar.TryGetValue(star, out var list) ? list : star.planets;
    }

    private static int PlanetCount(StarData star)
    {
        Ensure();
        return byStar.TryGetValue(star, out var list) ? list.Length : star.planetCount;
    }
    private static bool HasFactory(PlanetData planet) => planet.factory != null || VirtualStatsRuntime.ById.ContainsKey(planet.id);
    private static bool VirtualHasFactory(PlanetData planet, bool baseHasFactory) => baseHasFactory || (planet != null && VirtualStatsRuntime.ById.ContainsKey(planet.id));
    private static int VirtualFactoryIndex(PlanetData planet, int baseIndex) => planet != null && planet.id >= 1000000000 ? planet.factoryIndex : baseIndex;
    private static int ViewPhysical(int index)
    {
        var owner = VirtualStatsRuntime.Owner;
        if (owner == null || VirtualStatsRuntime.Active.Count == 0) return index;
        int offset = index - RealCount(owner.gameData);
        return (uint)offset < VirtualStatsRuntime.Active.Count ? VirtualStatsRuntime.Start + offset : index;
    }
    private static int Physical(PlanetData planet) => ViewPhysical(planet.factoryIndex);
    private static bool Supports(UIStatisticsWindow window) => window.isProductionTab || window.isResearchTab;
    private static int ViewCount(GameData data) => RealCount(data) + VirtualStatsRuntime.Active.Count;
    private static int CountFromBase(int baseCount) => baseCount + VirtualStatsRuntime.Active.Count;
    private static int WindowCount(GameData data, UIStatisticsWindow window) => Supports(window) ? ViewCount(data) : RealCount(data);
    private static int WindowCountFromBase(int baseCount, UIStatisticsWindow window) => Supports(window) ? baseCount + VirtualStatsRuntime.Active.Count : baseCount;
    private static PlanetData[] WindowPlanets(StarData star, UIStatisticsWindow window) => Supports(window) ? Planets(star) : star.planets;
    private static int WindowPlanetCount(StarData star, UIStatisticsWindow window) => Supports(window) ? PlanetCount(star) : star.planetCount;

    private static bool IsNebulaStatsHelper(MethodInfo method) =>
        method.IsStatic && method.DeclaringType?.FullName is
            "NebulaPatcher.Patches.Transpilers.UIStatisticsWindow_Transpiler" or
            "NebulaPatcher.Patches.Transpilers.UIProductEntry_Transpiler";

    private static void TryBindExternalFactoryCount(MethodInfo method)
    {
        if (externalFactoryCount != null) return;
        if (method.ReturnType == typeof(int) && method.GetParameters().Length == 0)
            externalFactoryCount = (Func<int>)Delegate.CreateDelegate(typeof(Func<int>), method);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(UIStatisticsWindow), nameof(UIStatisticsWindow.RefreshAstroBox))]
    private static void Filter(UIStatisticsWindow __instance)
    {
        if (Supports(__instance) && VirtualStatsRuntime.Active.Count > 0) Ensure();
        if (__instance.astroFilter >= 1000000000 && (!Supports(__instance) || !VirtualStatsRuntime.ById.ContainsKey(__instance.astroFilter)))
            __instance.astroFilter = -1;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(UIStatisticsWindow), nameof(UIStatisticsWindow.ValueToAstroBox))]
    private static void Options(UIStatisticsWindow __instance, UIComboBox ___astroBox)
    {
        if (!Supports(__instance) || VirtualStatsRuntime.Active.Count == 0) return;
        Ensure();
        var items = ___astroBox.Items;
        var itemsData = ___astroBox.ItemsData;
        var language = ResourceRegistry.ResolveCurrentLanguageId();
        var localizationRevision = DspCore.Resources.LocalizationRevision;
        var statsRevision = VirtualStatsRuntime.Revision;
        if (items.Count != itemsData.Count) return;
        if (ReferenceEquals(optionCombo, ___astroBox) && optionLanguageId == language &&
            optionRevision == localizationRevision && optionStatsRevision == statsRevision &&
            itemsData.Count > 0 && planets.ContainsKey(itemsData[itemsData.Count - 1])) return;

        // Other mods can append their own filters, including high IDs. Only replace our entries.
        for (int i = itemsData.Count - 1; i >= 0; i--)
        {
            if (!planets.ContainsKey(itemsData[i]) &&
                (!ReferenceEquals(optionCombo, ___astroBox) || !projectedIds.Contains(itemsData[i]))) continue;
            itemsData.RemoveAt(i);
            items.RemoveAt(i);
        }
        projectedIds.Clear();
        foreach (var pair in planets)
        {
            projectedIds.Add(pair.Key);
            items.Add(FormatPlanetLabel(pair.Value));
            itemsData.Add(pair.Key);
        }
        MarkOptionProjection(___astroBox, language, localizationRevision, statsRevision);
    }

    private static string FormatPlanetLabel(PlanetData planet) =>
        planet.star.displayName + " · " + planet.displayName;

    private static void MarkOptionProjection(UIComboBox combo, int language, int localizationRevision, int statsRevision)
    {
        optionCombo = combo;
        optionLanguageId = language;
        optionRevision = localizationRevision;
        optionStatsRevision = statsRevision;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AstroItemProductionStatPlan), nameof(AstroItemProductionStatPlan.Import))]
    private static void LoadProduction(AstroItemProductionStatPlan __instance) => ValidateFilter(ref __instance.astroFilter);
    [HarmonyPostfix, HarmonyPatch(typeof(AstroStorageStatPlan), nameof(AstroStorageStatPlan.Import))]
    private static void LoadStorage(AstroStorageStatPlan __instance) => ValidateFilter(ref __instance.astroFilter);

    private static void ValidateFilter(ref int id)
    {
        id = AvailableFilter(id);
    }

    // An open window or chart can still hold a removed source until its next filter refresh.
    private static int AvailableFilter(int id) => id >= 1000000000 && !VirtualStatsRuntime.ById.ContainsKey(id) ? -1 : id;

    // A tracking warning must point at an actual astro, even when its chart selects a virtual factory.
    private static int TrackingId(int filter) => VirtualStatsRuntime.ById.TryGetValue(filter, out var entry)
        ? (entry.Source.StarIndex + 1) * 100 : AvailableFilter(filter);

    [HarmonyTranspiler, HarmonyPatch(typeof(AstroItemProductionStatPlan), nameof(AstroItemProductionStatPlan.TrackingTarget))]
    private static IEnumerable<CodeInstruction> TrackProduction(IEnumerable<CodeInstruction> instructions) => Track(instructions);
    [HarmonyTranspiler, HarmonyPatch(typeof(AstroStorageStatPlan), nameof(AstroStorageStatPlan.TrackingTarget))]
    private static IEnumerable<CodeInstruction> TrackStorage(IEnumerable<CodeInstruction> instructions) => Track(instructions);

    private static IEnumerable<CodeInstruction> Track(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var i in instructions)
        {
            yield return i;
            if (i.opcode == OpCodes.Ldfld && i.operand is FieldInfo { Name: "astroFilter" })
                yield return CodeInstruction.Call(typeof(VirtualStatsView), nameof(TrackingId));
        }
    }

    // Vanilla extra-info scans real factory systems. Virtual sources supply these values directly.
    private static bool Extra(int filter)
    {
        VirtualStatsRuntime.Refresh();
        return filter < 1000000000;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(UIStatisticsWindow), nameof(UIStatisticsWindow.RefreshProductionExtraInfo))]
    private static bool ExtraWindow(UIStatisticsWindow __instance) => Extra(__instance.astroFilter);
    [HarmonyPrefix, HarmonyPatch(typeof(AstroStorageStatPlan), nameof(AstroStorageStatPlan.CalculateExtraInfo))]
    private static bool ExtraStorage(AstroStorageStatPlan __instance) => Extra(__instance.astroFilter);
    [HarmonyPrefix, HarmonyPatch(typeof(AstroItemProductionStatPlan), nameof(AstroItemProductionStatPlan.CalculateExtraInfo))]
    private static bool ExtraProduction(AstroItemProductionStatPlan __instance) => Extra(__instance.astroFilter);

    private static bool HasSinglePlanetParameter(MethodInfo method)
    {
        var parameters = method.GetParameters();
        return parameters.Length == 1 && parameters[0].ParameterType == typeof(PlanetData);
    }

    [HarmonyPatch, HarmonyAfter(NebulaPluginGuid)]
    internal static class Projection
    {
        internal static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(UIStatisticsWindow), nameof(UIStatisticsWindow.DetermineProductEntryList)) ?? throw new MissingMethodException();
            yield return AccessTools.Method(typeof(UIProductEntry), nameof(UIProductEntry.UpdateExtraProductTexts)) ?? throw new MissingMethodException();
            yield return AccessTools.Method(typeof(UIStorageCountTip), nameof(UIStorageCountTip.Refresh)) ?? throw new MissingMethodException();
            yield return AccessTools.Method(typeof(AstroStorageStatPlan), nameof(AstroStorageStatPlan.GetDetailedStorageCount)) ?? throw new MissingMethodException();
            yield return AccessTools.Method(typeof(UIChartAstroItemProduction), nameof(UIChartAstroItemProduction.SetTipFormatString)) ?? throw new MissingMethodException();
            yield return AccessTools.Method(typeof(UIChartAstroStorage), nameof(UIChartAstroStorage.SetTipFormatString)) ?? throw new MissingMethodException();
            foreach (var name in new[] { "CalculateFactoryStatGroup", nameof(AstroItemProductionStatPlan.GetItemsCyclicRefSpeed),
                nameof(AstroItemProductionStatPlan.GetGalacticTransportStorageCount), nameof(AstroItemProductionStatPlan.GetItemsStorageGroupCount),
                nameof(AstroItemProductionStatPlan.CalculateImportAndExport), nameof(AstroItemProductionStatPlan.CalculateTrafficDetail) })
                yield return AccessTools.Method(typeof(AstroItemProductionStatPlan), name) ?? throw new MissingMethodException();
        }

        [HarmonyAfter(NebulaPluginGuid)]
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            bool window = __originalMethod.DeclaringType == typeof(UIStatisticsWindow);
            bool traffic = __originalMethod.Name == nameof(AstroItemProductionStatPlan.CalculateImportAndExport) ||
                __originalMethod.Name == nameof(AstroItemProductionStatPlan.CalculateTrafficDetail);
            foreach (var i in instructions)
            {
                string? replace = null;
                if (i.opcode == OpCodes.Ldfld && i.operand is FieldInfo field)
                {
                    if (field.Name == nameof(UIStatisticsWindow.astroFilter) && field.DeclaringType != typeof(UIStorageCountTip))
                    {
                        yield return i;
                        yield return CodeInstruction.Call(typeof(VirtualStatsView), nameof(AvailableFilter));
                        continue;
                    }
                    if (field.DeclaringType == typeof(GameData) && field.Name == nameof(GameData.factoryCount))
                        replace = window ? nameof(WindowCount) : nameof(ViewCount);
                    if (field.DeclaringType == typeof(StarData) && field.Name == nameof(StarData.planets)) replace = window ? nameof(WindowPlanets) : nameof(Planets);
                    if (field.DeclaringType == typeof(StarData) && field.Name == nameof(StarData.planetCount)) replace = window ? nameof(WindowPlanetCount) : nameof(PlanetCount);
                    if (field.DeclaringType == typeof(PlanetData) && field.Name == nameof(PlanetData.factory)) replace = nameof(HasFactory);
                    if (traffic && field.DeclaringType == typeof(PlanetData) && field.Name == nameof(PlanetData.factoryIndex)) replace = nameof(Physical);
                    if (field.DeclaringType == typeof(ProductionStatistics) && field.Name == nameof(ProductionStatistics.factoryStatPool)) replace = nameof(Pool);
                }
                if (i.operand is MethodInfo method)
                {
                    if (i.opcode == OpCodes.Call && IsNebulaStatsHelper(method))
                    {
                        if (method.Name == "GetFactoryCount" && method.ReturnType == typeof(int) && method.GetParameters().Length == 0)
                        {
                            TryBindExternalFactoryCount(method);
                            yield return i;
                            if (window)
                            {
                                yield return new CodeInstruction(OpCodes.Ldarg_0);
                                yield return CodeInstruction.Call(typeof(VirtualStatsView), nameof(WindowCountFromBase));
                            }
                            else
                            {
                                yield return CodeInstruction.Call(typeof(VirtualStatsView), nameof(CountFromBase));
                            }
                            continue;
                        }
                        if (method.Name == "GetFactoryIndex" && method.ReturnType == typeof(int) && HasSinglePlanetParameter(method))
                        {
                            yield return new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(i);
                            yield return i;
                            yield return CodeInstruction.Call(typeof(VirtualStatsView), nameof(VirtualFactoryIndex));
                            continue;
                        }
                        if (method.Name == "HasFactory" && method.ReturnType == typeof(bool) && HasSinglePlanetParameter(method))
                        {
                            yield return new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(i);
                            yield return i;
                            yield return CodeInstruction.Call(typeof(VirtualStatsView), nameof(VirtualHasFactory));
                            continue;
                        }
                    }
                    if (method.DeclaringType == typeof(GalaxyData) && method.Name == nameof(GalaxyData.PlanetById)) replace = nameof(Planet);
                    if (method.DeclaringType == typeof(UIStatisticsWindow) && (method.Name == nameof(UIStatisticsWindow.AddProductStatGroup) || method.Name == nameof(UIStatisticsWindow.AddTrafficFactoryStatGroup)) ||
                        method.DeclaringType == typeof(AstroItemProductionStatPlan) && method.Name == "AddFactoryStatGroup")
                        yield return CodeInstruction.Call(typeof(VirtualStatsView), nameof(ViewPhysical)).MoveLabelsFrom(i);
                }
                if (replace != null)
                {
                    if (replace.StartsWith("Window", StringComparison.Ordinal)) yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(i);
                    i.opcode = OpCodes.Call;
                    i.operand = AccessTools.Method(typeof(VirtualStatsView), replace);
                }
                yield return i;
            }
        }
    }

    private delegate void AddSpeed(UIReferenceSpeedTip tip, int proto, float speed, bool inc, bool acc, bool offline);
    private static readonly AddSpeed addSpeed = (AddSpeed)Delegate.CreateDelegate(typeof(AddSpeed), AccessTools.Method(typeof(UIReferenceSpeedTip), "AddEntryData") ?? throw new MissingMethodException("UIReferenceSpeedTip.AddEntryData"));

    [HarmonyTranspiler, HarmonyPatch(typeof(UIReferenceSpeedTip), nameof(UIReferenceSpeedTip.SetTip))]
    private static IEnumerable<CodeInstruction> Tip(IEnumerable<CodeInstruction> instructions)
    {
        int hits = 0;
        foreach (var i in instructions)
        {
            yield return i;
            if (i.opcode != OpCodes.Ldfld || i.operand is not FieldInfo { Name: "dataArray" }) continue;
            hits++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Ldarg_2);
            yield return new CodeInstruction(OpCodes.Ldarg_3);
            yield return CodeInstruction.Call(typeof(VirtualStatsView), nameof(AddSpeeds));
        }
        if (hits != 1) throw new InvalidOperationException("Unexpected reference speed table");
    }

    private static void AddSpeeds(UIReferenceSpeedTip tip, int item, int filter, UIReferenceSpeedTip.EItemCycle cycle)
    {
        foreach (var entry in VirtualStatsRuntime.CallbackEntries)
        {
            if (entry.Released) continue;
            if (filter != 0 && filter != entry.Id && filter != (entry.Source.StarIndex + 1) * 100) continue;
            var callback = cycle == UIReferenceSpeedTip.EItemCycle.Production ? entry.Source.GetReferenceSpeed : entry.Source.GetConsumeReferenceSpeed;
            float value;
            try { value = VirtualStatsRuntime.SanitizeReferenceSpeed(callback?.Invoke(item) ?? 0); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(entry.Source.OwnerModGuid, ex);
                continue;
            }
            if (entry.Released) continue;
            int facility = entry.Source.FacilityItemId > 0 ? entry.Source.FacilityItemId : item;
            if (value > 0 && (uint)facility < 12000) addSpeed(tip, facility, value, false, false, false);
        }
    }
}
