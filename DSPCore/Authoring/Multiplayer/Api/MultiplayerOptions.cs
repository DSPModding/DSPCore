using System;
using System.IO;

namespace DSPCore;

/// <summary>配置本模组的入房版本检查与数据交换。Configures join validation and settings exchange for this mod.</summary>
public sealed class ModSyncOptions
{
    internal ModSyncOptions() { }

    /// <summary>主机导出本模组的入房设置。Writes this mod's join settings on the host.</summary>
    public Action<BinaryWriter>? ExportJoinState { get; set; }

    /// <summary>在客户端握手时导入，成功后跳过一次缺档初始化。Imports during the client handshake and skips the next missing-save reset on success.</summary>
    public Action<BinaryReader>? ImportJoinState { get; set; }

    /// <summary>在客户端清理旧状态并创建星系后导入，与即时导入互斥。Imports after client reset and galaxy creation, mutually exclusive with immediate import.</summary>
    public Action<BinaryReader>? ImportWhenWorldReady { get; set; }

    /// <summary>依次校验主机版本和本机版本，默认要求相同。Checks host and local versions in that order, requiring equality by default.</summary>
    public Func<string, string, bool>? CheckVersion { get; set; }

    /// <summary>即时导入失败时，按开始导入的逆序执行清理。Cleans up started immediate imports in reverse order on failure.</summary>
    public Action? OnJoinAborted { get; set; }
}

/// <summary>配置主机自动快照的节流和入房同步。Configures throttling and join sync for automatic host snapshots.</summary>
public sealed class AutoSyncOptions
{
    internal AutoSyncOptions() { }

    /// <summary>最小广播间隔秒数，默认一秒。Gets or sets the minimum broadcast interval in seconds, defaulting to one second.</summary>
    public float MinIntervalSeconds { get; set; } = 1f;

    /// <summary>默认在握手中交换快照，关闭后仍会在加入时定向发送。Includes a snapshot in the handshake by default, retaining targeted sends on join when disabled.</summary>
    public bool RegisterJoinSync { get; set; } = true;
}

/// <summary>将一种联机值或命令参数的读写回调配对。Pairs binary writers and readers for a synced value or command argument.</summary>
public sealed class MultiplayerCodec<T>
{
    /// <summary>按写入、读取的顺序指定编解码器。Specifies the writer followed by the reader.</summary>
    public MultiplayerCodec(Action<BinaryWriter, T> write, Func<BinaryReader, T> read)
    {
        Write = write ?? throw new ArgumentNullException(nameof(write));
        Read = read ?? throw new ArgumentNullException(nameof(read));
    }

    internal Action<BinaryWriter, T> Write { get; }
    internal Func<BinaryReader, T> Read { get; }
}

/// <summary>配置一次发物请求的增产点、回执和重连补发。Configures proliferator points, acknowledgment and reconnect delivery for an item grant.</summary>
public sealed class PlayerItemGrantOptions
{
    internal PlayerItemGrantOptions() { }

    /// <summary>发放的总增产点数，默认零。Gets or sets the total proliferator points, defaulting to zero.</summary>
    public int Inc { get; set; }

    /// <summary>接收实际发物结果，本地请求可能立即回调。Receives the grant result, possibly synchronously for local requests.</summary>
    public Action<PlayerInventoryResult>? OnResult { get; set; }

    /// <summary>设为远端玩家名后，仅在名称唯一匹配时发送和补发，默认不持久化。Set the remote username to persist grants and send only on a unique match, with persistence disabled by default.</summary>
    public string? ReconnectDeliveryKey { get; set; }

    /// <summary>远端回执等待秒数，默认十秒。Gets or sets the remote acknowledgment timeout in seconds, defaulting to ten.</summary>
    public float TimeoutSeconds { get; set; } = 10f;
}
