using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DSPCore;

/// <summary>
/// 描述一条跨模组注册的服务元信息。
/// Describes metadata for a registered cross-mod service.
/// </summary>
internal sealed record InteropServiceInfo
{
    internal InteropServiceInfo(string ServiceId, string OwnerModGuid, Type ServiceType)
    {
        this.ServiceId = ServiceId;
        this.OwnerModGuid = OwnerModGuid;
        this.ServiceType = ServiceType;
    }

    /// <summary>服务标识。Service identifier.</summary>
    public string ServiceId { get; }

    /// <summary>提供方模组 GUID。Provider mod GUID.</summary>
    public string OwnerModGuid { get; }

    /// <summary>服务接口或实例类型。Service interface or instance type.</summary>
    public Type ServiceType { get; }
}

/// <summary>
/// 描述一条跨模组命名命令元信息。
/// Describes metadata for a registered cross-mod named command.
/// </summary>
internal sealed record InteropCommandInfo
{
    internal InteropCommandInfo(string CommandId, string OwnerModGuid, string? Description)
    {
        this.CommandId = CommandId;
        this.OwnerModGuid = OwnerModGuid;
        this.Description = Description;
    }

    /// <summary>命令标识。Command identifier.</summary>
    public string CommandId { get; }

    /// <summary>提供方模组 GUID。Provider mod GUID.</summary>
    public string OwnerModGuid { get; }

    /// <summary>可选说明。Optional description.</summary>
    public string? Description { get; }
}

/// <summary>
/// 管理跨模组零 DLL 引用互操作：服务发现、命名命令（RPC）与主题事件总线。
/// Manages zero-DLL-reference cross-mod interop: service discovery, named commands (RPC), and topic event bus.
/// </summary>
internal sealed class InteropRegistry
{
    private readonly object subscriptionWriteLock = new();
    private readonly ConcurrentDictionary<string, ServiceEntry> services = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, CommandEntry> commands = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SubscriptionEntry[]> subscriptions = new(StringComparer.Ordinal);

    /// <summary>
    /// 发布一个可供其他模组查询的服务实例。
    /// Publishes a service instance that other mods can query.
    /// </summary>
    /// <typeparam name="TService">服务接口或类型。Service interface or type.</typeparam>
    /// <param name="ownerModGuid">提供方模组 GUID。Provider mod GUID.</param>
    /// <param name="service">服务实例。Service instance.</param>
    /// <param name="serviceId">可选服务 ID；省略时使用类型全名。Optional service ID; defaults to the type full name.</param>
    public void PublishService<TService>(string ownerModGuid, TService service, string? serviceId = null)
        where TService : class
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Owner mod GUID is required.", nameof(ownerModGuid));
        }

        if (service == null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        var id = ResolveServiceId(typeof(TService), serviceId);
        services[id] = new ServiceEntry(id, ownerModGuid.Trim(), typeof(TService), service);
    }

    /// <summary>
    /// 尝试获取一个已发布的跨模组服务实例。
    /// Tries to get a published cross-mod service instance.
    /// </summary>
    /// <typeparam name="TService">服务接口或类型。Service interface or type.</typeparam>
    /// <param name="service">返回的服务实例。Returned service instance.</param>
    /// <param name="serviceId">可选服务 ID；省略时使用类型全名。Optional service ID; defaults to the type full name.</param>
    /// <returns>找到兼容服务时返回 true。Returns true when a compatible service is found.</returns>
    public bool TryGetService<TService>(out TService service, string? serviceId = null)
        where TService : class
    {
        var id = ResolveServiceId(typeof(TService), serviceId);
        if (services.TryGetValue(id, out var entry) && entry.Instance is TService typed)
        {
            service = typed;
            return true;
        }

        service = null!;
        return false;
    }

    /// <summary>
    /// 注册一个带参数和返回值的零引用命名命令。
    /// Registers a zero-reference named command with an argument and a return value.
    /// </summary>
    /// <typeparam name="TArg">参数类型。Argument type.</typeparam>
    /// <typeparam name="TResult">返回值类型。Return type.</typeparam>
    /// <param name="commandId">命令 ID（建议 modGuid:command）。Command ID (recommended: modGuid:command).</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="handler">命令处理器。Command handler.</param>
    /// <param name="description">可选说明。Optional description.</param>
    public void RegisterCommand<TArg, TResult>(string commandId, string ownerModGuid, Func<TArg, TResult> handler, string? description = null)
    {
        ValidateCommandRegistration(commandId, ownerModGuid, handler);
        var normalizedId = commandId.Trim();
        commands[normalizedId] = new CommandEntry(
            normalizedId,
            ownerModGuid.Trim(),
            description,
            handler,
            typeof(TArg),
            typeof(TResult));
    }

    /// <summary>
    /// 注册一个带参数无返回值的零引用命名命令。
    /// Registers a zero-reference named command with an argument and no return value.
    /// </summary>
    /// <typeparam name="TArg">参数类型。Argument type.</typeparam>
    /// <param name="commandId">命令 ID。Command ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="handler">命令处理器。Command handler.</param>
    /// <param name="description">可选说明。Optional description.</param>
    public void RegisterCommand<TArg>(string commandId, string ownerModGuid, Action<TArg> handler, string? description = null)
    {
        ValidateCommandRegistration(commandId, ownerModGuid, handler);
        var normalizedId = commandId.Trim();
        commands[normalizedId] = new CommandEntry(
            normalizedId,
            ownerModGuid.Trim(),
            description,
            handler,
            typeof(TArg),
            typeof(void));
    }

    /// <summary>
    /// 注册一个无参数无返回值的零引用命名命令。
    /// Registers a zero-reference parameterless named command.
    /// </summary>
    /// <param name="commandId">命令 ID。Command ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="handler">命令处理器。Command handler.</param>
    /// <param name="description">可选说明。Optional description.</param>
    public void RegisterCommand(string commandId, string ownerModGuid, Action handler, string? description = null)
    {
        ValidateCommandRegistration(commandId, ownerModGuid, handler);
        var normalizedId = commandId.Trim();
        commands[normalizedId] = new CommandEntry(
            normalizedId,
            ownerModGuid.Trim(),
            description,
            handler,
            typeof(void),
            typeof(void));
    }

    /// <summary>
    /// 检查指定命名命令是否已注册。
    /// Checks whether a named command is registered.
    /// </summary>
    /// <param name="commandId">命令 ID。Command ID.</param>
    /// <returns>存在时返回 true。Returns true when registered.</returns>
    public bool HasCommand(string commandId)
    {
        if (string.IsNullOrWhiteSpace(commandId))
        {
            return false;
        }

        return commands.ContainsKey(commandId.Trim());
    }

    private static bool Accepts<T>(Type declared, T argument) =>
        declared == typeof(T) || declared.IsAssignableFrom(typeof(T)) ||
        (argument != null && declared.IsInstanceOfType(argument));

    /// <summary>
    /// 尝试调用带参数和返回值的跨模组命名命令。
    /// Tries to invoke a cross-mod named command with an argument and a return value.
    /// </summary>
    /// <typeparam name="TArg">参数类型。Argument type.</typeparam>
    /// <typeparam name="TResult">返回值类型。Return type.</typeparam>
    /// <param name="commandId">命令 ID。Command ID.</param>
    /// <param name="arg">调用参数。Call argument.</param>
    /// <param name="result">返回值。Return value.</param>
    /// <returns>命令存在且成功执行时返回 true。Returns true when the command exists and succeeds.</returns>
    public bool TryInvoke<TArg, TResult>(string commandId, TArg arg, out TResult result)
    {
        result = default!;
        if (!TryGetCommand(commandId, out var entry) || entry.ReturnType == typeof(void) ||
            !typeof(TResult).IsAssignableFrom(entry.ReturnType) || !Accepts(entry.ArgType, arg))
        {
            return false;
        }

        try
        {
            if (entry.Handler is Func<TArg, TResult> typedFunc)
            {
                result = typedFunc(arg);
                return true;
            }

            if (entry.ArgType != typeof(void))
            {
                var raw = entry.Handler.DynamicInvoke(arg);
                if (raw is TResult castResult)
                {
                    result = castResult;
                    return true;
                }

                if (raw == null && (!typeof(TResult).IsValueType || Nullable.GetUnderlyingType(typeof(TResult)) != null))
                {
                    result = default!;
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            var inner = ex is System.Reflection.TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
            DspCore.Errors.ReportException(entry.OwnerModGuid, inner, new ErrorDiagnosticContext(Note: $"Interop command failed: {entry.CommandId}"));
            DspCore.Logger?.LogError($"DSPCore interop command {entry.CommandId} failed: {inner}");
        }

        return false;
    }

    /// <summary>
    /// 尝试调用带参数无返回值的跨模组命名命令。
    /// Tries to invoke a cross-mod named command with an argument.
    /// </summary>
    /// <typeparam name="TArg">参数类型。Argument type.</typeparam>
    /// <param name="commandId">命令 ID。Command ID.</param>
    /// <param name="arg">调用参数。Call argument.</param>
    /// <returns>命令存在且成功执行时返回 true。Returns true when the command exists and succeeds.</returns>
    public bool TryInvoke<TArg>(string commandId, TArg arg)
    {
        if (!TryGetCommand(commandId, out var entry) || entry.ReturnType != typeof(void) || !Accepts(entry.ArgType, arg))
        {
            return false;
        }

        try
        {
            if (entry.Handler is Action<TArg> typedAction)
            {
                typedAction(arg);
                return true;
            }

            if (entry.ArgType != typeof(void))
            {
                entry.Handler.DynamicInvoke(arg);
                return true;
            }
        }
        catch (Exception ex)
        {
            var inner = ex is System.Reflection.TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
            DspCore.Errors.ReportException(entry.OwnerModGuid, inner, new ErrorDiagnosticContext(Note: $"Interop command failed: {entry.CommandId}"));
            DspCore.Logger?.LogError($"DSPCore interop command {entry.CommandId} failed: {inner}");
        }

        return false;
    }

    /// <summary>
    /// 尝试调用无参数的跨模组命名命令。
    /// Tries to invoke a parameterless cross-mod named command.
    /// </summary>
    /// <param name="commandId">命令 ID。Command ID.</param>
    /// <returns>命令存在且成功执行时返回 true。Returns true when the command exists and succeeds.</returns>
    public bool TryInvoke(string commandId)
    {
        if (!TryGetCommand(commandId, out var entry))
        {
            return false;
        }

        try
        {
            if (entry.Handler is Action typedAction)
            {
                typedAction();
                return true;
            }

            if (entry.ArgType == typeof(void))
            {
                entry.Handler.DynamicInvoke();
                return true;
            }
        }
        catch (Exception ex)
        {
            var inner = ex is System.Reflection.TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
            DspCore.Errors.ReportException(entry.OwnerModGuid, inner, new ErrorDiagnosticContext(Note: $"Interop command failed: {entry.CommandId}"));
            DspCore.Logger?.LogError($"DSPCore interop command {entry.CommandId} failed: {inner}");
        }

        return false;
    }

    /// <summary>
    /// 订阅带负载的跨模组事件主题。
    /// Subscribes to a cross-mod event topic with a typed payload.
    /// </summary>
    /// <typeparam name="TPayload">负载类型。Payload type.</typeparam>
    /// <param name="topic">事件主题名。Event topic name.</param>
    /// <param name="ownerModGuid">订阅方模组 GUID。Subscriber mod GUID.</param>
    /// <param name="handler">事件处理器。Event handler.</param>
    /// <returns>用于取消订阅的句柄。Disposable handle to unsubscribe.</returns>
    public IDisposable Subscribe<TPayload>(string topic, string ownerModGuid, Action<TPayload> handler)
    {
        if (string.IsNullOrWhiteSpace(topic))
        {
            throw new ArgumentException("Topic cannot be empty.", nameof(topic));
        }

        if (string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Owner mod GUID is required.", nameof(ownerModGuid));
        }

        if (handler == null)
        {
            throw new ArgumentNullException(nameof(handler));
        }

        var normalizedTopic = topic.Trim();
        var entry = new SubscriptionEntry(normalizedTopic, ownerModGuid.Trim(), typeof(TPayload), handler);
        AddSubscription(normalizedTopic, entry);
        return new UnsubscribeHandle(this, entry);
    }

    /// <summary>
    /// 订阅无负载的跨模组事件主题。
    /// Subscribes to a cross-mod event topic without a payload.
    /// </summary>
    /// <param name="topic">事件主题名。Event topic name.</param>
    /// <param name="ownerModGuid">订阅方模组 GUID。Subscriber mod GUID.</param>
    /// <param name="handler">事件处理器。Event handler.</param>
    /// <returns>用于取消订阅的句柄。Disposable handle to unsubscribe.</returns>
    public IDisposable Subscribe(string topic, string ownerModGuid, Action handler)
    {
        if (string.IsNullOrWhiteSpace(topic))
        {
            throw new ArgumentException("Topic cannot be empty.", nameof(topic));
        }

        if (string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Owner mod GUID is required.", nameof(ownerModGuid));
        }

        if (handler == null)
        {
            throw new ArgumentNullException(nameof(handler));
        }

        var normalizedTopic = topic.Trim();
        var entry = new SubscriptionEntry(normalizedTopic, ownerModGuid.Trim(), typeof(void), handler);
        AddSubscription(normalizedTopic, entry);
        return new UnsubscribeHandle(this, entry);
    }

    /// <summary>
    /// 发布带负载的跨模组事件；单个订阅者异常不会中断其他订阅者。
    /// Publishes a cross-mod event with a payload; an exception in one subscriber does not interrupt others.
    /// </summary>
    /// <typeparam name="TPayload">负载类型。Payload type.</typeparam>
    /// <param name="topic">事件主题名。Event topic name.</param>
    /// <param name="payload">事件负载。Event payload.</param>
    /// <returns>成功送达的订阅者数量。Number of subscribers invoked.</returns>
    public int Publish<TPayload>(string topic, TPayload payload)
    {
        if (string.IsNullOrWhiteSpace(topic) || !subscriptions.TryGetValue(topic.Trim(), out var snapshot) || snapshot.Length == 0)
        {
            return 0;
        }

        var delivered = 0;
        for (var i = 0; i < snapshot.Length; i++)
        {
            var entry = snapshot[i];
            try
            {
                if (entry.PayloadType != typeof(void) && !Accepts(entry.PayloadType, payload)) continue;
                if (entry.Handler is Action<TPayload> typed)
                {
                    typed(payload);
                    delivered++;
                }
                else if (entry.Handler is Action parameterless)
                {
                    parameterless();
                    delivered++;
                }
                else if (entry.PayloadType != typeof(void))
                {
                    entry.Handler.DynamicInvoke(payload);
                    delivered++;
                }
            }
            catch (Exception ex)
            {
                var inner = ex is System.Reflection.TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                DspCore.Errors.ReportException(entry.OwnerModGuid, inner, new ErrorDiagnosticContext(Note: $"Interop event subscriber failed: {entry.Topic}"));
                DspCore.Logger?.LogError($"DSPCore interop event {entry.Topic} subscriber from {entry.OwnerModGuid} failed: {inner}");
            }
        }

        return delivered;
    }

    /// <summary>
    /// 发布无负载的跨模组事件。
    /// Publishes a payloadless cross-mod event.
    /// </summary>
    /// <param name="topic">事件主题名。Event topic name.</param>
    /// <returns>成功送达的订阅者数量。Number of subscribers invoked.</returns>
    public int Publish(string topic)
    {
        if (string.IsNullOrWhiteSpace(topic) || !subscriptions.TryGetValue(topic.Trim(), out var snapshot) || snapshot.Length == 0)
        {
            return 0;
        }

        var delivered = 0;
        for (var i = 0; i < snapshot.Length; i++)
        {
            var entry = snapshot[i];
            if (entry.Handler is not Action parameterless)
            {
                continue;
            }

            try
            {
                parameterless();
                delivered++;
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(entry.OwnerModGuid, ex, new ErrorDiagnosticContext(Note: $"Interop event subscriber failed: {entry.Topic}"));
                DspCore.Logger?.LogError($"DSPCore interop event {entry.Topic} subscriber from {entry.OwnerModGuid} failed: {ex}");
            }
        }

        return delivered;
    }

    /// <summary>
    /// 获取已发布的跨模组服务元信息快照。
    /// Gets a snapshot of published cross-mod service metadata.
    /// </summary>
    public IReadOnlyList<InteropServiceInfo> GetServices()
    {
        return services.Values
            .OrderBy(item => item.ServiceId, StringComparer.Ordinal)
            .Select(item => new InteropServiceInfo(item.ServiceId, item.OwnerModGuid, item.ServiceType))
            .ToArray();
    }

    /// <summary>
    /// 获取已注册的跨模组命令元信息快照。
    /// Gets a snapshot of registered cross-mod command metadata.
    /// </summary>
    public IReadOnlyList<InteropCommandInfo> GetCommands()
    {
        return commands.Values
            .OrderBy(item => item.CommandId, StringComparer.Ordinal)
            .Select(item => new InteropCommandInfo(item.CommandId, item.OwnerModGuid, item.Description))
            .ToArray();
    }

    /// <summary>
    /// 获取当前有订阅者的事件主题名称快照。
    /// Gets a snapshot of event topic names that currently have subscribers.
    /// </summary>
    public IReadOnlyList<string> GetTopics()
    {
        return subscriptions.Keys.OrderBy(item => item, StringComparer.Ordinal).ToArray();
    }

    private bool TryGetCommand(string commandId, out CommandEntry entry)
    {
        if (string.IsNullOrWhiteSpace(commandId))
        {
            entry = null!;
            return false;
        }

        return commands.TryGetValue(commandId.Trim(), out entry!);
    }

    private void AddSubscription(string topic, SubscriptionEntry entry)
    {
        lock (subscriptionWriteLock)
        {
            if (subscriptions.TryGetValue(topic, out var current))
            {
                var next = new SubscriptionEntry[current.Length + 1];
                Array.Copy(current, next, current.Length);
                next[current.Length] = entry;
                subscriptions[topic] = next;
            }
            else
            {
                subscriptions[topic] = new[] { entry };
            }
        }
    }

    private void Unsubscribe(SubscriptionEntry entry)
    {
        lock (subscriptionWriteLock)
        {
            if (!subscriptions.TryGetValue(entry.Topic, out var current))
            {
                return;
            }

            // Identical delegates may be registered on either side of another listener.
            var index = Array.FindIndex(current, candidate => ReferenceEquals(candidate, entry));
            if (index < 0)
            {
                return;
            }

            if (current.Length == 1)
            {
                subscriptions.TryRemove(entry.Topic, out _);
                return;
            }

            var next = new SubscriptionEntry[current.Length - 1];
            if (index > 0)
            {
                Array.Copy(current, 0, next, 0, index);
            }

            if (index < current.Length - 1)
            {
                Array.Copy(current, index + 1, next, index, current.Length - index - 1);
            }

            subscriptions[entry.Topic] = next;
        }
    }

    private static void ValidateCommandRegistration(string commandId, string ownerModGuid, Delegate handler)
    {
        if (string.IsNullOrWhiteSpace(commandId))
        {
            throw new ArgumentException("Command ID cannot be empty.", nameof(commandId));
        }

        if (string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Owner mod GUID is required.", nameof(ownerModGuid));
        }

        if (handler == null)
        {
            throw new ArgumentNullException(nameof(handler));
        }
    }

    private static string ResolveServiceId(Type serviceType, string? serviceId)
    {
        return string.IsNullOrWhiteSpace(serviceId)
            ? serviceType.FullName ?? serviceType.Name
            : serviceId!.Trim();
    }

    private sealed record ServiceEntry(string ServiceId, string OwnerModGuid, Type ServiceType, object Instance);

    private sealed record CommandEntry(string CommandId, string OwnerModGuid, string? Description, Delegate Handler, Type ArgType, Type ReturnType);

    private sealed record SubscriptionEntry(string Topic, string OwnerModGuid, Type PayloadType, Delegate Handler);

    private sealed class UnsubscribeHandle : IDisposable
    {
        private InteropRegistry? registry;
        private SubscriptionEntry? entry;

        public UnsubscribeHandle(InteropRegistry registry, SubscriptionEntry entry)
        {
            this.registry = registry;
            this.entry = entry;
        }

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref registry, null);
            if (owner == null) return;
            owner.Unsubscribe(entry!);
            entry = null;
        }
    }
}
