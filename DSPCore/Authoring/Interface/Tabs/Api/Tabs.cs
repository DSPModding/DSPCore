using System;
using System.Collections.Generic;

namespace DSPCore;

public readonly partial record struct TabSlot
{
    /// <summary>
    /// 尝试获取已注册分页的槽位；短 ID 仅在唯一匹配时成功，跨模组重名时使用 <c>ownerModGuid:id</c> 唯一标识。
    /// Tries to get the slot assigned to a registered tab; a short id succeeds only when unique, and duplicated ids use the <c>ownerModGuid:id</c> unique identifier.
    /// </summary>
    public static bool TryGet(string id, out TabSlot slot)
    {
        return DspCore.Tabs.TryGetSlot(id, out slot);
    }
}

internal static class Tabs
{
    /// <summary>
    /// 获取所有分页，按排序值和 ID 排序。
    /// Gets all tabs ordered by sort order and id.
    /// </summary>
    internal static IReadOnlyList<CoreTabDescriptor> GetAll()
    {
        return DspCore.Tabs.GetAll();
    }
}

public static partial class ModExtensions
{
    /// <summary>
    /// 注册一个自定义分页并返回 TabSlot；<paramref name="titleKey"/> 走翻译表，<paramref name="iconIdOrAssetPath"/> 可为已注册图标 ID、原版 Unity 资源路径（如 <c>TechProto.IconPath</c>）、虚拟资源路径（如 <c>Assets/...</c>）或图片文件路径，标题与图标参数反序时会按图标引用自动纠正。
    /// Registers a custom tab and returns its TabSlot using a localization key and either a registered icon ID, a vanilla Unity resource path such as <c>TechProto.IconPath</c>, a virtual asset path such as <c>Assets/...</c>, or an image file path; swapped title and icon arguments are corrected when one side is an icon reference.
    /// </summary>
    public static TabSlot RegisterTab(this ModContext mod, string id, string titleKey, string iconIdOrAssetPath = "", int order = 0)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Tab id cannot be empty.", nameof(id));
        }

        if (titleKey == null)
        {
            throw new ArgumentNullException(nameof(titleKey));
        }

        if (iconIdOrAssetPath == null)
        {
            throw new ArgumentNullException(nameof(iconIdOrAssetPath));
        }

        var normalizedId = id.Trim();
        var title = titleKey;
        var iconOrPath = string.IsNullOrWhiteSpace(iconIdOrAssetPath) ? string.Empty : iconIdOrAssetPath.Trim();
        if (IsIconReference(title) && !IsIconReference(iconOrPath))
        {
            (title, iconOrPath) = (iconOrPath, title);
        }

        var iconId = iconOrPath;
        if (!string.IsNullOrWhiteSpace(iconOrPath) && !DspCore.Icons.TryGet(iconOrPath, out _))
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

        return DspCore.Tabs.AddTab(new CoreTabDescriptor(normalizedId, mod.Guid, title, iconId, order));
    }

    private static bool IsIconReference(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var text = value!;
        return DspCore.Icons.TryGet(text, out _) || IsVirtualIconPath(text) || IsFileIconPath(text);
    }

    private static bool IsVirtualIconPath(string value) =>
        value.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || VirtualIcons.TryGet(value, out _);

    private static bool IsFileIconPath(string value) =>
        value.IndexOf('/') >= 0 || value.IndexOf('\\') >= 0 || value.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
}
