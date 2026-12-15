using System;
using System.Linq.Expressions;
using System.Reflection;
using NebulaAPI;
using NebulaAPI.DataStructures;
using NebulaAPI.Networking;

namespace DSPCore.NebulaAdapter;

/// <summary>
/// 通过缓存反射读取 Nebula 已连接玩家，避免每包重建访问器。
/// Reads Nebula connected players through a cached reflection accessor.
/// </summary>
internal static class NebulaPlayerRoster
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, Func<object, ConcurrentPlayerCollection?>> Accessors = new();

    public static ConcurrentPlayerCollection? Players
    {
        get
        {
            var network = NebulaModAPI.MultiplayerSession?.Network;
            return network == null ? null : Accessors.GetOrAdd(network.GetType(), CreateAccessor)(network);
        }
    }

    public static ushort GetPlayerId(INebulaConnection connection)
    {
        if (connection == null)
        {
            return 0;
        }

        var player = Players?.Get(connection);
        return player?.Data?.PlayerId ?? 0;
    }

    private static Func<object, ConcurrentPlayerCollection?> CreateAccessor(Type networkType)
    {
        var property = networkType.GetProperty("Players", BindingFlags.Instance | BindingFlags.Public);
        if (property == null || !typeof(ConcurrentPlayerCollection).IsAssignableFrom(property.PropertyType))
        {
            return _ => null;
        }

        var network = Expression.Parameter(typeof(object));
        return Expression.Lambda<Func<object, ConcurrentPlayerCollection?>>(
            Expression.Property(Expression.Convert(network, networkType), property), network).Compile();
    }
}
