using System;

namespace DSPCore;

/// <summary>为实现 IProductionProcess 的派生类提供绑定模组的身份。Supplies the bound owner to derived classes implementing IProductionProcess.</summary>
public abstract class ModProductionProcess(ModContext mod)
{
    /// <summary>取得注册该生产过程的模组标识。Identifies the mod registering this process.</summary>
    public string OwnerModGuid { get; } = mod?.Guid ?? throw new ArgumentNullException(nameof(mod));
}
