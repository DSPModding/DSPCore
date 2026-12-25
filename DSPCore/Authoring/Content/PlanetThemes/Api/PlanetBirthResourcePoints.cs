using System;
using System.Reflection;
using System.Linq.Expressions;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 提供星球出生资源点槽位的能力检测。
/// Provides capability detection for planet birth resource point slots.
/// </summary>
public static class PlanetBirthResourcePoints
{
    /// <summary>
    /// 原版星球数据自带的出生资源点槽位数（槽位 0..1）。
    /// Number of birth resource point slots provided by vanilla planet data (slots 0..1).
    /// </summary>
    public const int VanillaSlotCount = 2;

    /// <summary>
    /// 包含 Preloader 注入字段后的最大出生资源点槽位数（槽位 0..4）。
    /// Maximum birth resource point slot count including preloader-injected fields (slots 0..4).
    /// </summary>
    public const int MaxSlotCount = 5;

    /// <summary>
    /// 当前运行时可用的连续出生资源点槽位数。
    /// Number of contiguous birth resource point slots available at runtime.
    /// </summary>
    public static int AvailableSlotCount => BirthResourcePointFields.PlanetSlotCount;

    /// <summary>
    /// 判断指定槽位在当前进程是否可读写。
    /// Returns whether the given slot can be read and written in the current process.
    /// </summary>
    /// <param name="slot">槽位（0..4）。Slot (0..4).</param>
    /// <returns>槽位可用时返回 true。True when the slot is available.</returns>
    public static bool SupportsSlot(int slot) => BirthResourcePointFields.IsSupported(BirthResourcePointFields.PlanetSlots, slot);

    /// <summary>
    /// 判断 Preloader 注入的槽位 2..4 是否全部可用。
    /// Returns whether all preloader-injected slots 2..4 are available.
    /// </summary>
    public static bool HasInjectedSlots => BirthResourcePointFields.PlanetSlotCount >= MaxSlotCount;
}

public static partial class GameExtensions
{
    /// <summary>
    /// 读取指定槽位的出生资源点坐标。
    /// Reads the birth resource point position of the given slot.
    /// </summary>
    /// <param name="planet">星球数据。Planet data.</param>
    /// <param name="slot">槽位（0..4）。Slot (0..4).</param>
    /// <returns>出生资源点坐标。Birth resource point position.</returns>
    public static Vector3 GetBirthResourcePoint(this PlanetData planet, int slot)
    {
        if (planet == null) throw new ArgumentNullException(nameof(planet));
        ValidateSlot(slot);
        if (!BirthResourcePointFields.TryRead(BirthResourcePointFields.PlanetSlots, planet, slot, out var value))
        {
            throw new NotSupportedException(UnavailableMessage(slot));
        }

        return value;
    }

    /// <summary>
    /// 尝试读取指定槽位的出生资源点坐标。
    /// Tries to read the birth resource point position of the given slot.
    /// </summary>
    /// <param name="planet">星球数据。Planet data.</param>
    /// <param name="slot">槽位（0..4）。Slot (0..4).</param>
    /// <param name="point">出生资源点坐标。Birth resource point position.</param>
    /// <returns>槽位可用时返回 true。True when the slot is available.</returns>
    public static bool TryGetBirthResourcePoint(this PlanetData planet, int slot, out Vector3 point)
    {
        if (planet == null) throw new ArgumentNullException(nameof(planet));
        return BirthResourcePointFields.TryRead(BirthResourcePointFields.PlanetSlots, planet, slot, out point);
    }

    /// <summary>
    /// 写入指定槽位的出生资源点坐标。
    /// Writes the birth resource point position of the given slot.
    /// </summary>
    /// <param name="planet">星球数据。Planet data.</param>
    /// <param name="slot">槽位（0..4）。Slot (0..4).</param>
    /// <param name="position">出生资源点坐标。Birth resource point position.</param>
    public static void SetBirthResourcePoint(this PlanetData planet, int slot, Vector3 position)
    {
        if (planet == null) throw new ArgumentNullException(nameof(planet));
        ValidateSlot(slot);
        if (!BirthResourcePointFields.TryWrite(BirthResourcePointFields.PlanetSlots, planet, slot, position))
        {
            throw new NotSupportedException(UnavailableMessage(slot));
        }
    }

    /// <summary>
    /// 尝试写入指定槽位的出生资源点坐标。
    /// Tries to write the birth resource point position of the given slot.
    /// </summary>
    /// <param name="planet">星球数据。Planet data.</param>
    /// <param name="slot">槽位（0..4）。Slot (0..4).</param>
    /// <param name="position">出生资源点坐标。Birth resource point position.</param>
    /// <returns>槽位可用时返回 true。True when the slot is available.</returns>
    public static bool TrySetBirthResourcePoint(this PlanetData planet, int slot, Vector3 position)
    {
        if (planet == null) throw new ArgumentNullException(nameof(planet));
        return BirthResourcePointFields.TryWrite(BirthResourcePointFields.PlanetSlots, planet, slot, position);
    }

    private static void ValidateSlot(int slot)
    {
        if (slot < 0 || slot >= PlanetBirthResourcePoints.MaxSlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot,
                "Birth resource point slot must be between 0 and " + (PlanetBirthResourcePoints.MaxSlotCount - 1) + ".");
        }
    }

    private static string UnavailableMessage(int slot)
    {
        return "PlanetData.birthResourcePoint" + slot + " is unavailable in this process; slots 2..4 require the DSPCore.Preloader injected birthResourcePoint fields.";
    }
}

/// <summary>
/// 缓存并访问原版与 Preloader 注入的出生资源点字段。
/// Caches and accesses vanilla and preloader-injected birth resource point fields.
/// </summary>
internal static class BirthResourcePointFields
{
    internal sealed record Slot(Type Owner, Func<object, Vector3> Read, Action<object, Vector3> Write);

    internal static readonly Slot?[] PlanetSlots = Resolve(typeof(PlanetData));
    internal static readonly int PlanetSlotCount = CountSupported(PlanetSlots);

    internal static Slot?[] Resolve(Type targetType)
    {
        if (targetType == null) throw new ArgumentNullException(nameof(targetType));

        var fields = new Slot?[PlanetBirthResourcePoints.MaxSlotCount];
        for (var slot = 0; slot < fields.Length; slot++)
        {
            var field = targetType.GetField("birthResourcePoint" + slot, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null && !field.IsInitOnly && field.FieldType == typeof(Vector3))
            {
                var target = Expression.Parameter(typeof(object));
                var point = Expression.Parameter(typeof(Vector3));
                var access = Expression.Field(Expression.Convert(target, targetType), field);
                fields[slot] = new Slot(targetType,
                    Expression.Lambda<Func<object, Vector3>>(access, target).Compile(),
                    Expression.Lambda<Action<object, Vector3>>(Expression.Assign(access, point), target, point).Compile());
            }
        }

        return fields;
    }

    internal static void CopyInjected(Slot?[] fields, object source, object destination)
    {
        for (int i = PlanetBirthResourcePoints.VanillaSlotCount; i < CountSupported(fields); i++)
        {
            var field = fields[i]!;
            field.Write(destination, field.Read(source));
        }
    }

    internal static int CountSupported(Slot?[] fields)
    {
        if (fields == null) return 0;

        var count = 0;
        while (count < fields.Length && count < PlanetBirthResourcePoints.MaxSlotCount && fields[count] != null)
        {
            count++;
        }

        return count;
    }

    internal static bool IsSupported(Slot?[] fields, int slot)
    {
        return fields != null && slot >= 0 && slot < CountSupported(fields);
    }

    internal static bool TryRead(Slot?[] fields, object target, int slot, out Vector3 value)
    {
        value = default;
        if (target == null || fields == null || !IsSupported(fields, slot)) return false;

        var field = fields[slot];
        if (field == null || !field.Owner.IsInstanceOfType(target)) return false;

        value = field.Read(target);
        return true;
    }

    internal static bool TryWrite(Slot?[] fields, object target, int slot, Vector3 value)
    {
        if (target == null || fields == null || !IsSupported(fields, slot)) return false;

        var field = fields[slot];
        if (field == null || !field.Owner.IsInstanceOfType(target)) return false;

        field.Write(target, value);
        return true;
    }
}
