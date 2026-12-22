using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 跨模组零引用互操作、服务发现与事件总线的短入口。
/// Short entry point for zero-reference cross-mod interop, service discovery, and topic events.
/// </summary>
public static class Interop
{
    /// <summary>检查目标插件是否已加载并满足最低版本。Checks whether the target plugin is loaded and meets the minimum version.</summary>
    public static bool PluginLoaded(string pluginGuid, string? minimumVersion = null) =>
        PatchConditions.PluginLoaded(pluginGuid, minimumVersion);

    /// <summary>用本模组的 GUID 限定本地命令名或主题名。Qualifies a local command or topic name with this mod's GUID.</summary>
    private static string LocalId(ModContext mod, string localName)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(localName) || localName.IndexOf(':') >= 0)
            throw new ArgumentException("Expected a local interop name without a GUID prefix.", nameof(localName));
        var name = localName.Trim();
        if (mod.InteropNames.TryGetValue(name, out var fullId)) return fullId;
        return mod.InteropNames.GetOrAdd(name, mod.Guid + ":" + name);
    }

    private static string TopicId(ModContext mod, string topic) =>
        topic?.IndexOf(':') >= 0 ? topic : LocalId(mod, topic!);

    /// <summary>
    /// 发布一个可供其他模组查询的服务实例。
    /// Publishes a service instance that other mods can query.
    /// </summary>
    public static void PublishService<TService>(this ModContext mod, TService service, string? serviceId = null)
        where TService : class
    {
        DspCore.Interop.PublishService((mod ?? throw new ArgumentNullException(nameof(mod))).Guid, service, serviceId == null ? null : LocalId(mod, serviceId));
    }

    /// <summary>
    /// 尝试获取一个已发布的跨模组服务实例。
    /// Tries to get a published cross-mod service instance.
    /// </summary>
    public static bool TryGetService<TService>(out TService service, string? serviceId = null)
        where TService : class
    {
        return DspCore.Interop.TryGetService(out service, serviceId);
    }

    /// <summary>
    /// 注册一个带参数和返回值的零引用命名命令。
    /// Registers a zero-reference named command with an argument and a return value.
    /// </summary>
    public static void RegisterCommand<TArg, TResult>(this ModContext mod, string commandId, Func<TArg, TResult> handler, string? description = null)
    {
        DspCore.Interop.RegisterCommand(LocalId(mod, commandId), mod.Guid, handler, description);
    }

    /// <summary>
    /// 注册一个带参数无返回值的零引用命名命令。
    /// Registers a zero-reference named command with an argument and no return value.
    /// </summary>
    public static void RegisterCommand<TArg>(this ModContext mod, string commandId, Action<TArg> handler, string? description = null)
    {
        DspCore.Interop.RegisterCommand(LocalId(mod, commandId), mod.Guid, handler, description);
    }

    /// <summary>
    /// 注册一个无参数的零引用命名命令。
    /// Registers a parameterless zero-reference named command.
    /// </summary>
    public static void RegisterCommand(this ModContext mod, string commandId, Action handler, string? description = null)
    {
        DspCore.Interop.RegisterCommand(LocalId(mod, commandId), mod.Guid, handler, description);
    }

    /// <summary>
    /// 检查指定命名命令是否已注册。
    /// Checks whether a named command is registered.
    /// </summary>
    public static bool HasCommand(string commandId)
    {
        return DspCore.Interop.HasCommand(commandId);
    }

    /// <summary>
    /// 尝试调用带参数和返回值的跨模组命名命令。
    /// Tries to invoke a cross-mod named command with an argument and a return value.
    /// </summary>
    public static bool TryInvoke<TArg, TResult>(string commandId, TArg arg, out TResult result)
    {
        return DspCore.Interop.TryInvoke(commandId, arg, out result);
    }

    /// <summary>
    /// 尝试调用带参数无返回值的跨模组命名命令。
    /// Tries to invoke a cross-mod named command with an argument.
    /// </summary>
    public static bool TryInvoke<TArg>(string commandId, TArg arg)
    {
        return DspCore.Interop.TryInvoke(commandId, arg);
    }

    /// <summary>
    /// 尝试调用无参数的跨模组命名命令。
    /// Tries to invoke a parameterless cross-mod named command.
    /// </summary>
    public static bool TryInvoke(string commandId)
    {
        return DspCore.Interop.TryInvoke(commandId);
    }

    /// <summary>
    /// 订阅带负载的跨模组事件主题。
    /// Subscribes to a cross-mod event topic with a typed payload.
    /// </summary>
    public static IDisposable Subscribe<TPayload>(this ModContext mod, string topic, Action<TPayload> handler)
    {
        return DspCore.Interop.Subscribe(TopicId(mod, topic), (mod ?? throw new ArgumentNullException(nameof(mod))).Guid, handler);
    }

    /// <summary>
    /// 订阅无负载的跨模组事件主题。
    /// Subscribes to a cross-mod event topic without a payload.
    /// </summary>
    public static IDisposable Subscribe(this ModContext mod, string topic, Action handler)
    {
        return DspCore.Interop.Subscribe(TopicId(mod, topic), (mod ?? throw new ArgumentNullException(nameof(mod))).Guid, handler);
    }

    /// <summary>
    /// 发布带负载的跨模组事件。
    /// Publishes a cross-mod event with a payload.
    /// </summary>
    public static int Publish<TPayload>(this ModContext mod, string topic, TPayload payload)
    {
        return DspCore.Interop.Publish(LocalId(mod, topic), payload);
    }

    /// <summary>
    /// 发布无负载的跨模组事件。
    /// Publishes a payloadless cross-mod event.
    /// </summary>
    public static int Publish(this ModContext mod, string topic)
    {
        return DspCore.Interop.Publish(LocalId(mod, topic));
    }

    /// <summary>
    /// 获取已发布的跨模组服务元信息快照。
    /// Gets a snapshot of published cross-mod service metadata.
    /// </summary>
    internal static IReadOnlyList<InteropServiceInfo> GetServices()
    {
        return DspCore.Interop.GetServices();
    }

    /// <summary>
    /// 获取已注册的跨模组命令元信息快照。
    /// Gets a snapshot of registered cross-mod command metadata.
    /// </summary>
    internal static IReadOnlyList<InteropCommandInfo> GetCommands()
    {
        return DspCore.Interop.GetCommands();
    }
}

public sealed partial class ModContext
{
    internal readonly ConcurrentDictionary<string, string> InteropNames = new(StringComparer.Ordinal);
}
