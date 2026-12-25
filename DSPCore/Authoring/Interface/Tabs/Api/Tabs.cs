using System;
using System.Collections.Generic;

namespace DSPCore;

public readonly partial record struct TabSlot
{
    /// <summary>
    /// 按限定键查询已登记的分页，短键只在全局唯一时匹配。
    /// Looks up a registered tab by qualified key and accepts a short key only when globally unique.
    /// </summary>
    /// <param name="id">其他模组的 <c>ownerModGuid:id</c> 或唯一短键。Another mod's <c>ownerModGuid:id</c> or a unique short key.</param>
    /// <param name="slot">本次运行的槽位，查找失败时为默认值。The current slot or the default value on failure.</param>
    /// <returns>找到唯一匹配时返回真。Returns true for a unique match.</returns>
    public static bool TryGet(string id, out TabSlot slot)
    {
        return DspCore.Tabs.TryGetSlot(id, out slot);
    }
}

internal static class Tabs
{
    /// <summary>
    /// 获取所有分页，按首次注册顺序排列。
    /// Gets all tabs in first registration order.
    /// </summary>
    internal static IReadOnlyList<CoreTabDescriptor> GetAll()
    {
        return DspCore.Tabs.GetAll();
    }
}

public static partial class ModExtensions
{
    /// <summary>
    /// 注册自定义分页，同一模组重复使用本地键时更新标题和图标并保留槽位与顺序。
    /// Registers a tab or updates its title and icon in place when the same mod reuses a local key.
    /// </summary>
    /// <param name="mod">已绑定的模组。The bound mod.</param>
    /// <param name="id">非空且不含冒号的稳定本地键。A nonblank stable local key without a colon.</param>
    /// <param name="titleKey">分页标题翻译键。The title localization key.</param>
    /// <param name="iconPath">可省略，可传 <c>TechProto.IconPath</c>、挂载路径或资源根下的 PNG。Optional vanilla <c>TechProto.IconPath</c>, mounted path or PNG relative to the resource root.</param>
    /// <returns>本次运行中供 <c>tab.GridIndex(row, index)</c> 使用的槽位。The current slot for <c>tab.GridIndex(row, index)</c>.</returns>
    public static TabSlot RegisterTab(this ModContext mod, string id, string titleKey, string iconPath = "")
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        var normalizedId = TabRegistry.NormalizeLocalId(id);
        if (titleKey == null)
        {
            throw new ArgumentNullException(nameof(titleKey));
        }

        if (iconPath == null)
        {
            throw new ArgumentNullException(nameof(iconPath));
        }

        var iconOrPath = iconPath.Trim();
        var iconId = iconOrPath;
        if (iconOrPath.Length != 0 && !DspCore.Icons.TryGet(iconOrPath, out _))
        {
            if (IsVirtualIconPath(iconOrPath))
            {
                iconId = mod.Guid + ".icon.tab." + normalizedId;
                DspCore.Icons.Register(new IconDescriptor(iconId, mod.Guid, iconOrPath) { VirtualPath = iconOrPath });
            }
            else if (IsFileIconPath(iconOrPath))
            {
                iconId = mod.Guid + ".icon.tab." + normalizedId;
                mod.Resources.Icon(iconId, iconOrPath);
            }
        }

        return DspCore.Tabs.AddTab(new CoreTabDescriptor(normalizedId, mod.Guid, titleKey, iconId));
    }

    private static bool IsVirtualIconPath(string value) =>
        value.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || VirtualIcons.TryGet(value, out _);

    private static bool IsFileIconPath(string value) =>
        value.IndexOf('/') >= 0 || value.IndexOf('\\') >= 0 || value.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
}
