using System;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

public sealed partial class UIGame
{
    public UIResearchResultWindow? researchResultTip;
}

public sealed class UIResearchResultWindow : ManualBehaviour
{
    public bool inited;
    public Text? functionText;
    public Text? conclusionText;
    public RectTransform? windowTrans;
    public Image[]? itemIcons;
    public UIButton[]? itemButtons;
    private int techId;
    private float windowHeight = 0f;
    internal float WindowHeight => windowHeight;

    internal int TechIdForTests
    {
        get => techId;
        set => techId = value;
    }
}

public sealed class UIStatisticsWindow
{
    public bool isProductionTab;
    public bool isResearchTab;
    public int astroFilter;

    public void RefreshAstroBox() { }
    public void ValueToAstroBox() { }
    public void RefreshProductionExtraInfo() { }
    public void DetermineProductEntryList() { }
    public void AddProductStatGroup() { }
    public void AddTrafficFactoryStatGroup() { }
}

public sealed class UIProductEntry
{
    public void UpdateExtraProductTexts() { }
}

public sealed class UIStorageCountTip
{
    public void Refresh() { }
}

public sealed class AstroStorageStatPlan
{
    public int astroFilter;

    public void Import() { }
    public void TrackingTarget() { }
    public void CalculateExtraInfo() { }
    public void GetDetailedStorageCount() { }
}

public sealed class AstroItemProductionStatPlan
{
    public int astroFilter;

    public void Import() { }
    public void TrackingTarget() { }
    public void CalculateExtraInfo() { }
    public void CalculateFactoryStatGroup() { }
    public void GetItemsCyclicRefSpeed() { }
    public void GetGalacticTransportStorageCount() { }
    public void GetItemsStorageGroupCount() { }
    public void CalculateImportAndExport() { }
    public void CalculateTrafficDetail() { }
}

public sealed class UIChartAstroItemProduction
{
    public void SetTipFormatString() { }
}

public sealed class UIChartAstroStorage
{
    public void SetTipFormatString() { }
}

public sealed class UIReferenceSpeedTip
{
    public enum EItemCycle
    {
        Production,
        Consumption
    }

    public void SetTip() { }
    public void AddEntryData(int proto, float speed, bool inc, bool acc, bool offline) { }
}
