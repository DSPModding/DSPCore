using System.Collections.Generic;

namespace DSPCore;

/// <summary>向计算器提供单机稳态生产模型。 Exposes a steady-state model of one machine to calculators.</summary>
public interface IProductionProcess
{
    /// <summary>模组内稳定的过程标识。 Identifies this process within its mod.</summary>
    string ProcessId { get; }
    /// <summary>声明模组的 GUID。 Identifies the owning mod.</summary>
    string OwnerModGuid { get; }
    /// <summary>供计算器分组的类别。 Groups related processes in a calculator.</summary>
    string Category { get; }
    /// <summary>过程名的本地化键。 Gives the process name's localization key.</summary>
    string DisplayNameKey { get; }
    /// <summary>可选图标路径。 Supplies an optional icon path.</summary>
    string? IconPath { get; }
    /// <summary>可执行此过程的建筑物品 ID。 Lists the building item IDs that support this process.</summary>
    IReadOnlyList<int> MachineItemIds { get; }
    /// <summary>支持的生产机制。 Lists supported production mechanisms.</summary>
    ProductionMechanisms Mechanisms { get; }
    /// <summary>供计算器显示的可选参数。 Lists optional controls for the calculator.</summary>
    IReadOnlyList<ProductionParameterSpec> Parameters { get; }
    /// <summary>计算单机期望净流量，不推进模拟。 Computes expected net flows for one machine without advancing simulation.</summary>
    ProductionRateResult Evaluate(int machineItemId, in ProductionEvalContext context);
}

/// <summary>按需列出模组提供的生产过程。 Enumerates a mod's production processes on demand.</summary>
public interface IProductionProcessProvider
{
    /// <summary>返回当前过程集合。 Returns the current set of processes.</summary>
    IEnumerable<IProductionProcess> GetProcesses();
}
