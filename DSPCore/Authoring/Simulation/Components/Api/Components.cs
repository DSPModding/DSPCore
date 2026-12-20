using System;

namespace DSPCore;

/// <summary>
/// 实体组件能力的短入口。
/// Short entry point for entity component capabilities.
/// </summary>
public static class Components
{
    /// <summary>使用无参构造函数注册实体组件。Registers a component with a parameterless constructor.</summary>
    public static void Component<TComponent>(this ModContext mod, string componentId, int? itemId = null,
        int? modelIndex = null, Func<PrefabDesc, bool>? predicate = null)
        where TComponent : CoreFactoryComponent, new() =>
        mod.Component(componentId, static (_, _, _, _) => new TComponent(), itemId, modelIndex, predicate);

    /// <summary>用实体和预建筑上下文创建匹配的组件。Creates matching components with entity and prebuild context.</summary>
    public static void Component(this ModContext mod, string componentId,
        Func<PlanetFactory, int, PrefabDesc, int, CoreFactoryComponent> factory,
        int? itemId = null, int? modelIndex = null, Func<PrefabDesc, bool>? predicate = null) =>
        DspCore.Components.Register(new ComponentDescriptor(componentId, mod?.Guid ?? throw new ArgumentNullException(nameof(mod)),
            factory, itemId, modelIndex, predicate));

    /// <summary>按物品稳定键延迟匹配实体组件。Defers component matching until the stable item key resolves.</summary>
    public static void ComponentForItem<TComponent>(this ModContext mod, string componentId, string itemKeyOrQualifiedKey)
        where TComponent : CoreFactoryComponent, new()
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        ProtoBuilderResolutionRuntime.Defer(() =>
        {
            if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, mod.Guid, itemKeyOrQualifiedKey, out var itemId))
            {
                mod.Component<TComponent>(componentId, itemId: itemId);
            }
            else
            {
                DspCore.Logger?.LogWarning($"Component {componentId} could not resolve target item '{itemKeyOrQualifiedKey}'.");
            }
        });
    }

    /// <summary>
    /// 尝试获取指定实体上的组件实例。
    /// Tries to get a component instance on an entity.
    /// </summary>
    /// <typeparam name="T">组件类型。Component type.</typeparam>
    /// <param name="factory">星球工厂。Planet factory.</param>
    /// <param name="entityId">实体 ID。Entity ID.</param>
    /// <param name="component">组件实例。Component instance.</param>
    /// <returns>存在并类型匹配时返回 true。Returns true when present and type matched.</returns>
    public static bool TryGet<T>(PlanetFactory factory, int entityId, out T component)
        where T : CoreFactoryComponent
    {
        return EntityLifecycleRuntime.TryGet(factory, entityId, out component);
    }
}
