using System;

namespace DSPCore;

/// <summary>组合物品、模型和预制体条件，所有已设置条件都必须满足。Combines item, model and prefab filters, requiring all specified conditions to match.</summary>
public sealed class ComponentMatch
{
    internal ComponentMatch() { }

    /// <summary>限定建筑物品编号。Restricts the building item ID.</summary>
    public int? ItemId { get; set; }

    /// <summary>限定模型索引。Restricts the model index.</summary>
    public int? ModelIndex { get; set; }

    /// <summary>检查预制体描述。Tests the prefab descriptor.</summary>
    public Func<PrefabDesc, bool>? Predicate { get; set; }
}

public static partial class GameExtensions
{
    /// <summary>使用无参构造函数为匹配的实体注册组件。Registers a component with a parameterless constructor for matching entities.</summary>
    public static void RegisterComponent<TComponent>(this ModContext mod, string componentId, Action<ComponentMatch> match)
        where TComponent : CoreFactoryComponent, new() =>
        mod.RegisterComponent(componentId, match, static (_, _, _, _) => new TComponent());

    /// <summary>用实体和预建筑上下文创建匹配的组件。Creates matching components with entity and prebuild context.</summary>
    public static void RegisterComponent(this ModContext mod, string componentId, Action<ComponentMatch> match,
        Func<PlanetFactory, int, PrefabDesc, int, CoreFactoryComponent> factory)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (match == null) throw new ArgumentNullException(nameof(match));
        var filter = new ComponentMatch();
        match(filter);
        DspCore.Components.Register(new ComponentDescriptor(mod.LocalKey(componentId), mod.Guid, factory, filter.ItemId, filter.ModelIndex, filter.Predicate));
    }

    /// <summary>按物品稳定键延迟匹配实体组件。Defers component matching until the stable item key resolves.</summary>
    public static void RegisterComponentForItem<TComponent>(this ModContext mod, string componentId, string itemKeyOrQualifiedKey)
        where TComponent : CoreFactoryComponent, new()
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        ProtoBuilderResolutionRuntime.Defer(() =>
        {
            if (ProtoBuilderResolutionRuntime.TryResolveSymbolicId(ProtoKind.Item, mod.Guid, itemKeyOrQualifiedKey, out var itemId))
            {
                mod.RegisterComponent<TComponent>(componentId, match => match.ItemId = itemId);
            }
            else
            {
                DspCore.Logger?.LogWarning($"Component {componentId} could not resolve target item '{itemKeyOrQualifiedKey}'.");
            }
        });
    }

    /// <summary>按本模组的本地键查询实体组件。Looks up this mod's component by local key.</summary>
    public static bool TryGetComponent<T>(this ModContext mod, PlanetFactory factory, int entityId, string componentId, out T component) where T : CoreFactoryComponent =>
        EntityLifecycleRuntime.TryGet(factory, entityId, out component, (mod ?? throw new ArgumentNullException(nameof(mod))).LocalKey(componentId));

    /// <summary>尝试获取指定实体上的组件实例。Tries to get a component instance on an entity.</summary>
    public static bool TryGetComponent<T>(this PlanetFactory factory, int entityId, out T component) where T : CoreFactoryComponent =>
        EntityLifecycleRuntime.TryGet(factory, entityId, out component);
}
