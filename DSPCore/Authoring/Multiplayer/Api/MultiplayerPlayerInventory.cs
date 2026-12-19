using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 联机或单机玩家的只读背包与配送栏快照。
/// Read-only snapshot of a local or remote player's inventory and delivery package.
/// </summary>
/// <param name="PlayerId">联机玩家 ID（单机模式为 0）。Multiplayer player ID (0 in single-player).</param>
/// <param name="Username">玩家名称。Player display name.</param>
/// <param name="IsConnected">连接是否存活。Whether the player connection is currently alive.</param>
/// <param name="Inventory">玩家主背包组件（可能为空）。Player main inventory storage component, if available.</param>
/// <param name="DeliveryPackage">玩家物流配送栏（可能为空）。Player delivery package, if available.</param>
/// <param name="SandCount">玩家沙土数量。Player soil pile count.</param>
public readonly record struct PlayerInventorySnapshot(
    ushort PlayerId,
    string Username,
    bool IsConnected,
    StorageComponent? Inventory,
    DeliveryPackage? DeliveryPackage,
    long SandCount)
{
    /// <summary>
    /// 统计玩家主背包中指定物品的总数量。
    /// Returns the total count of the specified item in the player's main inventory.
    /// </summary>
    public int GetItemCount(int itemId)
    {
        if (itemId <= 0 || Inventory == null)
        {
            return 0;
        }

        return Inventory.GetItemCount(itemId);
    }

    /// <summary>
    /// 计算玩家主背包对指定物品的大致可容纳余量（未满格余量 + 空格容量）。
    /// Estimates available capacity for the specified item in the player's main inventory.
    /// </summary>
    public int EstimateFreeSpace(int itemId)
    {
        if (itemId <= 0 || Inventory?.grids == null)
        {
            return 0;
        }

        int stack = StorageComponent.itemStackCount != null && itemId < StorageComponent.itemStackCount.Length
            ? StorageComponent.itemStackCount[itemId]
            : 100;
        if (stack <= 0) stack = 100;

        long free = 0;
        int size = Math.Min(Inventory.size, Inventory.grids.Length);
        for (int i = 0; i < size; i++)
        {
            ref var grid = ref Inventory.grids[i];
            if (grid.itemId == 0)
            {
                if (grid.filter == 0 || grid.filter == itemId)
                {
                    free += grid.stackSize > 0 ? grid.stackSize : stack;
                }
            }
            else if (grid.itemId == itemId)
            {
                int cap = grid.stackSize > 0 ? grid.stackSize : stack;
                if (grid.count < cap)
                {
                    free += cap - grid.count;
                }
            }
        }

        return free > int.MaxValue ? int.MaxValue : (int)free;
    }
}

/// <summary>
/// 远程玩家背包读写事务的结果状态。
/// Outcome status of a remote or local player inventory transaction.
/// </summary>
public enum PlayerInventoryResultStatus
{
    /// <summary>全部数量成功入包或扣除。Full requested quantity succeeded.</summary>
    Succeeded = 0,
    /// <summary>仅部分数量入包或扣除（剩余量见 RemainingCount）。Only part of the requested quantity succeeded.</summary>
    Partial = 1,
    /// <summary>目标拒绝或背包已满/余量不足，未转移任何物品。Target rejected or had zero available space/items.</summary>
    Rejected = 2,
    /// <summary>目标玩家在事务完成前断线或已离线。Target player disconnected or was offline before completion.</summary>
    Disconnected = 3,
    /// <summary>目标玩家离线或断线，物品已写入主机持久化待领队列，待其重连自动补发。Target player was unavailable; items were persisted in the host pending-delivery queue for automatic delivery on reconnect.</summary>
    QueuedForReconnect = 4,
    /// <summary>事务等待客户端回执超时。Transaction timed out waiting for client acknowledgment.</summary>
    TimedOut = 5,
    /// <summary>当前端无权执行（如客户端对其他玩家发起请求）或游戏尚未就绪。Operation unavailable on this side or game not ready.</summary>
    Unavailable = 6
}

/// <summary>
/// 远程或本地玩家背包读写事务的最终回执结果。
/// Final receipt of a local or remote player inventory operation.
/// </summary>
/// <param name="Status">事务状态。Transaction status.</param>
/// <param name="PlayerId">目标玩家 ID。Target player ID.</param>
/// <param name="ItemId">物品 ID。Item ID.</param>
/// <param name="RequestedCount">请求数量。Requested quantity.</param>
/// <param name="ActualCount">实际入包或扣除的数量。Actual added or removed quantity.</param>
/// <param name="ActualInc">实际转移的增产点数。Actual proliferator points transferred.</param>
/// <param name="RemainingCount">未完成数量。Remaining quantity not transferred.</param>
/// <param name="Message">可选诊断说明。Optional diagnostic note.</param>
public readonly record struct PlayerInventoryResult(
    PlayerInventoryResultStatus Status,
    ushort PlayerId,
    int ItemId,
    int RequestedCount,
    int ActualCount,
    int ActualInc,
    int RemainingCount,
    string? Message = null)
{
    /// <summary>是否至少转移了全部或部分物品。Whether at least one item was transferred.</summary>
    public bool AnyTransferred => ActualCount > 0;
}

/// <summary>
/// 由联机适配器可选实现的远程玩家只读背包快照提供器。
/// Optional remote player read-only inventory snapshot capability implemented by multiplayer transports.
/// </summary>
public interface IMultiplayerPlayerInventoryProvider
{
    /// <summary>
    /// 尝试读取指定联机玩家的最新只读背包快照与连接存活状态。
    /// Tries to read the latest read-only inventory snapshot and live connection flag for the specified player.
    /// </summary>
    bool TryGetPlayerInventory(ushort playerId, out PlayerInventorySnapshot snapshot);
}

public static partial class Multiplayer
{
    /// <summary>
    /// 批量扣物，收齐回执后回调一次，返回是否全部付清以及每项实扣数量和增产点数。调用方负责复核订单及退款。
    /// Requests a batch of inventory takes and calls back once with full-payment status and individual receipts. The caller revalidates the order and handles refunds.
    /// </summary>
    public static void RequestTakePlayerItems(ushort playerId, IReadOnlyList<KeyValuePair<int, int>> costs,
        Action<bool, IReadOnlyList<PlayerInventoryResult>> complete, float timeoutSeconds = 10f)
    {
        if (costs == null) throw new ArgumentNullException(nameof(costs));
        if (complete == null) throw new ArgumentNullException(nameof(complete));
        if (costs.Count == 0) { complete(true, Array.Empty<PlayerInventoryResult>()); return; }
        for (int i = 0; i < costs.Count; i++)
            if (costs[i].Key <= 0 || costs[i].Value <= 0) throw new ArgumentOutOfRangeException(nameof(costs));
        var results = new PlayerInventoryResult[costs.Count];
        int pending = results.Length;
        for (int i = 0; i < results.Length; i++)
        {
            int index = i;
            RequestTakePlayerItem(playerId, costs[i].Key, costs[i].Value, receipt =>
            {
                results[index] = receipt;
                if (System.Threading.Interlocked.Decrement(ref pending) != 0) return;
                bool paid = Array.TrueForAll(results, r => r.Status == PlayerInventoryResultStatus.Succeeded &&
                    r.ActualCount == r.RequestedCount && r.RemainingCount == 0);
                complete(paid, results);
            }, timeoutSeconds);
        }
    }
}

internal static class MultiplayerInventoryRuntime
{
    private const string GiveRequestPacketId = "dspcore.mp.inv.give.req";
    private const string GiveAckPacketId = "dspcore.mp.inv.give.ack";
    private const string TakeRequestPacketId = "dspcore.mp.inv.take.req";
    private const string TakeAckPacketId = "dspcore.mp.inv.take.ack";
    private const string PendingSaveKey = "DSPCore.PendingPlayerDeliveries";
    private const int PendingSaveVersion = 2;
    private const int LegacyPendingSaveVersion = 1;
    private const int MaxCachedGiveAcks = 256;
    private const float RetryIntervalSeconds = 1f;

    private sealed class PendingRequest
    {
        public long DeliveryToken;
        public long RequestId;
        public bool IsGive;
        public ushort TargetPlayerId;
        public int ItemId;
        public int RequestedCount;
        public int RequestedInc;
        public string? ReconnectDeliveryKey;
        public long Sequence;
        public long DeadlineTicks;
        public Action<PlayerInventoryResult>? OnResult;
    }

    private sealed class QueuedDelivery
    {
        public string DeliveryKey = string.Empty;
        public int ItemId;
        public int Count;
        public int Inc;
        public long DeliveryToken;
    }

    private sealed class CachedGiveReceipt
    {
        public PlayerInventoryResultStatus Status;
        public int ActualCount;
        public int ActualInc;
        public int RemainingCount;
    }

    private sealed class PendingRetry
    {
        public ushort PlayerId;
        public string DeliveryKey = string.Empty;
        public long DeadlineTicks;
    }

    private static readonly object Sync = new();
    private static readonly Dictionary<long, PendingRequest> PendingRequests = new();
    private static readonly List<QueuedDelivery> OfflineDeliveries = new();
    private static readonly Dictionary<long, CachedGiveReceipt> CompletedGiveReceipts = new();
    private static readonly Queue<long> CompletedGiveReceiptOrder = new();
    private static readonly List<PendingRetry> PendingRetries = new();
    private static long nextRequestId;
    private static long nextPendingSequence;
    private static long nextDeliveryToken = CreateDeliveryTokenSeed();
    private static volatile int pendingRequestCount;
    private static bool initialized;

    internal static void Initialize()
    {
        if (initialized) return;
        initialized = true;

        Multiplayer.RegisterPacket(GiveRequestPacketId, DSPCorePlugin.PluginGuid, HandleGiveRequestOnClient);
        Multiplayer.RegisterHostRelay(GiveAckPacketId, DSPCorePlugin.PluginGuid, HandleGiveAckOnHost);
        Multiplayer.RegisterPacket(TakeRequestPacketId, DSPCorePlugin.PluginGuid, HandleTakeRequestOnClient);
        Multiplayer.RegisterHostRelay(TakeAckPacketId, DSPCorePlugin.PluginGuid, HandleTakeAckOnHost);

        Multiplayer.OnPlayerLeft(HandlePlayerLeft);
        Multiplayer.OnPlayerJoined(HandlePlayerJoined);
        Multiplayer.OnSessionChanged(HandleSessionChanged);

        DspCore.Saves.Register(PendingSaveKey, new PendingDeliverySaveHandler(), CoreLoadOrder.Postload);
    }

    internal static bool TryGetPlayerInventory(ushort playerId, out PlayerInventorySnapshot snapshot)
    {
        snapshot = default;
        if (!Multiplayer.IsMultiplayerActive)
        {
            var main = GameMain.mainPlayer;
            if (main == null) return false;
            snapshot = new PlayerInventorySnapshot(0, string.Empty, true, main.package, main.deliveryPackage, main.sandCount);
            return true;
        }

        var localId = Multiplayer.Session.LocalPlayerId;
        if (playerId == 0 || playerId == localId)
        {
            var main = GameMain.mainPlayer;
            if (main == null) return false;
            string username = Multiplayer.TryGetPlayerState(localId, out var localState) ? localState.Username : string.Empty;
            snapshot = new PlayerInventorySnapshot(localId, username, true, main.package, main.deliveryPackage, main.sandCount);
            return true;
        }

        if (MultiplayerRuntime.Transport is IMultiplayerPlayerInventoryProvider provider
            && provider.TryGetPlayerInventory(playerId, out snapshot))
        {
            return true;
        }

        return false;
    }

    internal static void RequestGivePlayerItem(
        ushort playerId,
        int itemId,
        int count,
        int inc,
        Action<PlayerInventoryResult>? onResult,
        string? reconnectDeliveryKey,
        float timeoutSeconds) =>
        RequestGivePlayerItem(playerId, itemId, count, inc, onResult, reconnectDeliveryKey, timeoutSeconds, 0L);

    private static void RequestGivePlayerItem(
        ushort playerId,
        int itemId,
        int count,
        int inc,
        Action<PlayerInventoryResult>? onResult,
        string? reconnectDeliveryKey,
        float timeoutSeconds,
        long deliveryToken)
    {
        if (itemId is <= 0 or >= 12000 || count <= 0)
        {
            InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.Rejected, playerId, itemId, count, 0, 0, Math.Max(0, count), "Invalid item or count."));
            return;
        }

        inc = Math.Max(0, inc);
        if (!Multiplayer.IsMultiplayerActive || playerId == 0 || playerId == Multiplayer.Session.LocalPlayerId)
        {
            InvokeSafe(onResult, GiveLocal(playerId, itemId, count, inc));
            return;
        }

        if (!Multiplayer.IsHost)
        {
            InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.Unavailable, playerId, itemId, count, 0, 0, count, "Only the host may request remote player inventory writes."));
            return;
        }

        long token = deliveryToken != 0 ? deliveryToken : NewDeliveryToken();
        string? resolvedKey = ResolveDeliveryKey(playerId, reconnectDeliveryKey);
        if (!IsPlayerOnline(playerId))
        {
            if (!string.IsNullOrEmpty(resolvedKey))
            {
                EnqueueOfflineDelivery(resolvedKey!, itemId, count, inc, token);
                InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.QueuedForReconnect, playerId, itemId, count, 0, 0, count, "Target player is offline; queued for reconnect delivery."));
            }
            else
            {
                InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.Disconnected, playerId, itemId, count, 0, 0, count, "Target player is offline."));
            }
            return;
        }

        long reqId = System.Threading.Interlocked.Increment(ref nextRequestId);
        long sequence = System.Threading.Interlocked.Increment(ref nextPendingSequence);
        var pending = new PendingRequest
        {
            DeliveryToken = token,
            RequestId = reqId,
            IsGive = true,
            TargetPlayerId = playerId,
            ItemId = itemId,
            RequestedCount = count,
            RequestedInc = inc,
            ReconnectDeliveryKey = resolvedKey,
            Sequence = sequence,
            DeadlineTicks = ComputeDeadline(timeoutSeconds),
            OnResult = onResult
        };

        lock (Sync)
        {
            if (PendingRequests.ContainsKey(reqId)) return;
            PendingRequests[reqId] = pending;
            pendingRequestCount = PendingRequests.Count;
        }

        byte[] payload = Multiplayer.Write(w =>
        {
            w.Write(reqId);
            w.Write(itemId);
            w.Write(count);
            w.Write(inc);
            w.Write(token);
        });

        if (!Multiplayer.SendPacketToPlayer(playerId, GiveRequestPacketId, payload))
        {
            lock (Sync)
            {
                if (!PendingRequests.Remove(reqId)) return;
                pendingRequestCount = PendingRequests.Count;
            }

            if (!string.IsNullOrEmpty(resolvedKey))
            {
                EnqueueOfflineDelivery(resolvedKey!, itemId, count, inc, token);
                ScheduleRetry(playerId, resolvedKey!);
                InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.QueuedForReconnect, playerId, itemId, count, 0, 0, count, "Failed to send give request; queued for reconnect."));
            }
            else
            {
                InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.Disconnected, playerId, itemId, count, 0, 0, count, "Failed to send give request."));
            }
        }
    }

    internal static void RequestTakePlayerItem(
        ushort playerId,
        int itemId,
        int count,
        Action<PlayerInventoryResult>? onResult,
        float timeoutSeconds)
    {
        if (itemId is <= 0 or >= 12000 || count <= 0)
        {
            InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.Rejected, playerId, itemId, count, 0, 0, Math.Max(0, count), "Invalid item or count."));
            return;
        }

        if (!Multiplayer.IsMultiplayerActive || playerId == 0 || playerId == Multiplayer.Session.LocalPlayerId)
        {
            var package = GameMain.mainPlayer?.package;
            if (package == null)
            {
                InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.Unavailable, playerId, itemId, count, 0, 0, count, "Main player inventory is not ready."));
                return;
            }

            int takeId = itemId;
            int takeCount = count;
            package.TakeTailItems(ref takeId, ref takeCount, out int outInc);
            int remaining = Math.Max(0, count - takeCount);
            var status = takeCount >= count
                ? PlayerInventoryResultStatus.Succeeded
                : takeCount > 0
                    ? PlayerInventoryResultStatus.Partial
                    : PlayerInventoryResultStatus.Rejected;
            InvokeSafe(onResult, new PlayerInventoryResult(status, playerId, itemId, count, takeCount, outInc, remaining));
            return;
        }

        if (!Multiplayer.IsHost)
        {
            InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.Unavailable, playerId, itemId, count, 0, 0, count, "Only the host may request remote player inventory takes."));
            return;
        }

        if (!IsPlayerOnline(playerId))
        {
            InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.Disconnected, playerId, itemId, count, 0, 0, count, "Target player is offline."));
            return;
        }

        long reqId = System.Threading.Interlocked.Increment(ref nextRequestId);
        long sequence = System.Threading.Interlocked.Increment(ref nextPendingSequence);
        var pending = new PendingRequest
        {
            RequestId = reqId,
            IsGive = false,
            TargetPlayerId = playerId,
            ItemId = itemId,
            RequestedCount = count,
            RequestedInc = 0,
            Sequence = sequence,
            DeadlineTicks = ComputeDeadline(timeoutSeconds),
            OnResult = onResult
        };

        lock (Sync)
        {
            PendingRequests[reqId] = pending;
            pendingRequestCount = PendingRequests.Count;
        }

        byte[] payload = Multiplayer.Write(w =>
        {
            w.Write(reqId);
            w.Write(itemId);
            w.Write(count);
        });

        if (!Multiplayer.SendPacketToPlayer(playerId, TakeRequestPacketId, payload))
        {
            lock (Sync)
            {
                if (!PendingRequests.Remove(reqId)) return;
                pendingRequestCount = PendingRequests.Count;
            }
            InvokeSafe(onResult, new PlayerInventoryResult(PlayerInventoryResultStatus.Disconnected, playerId, itemId, count, 0, 0, count, "Failed to send take request."));
        }
    }

    internal static void Update() => UpdateAt(Stopwatch.GetTimestamp());

    internal static void UpdateAt(long now)
    {
        long maxSequence = System.Threading.Interlocked.Read(ref nextPendingSequence);
        List<PendingRetry>? dueRetries = null;
        lock (Sync)
        {
            for (int i = PendingRetries.Count - 1; i >= 0; i--)
            {
                if (now >= PendingRetries[i].DeadlineTicks)
                {
                    dueRetries ??= new List<PendingRetry>();
                    dueRetries.Add(PendingRetries[i]);
                    PendingRetries.RemoveAt(i);
                }
            }
        }

        if (dueRetries != null)
        {
            for (int i = dueRetries.Count - 1; i >= 0; i--)
            {
                var retry = dueRetries[i];
                if (!Multiplayer.IsHost || retry.PlayerId == 0) continue;
                if (!IsPlayerOnline(retry.PlayerId))
                {
                    ScheduleRetry(retry.PlayerId, retry.DeliveryKey);
                    continue;
                }
                if (string.IsNullOrEmpty(retry.DeliveryKey))
                {
                    if (Multiplayer.TryGetPlayerState(retry.PlayerId, out var joined) && !string.IsNullOrWhiteSpace(joined.Username))
                        DeliverPendingForKey(retry.PlayerId, joined.Username);
                    else
                        ScheduleRetry(retry.PlayerId, string.Empty);
                    continue;
                }
                DeliverPendingForKey(retry.PlayerId, retry.DeliveryKey);
            }
        }

        if (pendingRequestCount == 0) return;

        List<PendingRequest>? expired = null;
        lock (Sync)
        {
            if (PendingRequests.Count == 0)
            {
                pendingRequestCount = 0;
                return;
            }

            foreach (var req in PendingRequests.Values)
            {
                if (req.Sequence <= maxSequence && now >= req.DeadlineTicks)
                {
                    expired ??= new List<PendingRequest>();
                    expired.Add(req);
                }
            }

            if (expired != null)
            {
                for (int i = 0; i < expired.Count; i++)
                {
                    PendingRequests.Remove(expired[i].RequestId);
                }
                pendingRequestCount = PendingRequests.Count;
            }
        }

        if (expired == null) return;
        for (int i = 0; i < expired.Count; i++)
        {
            CompleteAsUnavailable(expired[i], PlayerInventoryResultStatus.TimedOut, "Remote inventory request timed out.", retryWhenOnline: true);
        }
    }

    internal static int GetPendingOfflineDeliveryCount(string? deliveryKey = null)
    {
        lock (Sync)
        {
            if (string.IsNullOrEmpty(deliveryKey)) return OfflineDeliveries.Count;
            int total = 0;
            for (int i = 0; i < OfflineDeliveries.Count; i++)
            {
                if (string.Equals(OfflineDeliveries[i].DeliveryKey, deliveryKey, StringComparison.Ordinal))
                {
                    total++;
                }
            }
            return total;
        }
    }

    internal static void ResetForTests()
    {
        lock (Sync)
        {
            PendingRequests.Clear();
            OfflineDeliveries.Clear();
            CompletedGiveReceipts.Clear();
            CompletedGiveReceiptOrder.Clear();
            PendingRetries.Clear();
            pendingRequestCount = 0;
            nextRequestId = 0;
            nextPendingSequence = 0;
            nextDeliveryToken = CreateDeliveryTokenSeed();
            initialized = false;
        }
    }

    private static PlayerInventoryResult GiveLocal(ushort playerId, int itemId, int count, int inc)
    {
        var main = GameMain.mainPlayer;
        if (main?.package == null)
            return new(PlayerInventoryResultStatus.Unavailable, playerId, itemId, count, 0, 0, count, "Main player is not ready.");
        if (itemId == 1099)
        {
            main.TryAddItemToPackage(itemId, count, inc, true);
            return new(PlayerInventoryResultStatus.Succeeded, playerId, itemId, count, count, 0, 0);
        }

        // TryAddItemToPackage reports only the main bag and drops overflow that the host would retry.
        int added = main.package.AddItemStacked(itemId, count, inc, out int remainingInc);
        if (added > 0) main.NotifyPackageAddItem(itemId, added, inc - remainingInc);
        if (added < count && main.deliveryPackage?.unlocked == true)
        {
            int extra = main.deliveryPackage.AddItem(itemId, count - added, remainingInc, out int tailInc);
            if (extra > 0) main.NotifyDeliveryPackageAddItem(itemId, extra, remainingInc - tailInc);
            added += extra;
            remainingInc = tailInc;
        }
        var status = added == count ? PlayerInventoryResultStatus.Succeeded
            : added > 0 ? PlayerInventoryResultStatus.Partial : PlayerInventoryResultStatus.Rejected;
        return new(status, playerId, itemId, count, added, inc - remainingInc, count - added);
    }

    private static void HandleGiveRequestOnClient(byte[] payload, MultiplayerPacketContext context)
    {
        if (!Multiplayer.IsClient || !context.SenderIsHost || context.IsLocalEcho) return;
        if (payload.Length != 20 && payload.Length != 28) return;
        long reqId = 0, token = 0;
        int itemId = 0, count = 0, inc = 0;
        Multiplayer.Read(payload, r =>
        {
            reqId = r.ReadInt64();
            itemId = r.ReadInt32();
            count = r.ReadInt32();
            inc = r.ReadInt32();
            if (payload.Length == 28) token = r.ReadInt64();
        });
        if (reqId <= 0 || itemId is <= 0 or >= 12000 || count <= 0 || inc < 0) return;

        long cacheKey = token != 0 ? token : reqId;
        CachedGiveReceipt? cached;
        lock (Sync)
        {
            CompletedGiveReceipts.TryGetValue(cacheKey, out cached);
        }
        if (cached != null)
        {
            byte[] replay = EncodeGiveAck(reqId, cached.Status, cached.ActualCount, cached.ActualInc, cached.RemainingCount);
            Multiplayer.SendHostRelay(GiveAckPacketId, replay);
            return;
        }

        var result = GiveLocal(Multiplayer.Session.LocalPlayerId, itemId, count, inc);
        byte[] ack = EncodeGiveAck(reqId, result.Status, result.ActualCount, result.ActualInc, result.RemainingCount);
        if (result.ActualCount > 0) RememberGiveReceipt(cacheKey, result);
        Multiplayer.SendHostRelay(GiveAckPacketId, ack);
    }

    private static byte[] EncodeGiveAck(long reqId, PlayerInventoryResultStatus status, int actual, int inc, int remaining) =>
        Multiplayer.Write(w =>
        {
            w.Write(reqId);
            w.Write((byte)status);
            w.Write(actual);
            w.Write(inc);
            w.Write(remaining);
        });

    private static void HandleGiveAckOnHost(byte[] payload, MultiplayerPacketContext context) => HandleAck(payload, context, true);

    private static void HandleTakeRequestOnClient(byte[] payload, MultiplayerPacketContext context)
    {
        if (!Multiplayer.IsClient || !context.SenderIsHost || context.IsLocalEcho || payload.Length != 16) return;
        long reqId = 0;
        int itemId = 0, count = 0;
        Multiplayer.Read(payload, r =>
        {
            reqId = r.ReadInt64();
            itemId = r.ReadInt32();
            count = r.ReadInt32();
        });
        if (reqId <= 0 || itemId is <= 0 or >= 12000 || count <= 0) return;

        int taken = 0;
        int takenInc = 0;
        PlayerInventoryResultStatus status;
        var package = GameMain.mainPlayer?.package;
        if (package == null)
        {
            status = PlayerInventoryResultStatus.Unavailable;
        }
        else
        {
            int takeId = itemId;
            int takeCount = count;
            package.TakeTailItems(ref takeId, ref takeCount, out takenInc);
            taken = takeCount;
            status = taken >= count
                ? PlayerInventoryResultStatus.Succeeded
                : taken > 0
                    ? PlayerInventoryResultStatus.Partial
                    : PlayerInventoryResultStatus.Rejected;
        }

        int remaining = Math.Max(0, count - taken);
        byte[] ack = Multiplayer.Write(w =>
        {
            w.Write(reqId);
            w.Write((byte)status);
            w.Write(taken);
            w.Write(takenInc);
            w.Write(remaining);
        });
        Multiplayer.SendHostRelay(TakeAckPacketId, ack);
    }

    private static void HandleTakeAckOnHost(byte[] payload, MultiplayerPacketContext context) => HandleAck(payload, context, false);

    private static void HandleAck(byte[] payload, MultiplayerPacketContext context, bool give)
    {
        if (!Multiplayer.IsHost || context.IsLocalEcho || context.SenderIsHost || payload.Length != 21) return;
        using var reader = new BinaryReader(new MemoryStream(payload, false));
        long id = reader.ReadInt64();
        var status = (PlayerInventoryResultStatus)reader.ReadByte();
        int actual = reader.ReadInt32(), inc = reader.ReadInt32(), remaining = reader.ReadInt32();
        PendingRequest? request;
        lock (Sync)
        {
            if (!PendingRequests.TryGetValue(id, out request) || request.IsGive != give ||
                context.SenderPlayerId != request.TargetPlayerId) return;
            if ((uint)actual > (uint)request.RequestedCount || remaining != request.RequestedCount - actual ||
                inc < 0 || (actual == 0 && inc != 0) || (give && inc > request.RequestedInc)) return;
            bool valid = status switch
            {
                PlayerInventoryResultStatus.Succeeded => remaining == 0,
                PlayerInventoryResultStatus.Partial => actual > 0 && remaining > 0,
                PlayerInventoryResultStatus.Unavailable or PlayerInventoryResultStatus.Rejected => actual == 0,
                _ => false
            };
            if (!valid) return;
            PendingRequests.Remove(id);
            pendingRequestCount = PendingRequests.Count;
        }

        var result = new PlayerInventoryResult(status, request.TargetPlayerId, request.ItemId,
            request.RequestedCount, actual, inc, remaining);
        string? reconnectKey = request.ReconnectDeliveryKey;
        if (give && !string.IsNullOrEmpty(reconnectKey) && remaining > 0)
        {
            if (status == PlayerInventoryResultStatus.Unavailable)
            {
                EnqueueOfflineDelivery(reconnectKey!, request.ItemId, remaining, request.RequestedInc, request.DeliveryToken);
                ScheduleRetry(request.TargetPlayerId, reconnectKey!);
                InvokeSafe(request.OnResult, new PlayerInventoryResult(
                    PlayerInventoryResultStatus.QueuedForReconnect, request.TargetPlayerId, request.ItemId,
                    request.RequestedCount, 0, 0, remaining, "Target player is not ready; queued for timed retry."));
                return;
            }
            if (status == PlayerInventoryResultStatus.Partial || status == PlayerInventoryResultStatus.Rejected)
            {
                long nextToken = actual > 0 ? NewDeliveryToken() : request.DeliveryToken;
                int remainingInc = Math.Max(0, request.RequestedInc - inc);
                EnqueueOfflineDelivery(reconnectKey!, request.ItemId, remaining, remainingInc, nextToken);
                ScheduleRetry(request.TargetPlayerId, reconnectKey!);
            }
        }
        InvokeSafe(request.OnResult, result);
    }

    private static void HandlePlayerLeft(ushort playerId)
    {
        lock (Sync)
        {
            PendingRetries.RemoveAll(r => r.PlayerId == playerId);
        }
        if (pendingRequestCount == 0) return;


        List<PendingRequest>? affected = null;
        lock (Sync)
        {
            foreach (var req in PendingRequests.Values)
            {
                if (req.TargetPlayerId == playerId)
                {
                    affected ??= new List<PendingRequest>();
                    affected.Add(req);
                }
            }

            if (affected != null)
            {
                for (int i = 0; i < affected.Count; i++)
                {
                    PendingRequests.Remove(affected[i].RequestId);
                }
                pendingRequestCount = PendingRequests.Count;
            }
        }

        if (affected == null) return;
        for (int i = 0; i < affected.Count; i++)
        {
            CompleteAsUnavailable(affected[i], PlayerInventoryResultStatus.Disconnected, "Target player disconnected while inventory request was in flight.");
        }
    }

    private static void HandlePlayerJoined(ushort playerId)
    {
        if (!Multiplayer.IsHost) return;
        if (!Multiplayer.TryGetPlayerState(playerId, out var state) || string.IsNullOrWhiteSpace(state.Username))
        {
            ScheduleRetry(playerId, string.Empty);
            return;
        }

        DeliverPendingForKey(playerId, state.Username);
    }

    internal static void DeliverPendingForKey(ushort playerId, string deliveryKey)
    {
        if (!Multiplayer.IsHost || playerId == 0 || playerId == Multiplayer.LocalPlayerId || string.IsNullOrWhiteSpace(deliveryKey)) return;
        deliveryKey = deliveryKey.Trim();

        List<QueuedDelivery>? toDeliver = null;
        lock (Sync)
        {
            RemovePendingRetryLocked(playerId, deliveryKey);
            for (int i = OfflineDeliveries.Count - 1; i >= 0; i--)
            {
                if (string.Equals(OfflineDeliveries[i].DeliveryKey, deliveryKey, StringComparison.Ordinal))
                {
                    toDeliver ??= new List<QueuedDelivery>();
                    toDeliver.Add(OfflineDeliveries[i]);
                    OfflineDeliveries.RemoveAt(i);
                }
            }
        }

        if (toDeliver == null) return;
        toDeliver.Reverse();
        for (int i = 0; i < toDeliver.Count; i++)
        {
            var entry = toDeliver[i];
            if (!Multiplayer.IsHost || playerId == Multiplayer.LocalPlayerId)
            {
                EnqueueOfflineDelivery(entry.DeliveryKey, entry.ItemId, entry.Count, entry.Inc, entry.DeliveryToken);
                continue;
            }
            if (!IsPlayerOnline(playerId))
            {
                EnqueueOfflineDelivery(entry.DeliveryKey, entry.ItemId, entry.Count, entry.Inc, entry.DeliveryToken);
                ScheduleRetry(playerId, deliveryKey);
                continue;
            }
            RequestGivePlayerItem(
                playerId,
                entry.ItemId,
                entry.Count,
                entry.Inc,
                null,
                entry.DeliveryKey,
                timeoutSeconds: 15f,
                deliveryToken: entry.DeliveryToken);
        }
    }

    private static void HandleSessionChanged(MultiplayerSessionState state)
    {
        if (state.IsActive && state.IsHost)
        {
            lock (Sync)
            {
                CompletedGiveReceipts.Clear();
                CompletedGiveReceiptOrder.Clear();
            }
            return;
        }

        if (!state.IsActive)
        {
            lock (Sync)
            {
                PendingRetries.Clear();
                // Legacy request IDs are only unique within one session.
                int entries = CompletedGiveReceiptOrder.Count;
                while (entries-- > 0)
                {
                    long token = CompletedGiveReceiptOrder.Dequeue();
                    if (token < 0) CompletedGiveReceiptOrder.Enqueue(token);
                    else CompletedGiveReceipts.Remove(token);
                }
            }
        }

        PendingRequest[] active;
        lock (Sync)
        {
            active = PendingRequests.Values.ToArray();
            PendingRequests.Clear();
            pendingRequestCount = 0;
        }

        for (int i = 0; i < active.Length; i++)
        {
            CompleteAsUnavailable(active[i], PlayerInventoryResultStatus.Disconnected, "Multiplayer session ended.");
        }
    }

    private static void CompleteAsUnavailable(PendingRequest req, PlayerInventoryResultStatus status, string message, bool retryWhenOnline = false)
    {
        if (req.IsGive && !string.IsNullOrEmpty(req.ReconnectDeliveryKey))
        {
            EnqueueOfflineDelivery(req.ReconnectDeliveryKey!, req.ItemId, req.RequestedCount, req.RequestedInc, req.DeliveryToken);
            if (retryWhenOnline && Multiplayer.IsHost && IsPlayerOnline(req.TargetPlayerId))
                ScheduleRetry(req.TargetPlayerId, req.ReconnectDeliveryKey!);
            InvokeSafe(req.OnResult, new PlayerInventoryResult(
                PlayerInventoryResultStatus.QueuedForReconnect,
                req.TargetPlayerId,
                req.ItemId,
                req.RequestedCount,
                0,
                0,
                req.RequestedCount,
                message + " Queued for reconnect delivery."));
            return;
        }

        InvokeSafe(req.OnResult, new PlayerInventoryResult(
            status,
            req.TargetPlayerId,
            req.ItemId,
            req.RequestedCount,
            0,
            0,
            req.RequestedCount,
            message));
    }

    private static void EnqueueOfflineDelivery(string deliveryKey, int itemId, int count, int inc, long deliveryToken = 0)
    {
        if (string.IsNullOrWhiteSpace(deliveryKey) || itemId is <= 0 or >= 12000 || count <= 0) return;
        inc = Math.Max(0, inc);
        long token = deliveryToken != 0 ? deliveryToken : NewDeliveryToken();
        lock (Sync)
        {
            for (int i = 0; i < OfflineDeliveries.Count; i++)
            {
                var existing = OfflineDeliveries[i];
                if (existing.DeliveryToken != token ||
                    !string.Equals(existing.DeliveryKey, deliveryKey, StringComparison.Ordinal) ||
                    existing.ItemId != itemId) continue;
                return; // Requeuing the same delivery must never add its quantity twice.
            }

            OfflineDeliveries.Add(new QueuedDelivery
            {
                DeliveryKey = deliveryKey,
                ItemId = itemId,
                Count = count,
                Inc = inc,
                DeliveryToken = token
            });
        }
    }

    private static void RememberGiveReceipt(long cacheKey, PlayerInventoryResult result)
    {
        lock (Sync)
        {
            // A reconnect can assign a new player ID. The host keeps the original delivery token.
            if (CompletedGiveReceipts.ContainsKey(cacheKey)) return;
            while (CompletedGiveReceipts.Count >= MaxCachedGiveAcks && CompletedGiveReceiptOrder.Count > 0)
            {
                CompletedGiveReceipts.Remove(CompletedGiveReceiptOrder.Dequeue());
            }
            CompletedGiveReceipts[cacheKey] = new CachedGiveReceipt
            {
                Status = result.Status,
                ActualCount = result.ActualCount,
                ActualInc = result.ActualInc,
                RemainingCount = result.RemainingCount
            };
            CompletedGiveReceiptOrder.Enqueue(cacheKey);
        }
    }

    private static long CreateDeliveryTokenSeed()
    {
        long seed = BitConverter.ToInt64(Guid.NewGuid().ToByteArray(), 0) | long.MinValue;
        return seed == long.MinValue ? long.MinValue / 2 : seed;
    }

    private static long NewDeliveryToken() => System.Threading.Interlocked.Decrement(ref nextDeliveryToken);

    private static void ScheduleRetry(ushort playerId, string? deliveryKey)
    {
        if (playerId == 0) return;
        deliveryKey = string.IsNullOrWhiteSpace(deliveryKey) ? string.Empty : deliveryKey!.Trim();
        long deadline = ComputeDeadline(RetryIntervalSeconds);
        lock (Sync)
        {
            for (int i = 0; i < PendingRetries.Count; i++)
            {
                if (PendingRetries[i].PlayerId == playerId &&
                    string.Equals(PendingRetries[i].DeliveryKey, deliveryKey, StringComparison.Ordinal))
                {
                    PendingRetries[i].DeadlineTicks = deadline;
                    return;
                }
            }
            PendingRetries.Add(new PendingRetry
            {
                PlayerId = playerId,
                DeliveryKey = deliveryKey,
                DeadlineTicks = deadline
            });
        }
    }

    private static void RemovePendingRetryLocked(ushort playerId, string deliveryKey)
    {
        for (int i = PendingRetries.Count - 1; i >= 0; i--)
        {
            if (PendingRetries[i].PlayerId == playerId &&
                (string.IsNullOrEmpty(PendingRetries[i].DeliveryKey) ||
                 string.Equals(PendingRetries[i].DeliveryKey, deliveryKey, StringComparison.Ordinal)))
            {
                PendingRetries.RemoveAt(i);
            }
        }
    }

    private static string? ResolveDeliveryKey(ushort playerId, string? explicitKey)
    {
        if (!string.IsNullOrWhiteSpace(explicitKey)) return explicitKey!.Trim();
        return null;
    }

    private static bool IsPlayerOnline(ushort playerId)
    {
        if (TryGetPlayerInventory(playerId, out var snapshot))
        {
            return snapshot.IsConnected;
        }

        var players = Multiplayer.Session.Players;
        for (int i = 0; i < players.Count; i++)
        {
            if (players[i] == playerId) return true;
        }
        return false;
    }

    private static long ComputeDeadline(float timeoutSeconds)
    {
        if (float.IsNaN(timeoutSeconds) || float.IsInfinity(timeoutSeconds))
            throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
        double seconds = timeoutSeconds <= 0f ? 10d : Math.Max(0.5d, timeoutSeconds);
        double ticks = seconds * Stopwatch.Frequency;
        if (double.IsNaN(ticks) || double.IsInfinity(ticks) || ticks >= long.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
        long now = Stopwatch.GetTimestamp();
        long delta = (long)ticks;
        if (delta > long.MaxValue - now)
            throw new ArgumentOutOfRangeException(nameof(timeoutSeconds));
        return now + delta;
    }

    private static void InvokeSafe(Action<PlayerInventoryResult>? callback, PlayerInventoryResult result)
    {
        if (callback == null) return;
        try
        {
            callback(result);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException("DSPCore.Multiplayer.Inventory", ex);
        }
    }

    internal sealed class PendingDeliverySaveHandler : IOptionalSaveHandler
    {
        public bool HasData => GetPendingOfflineDeliveryCount() != 0;

        public void Export(BinaryWriter writer)
        {
            (string DeliveryKey, int ItemId, int Count, int Inc, long DeliveryToken)[] snapshot;
            lock (Sync)
            {
                snapshot = OfflineDeliveries.Select(d => (d.DeliveryKey, d.ItemId, d.Count, d.Inc, d.DeliveryToken)).ToArray();
            }

            writer.Write(PendingSaveVersion);
            writer.Write(snapshot.Length);
            for (int i = 0; i < snapshot.Length; i++)
            {
                writer.Write(snapshot[i].DeliveryKey);
                writer.Write(snapshot[i].ItemId);
                writer.Write(snapshot[i].Count);
                writer.Write(snapshot[i].Inc);
                writer.Write(snapshot[i].DeliveryToken);
            }
        }

        public void Import(BinaryReader reader)
        {
            var stream = reader.BaseStream;
            if (stream.Position == stream.Length)
            {
                IntoOtherSave();
                return;
            }
            int version = reader.ReadInt32();
            if (version != PendingSaveVersion && version != LegacyPendingSaveVersion)
                throw new InvalidDataException($"Unknown delivery version {version}.");
            int count = reader.ReadInt32();
            int minimumBytes = version == LegacyPendingSaveVersion ? 14 : 22;
            if (count < 0 || count > (stream.Length - stream.Position) / minimumBytes)
                throw new InvalidDataException("Invalid delivery count.");

            var restored = new List<QueuedDelivery>();
            var tokens = new HashSet<long>();
            for (int i = 0; i < count; i++)
            {
                string key = reader.ReadString().Trim();
                if (stream.Length - stream.Position < minimumBytes - 2)
                    throw new InvalidDataException($"Truncated delivery at index {i}.");
                int savedItemId = reader.ReadInt32();
                int itemId = ProtoIdLoadContext.Current?.MapItem(savedItemId) ?? savedItemId;
                int itemCount = reader.ReadInt32();
                int itemInc = reader.ReadInt32();
                long token = version == LegacyPendingSaveVersion ? NewDeliveryToken() : reader.ReadInt64();
                if (key.Length == 0 || itemId is <= 0 or >= 12000 || itemCount <= 0 || itemInc < 0 || token >= 0 || !tokens.Add(token))
                    throw new InvalidDataException($"Invalid or duplicate delivery at index {i}.");
                restored.Add(new QueuedDelivery
                {
                    DeliveryKey = key, ItemId = itemId, Count = itemCount, Inc = itemInc, DeliveryToken = token
                });
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Trailing delivery data.");
            ReplaceWorld(restored);
        }

        public void IntoOtherSave() => ReplaceWorld(null);

        private static void ReplaceWorld(List<QueuedDelivery>? restored)
        {
            PendingRequest[] cancelled;
            lock (Sync)
            {
                cancelled = PendingRequests.Values.ToArray();
                PendingRequests.Clear();
                pendingRequestCount = 0;
                OfflineDeliveries.Clear();
                PendingRetries.Clear();
                if (restored != null) OfflineDeliveries.AddRange(restored);
            }
            foreach (var request in cancelled)
            {
                InvokeSafe(request.OnResult, new PlayerInventoryResult(PlayerInventoryResultStatus.Disconnected,
                    request.TargetPlayerId, request.ItemId, request.RequestedCount, 0, 0, request.RequestedCount,
                    "World changed before the inventory request was acknowledged."));
            }
        }
    }
}
