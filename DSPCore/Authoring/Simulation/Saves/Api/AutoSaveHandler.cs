using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace DSPCore;

internal sealed class AutoSaveHandler<TState> : ICoreSaveHandler where TState : class
{
    private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private readonly string modGuid;
    private readonly TState state;
    private readonly int version;
    private readonly Action<int, TState>? migrate;
    private readonly Action<TState>? intoOtherSave;
    private readonly bool remapProtoIds;
    private readonly List<MemberBinding> members;
    private readonly Dictionary<string, object?> defaults;

    public AutoSaveHandler(
        string modGuid,
        TState state,
        int version,
        Action<int, TState>? migrate,
        Action<TState>? intoOtherSave,
        bool remapProtoIds = true)
    {
        this.modGuid = modGuid;
        this.state = state ?? throw new ArgumentNullException(nameof(state));
        if (version < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(version), "Save schema version cannot be negative.");
        }

        this.version = version;
        this.migrate = migrate;
        this.intoOtherSave = intoOtherSave;
        this.remapProtoIds = remapProtoIds;
        members = DiscoverMembers(typeof(TState));
        var visiting = new HashSet<Type> { typeof(TState) };
        foreach (var member in members)
        {
            EnsureSupportedType(member.ValueType, member.Tag, visiting);
        }

        defaults = members.ToDictionary(
            member => member.Tag,
            member => CloneValue(member.ValueType, member.GetValue(state)),
            StringComparer.Ordinal);
    }

    public void Export(BinaryWriter writer)
    {
        writer.Write(version);
        SaveBlockFormat.WriteBlocks(writer, CreateBlocks());
    }

    public void Import(BinaryReader reader)
    {
        var map = remapProtoIds ? ProtoIdLoadContext.Current : null;
        RestoreDefaults();
        int savedVersion = reader.ReadInt32();
        bool complete = true;
        SaveBlockFormat.ReadBlocks(reader, CreateBlocks(map), (tag, error) =>
        {
            complete = false;
            ReportBlockError(tag, error);
        });
        if (complete) migrate?.Invoke(savedVersion, state);
    }

    public void IntoOtherSave()
    {
        RestoreDefaults();
        intoOtherSave?.Invoke(state);
    }

    private IEnumerable<SaveBlock> CreateBlocks(ProtoIdRemapTable? map = null)
    {
        foreach (var member in members)
        {
            yield return new SaveBlock(
                member.Tag,
                writer => WriteValue(writer, member.ValueType, member.GetValue(state)),
                reader => member.SetValue(state, ReadValue(reader, member.ValueType, defaults[member.Tag],
                    new ReadContext(member.Tag, map), member.Proto)));
        }
    }

    private void RestoreDefaults()
    {
        foreach (var member in members)
        {
            member.SetValue(state, CloneValue(member.ValueType, defaults[member.Tag]));
        }
    }

    private void ReportBlockError(string tag, Exception exception)
    {
        DspCore.Errors.ReportException(modGuid, exception);
        DspCore.Logger?.LogError($"{modGuid} auto save field {tag} import failed: {exception}");
    }

    private static List<MemberBinding> DiscoverMembers(Type stateType)
    {
        var bindings = new List<MemberBinding>();
        for (Type? type = stateType; type != null; type = type.BaseType)
        foreach (var field in type.GetFields(MemberFlags | BindingFlags.DeclaredOnly))
        {
            var attribute = field.GetCustomAttribute<CoreSaveFieldAttribute>();
            var proto = ProtoFields.Discover(field, field.FieldType, attribute);
            if (attribute == null)
            {
                continue;
            }

            if (field.IsInitOnly)
            {
                throw new InvalidOperationException($"Auto save field {stateType.FullName}.{field.Name} is readonly.");
            }

            bindings.Add(MemberBinding.ForField(attribute, field, proto));
        }

        foreach (var property in stateType.GetProperties(MemberFlags))
        {
            var attribute = property.GetCustomAttribute<CoreSaveFieldAttribute>();
            var proto = ProtoFields.Discover(property, property.PropertyType, attribute);
            if (attribute == null)
            {
                continue;
            }

            if (property.GetIndexParameters().Length != 0)
            {
                throw new InvalidOperationException($"Auto save property {stateType.FullName}.{property.Name} cannot be indexed.");
            }

            if (property.GetGetMethod(true) == null || property.GetSetMethod(true) == null)
            {
                throw new InvalidOperationException($"Auto save property {stateType.FullName}.{property.Name} must have getter and setter.");
            }

            bindings.Add(MemberBinding.ForProperty(attribute, property, proto));
        }

        var duplicates = bindings.GroupBy(member => member.Tag, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicates != null)
        {
            throw new InvalidOperationException($"Auto save tag {duplicates.Key} is declared more than once on {stateType.FullName}.");
        }

        if (bindings.Count == 0)
        {
            throw new InvalidOperationException($"Auto save state {stateType.FullName} does not declare any [CoreSaveField] members.");
        }

        return bindings.OrderBy(member => member.Order).ThenBy(member => member.Tag, StringComparer.Ordinal).ToList();
    }

    private static void EnsureSupportedType(Type type, string memberName, HashSet<Type> visiting)
    {
        if (IsScalarType(type))
        {
            return;
        }

        if (type.IsArray && type.GetArrayRank() == 1)
        {
            EnsureSupportedType(type.GetElementType()!, memberName, visiting);
            return;
        }

        if (TryGetGenericCollectionElement(type, typeof(List<>), out var listElement))
        {
            EnsureSupportedType(listElement, memberName, visiting);
            return;
        }

        if (TryGetGenericCollectionElement(type, typeof(HashSet<>), out var setElement))
        {
            EnsureSupportedType(setElement, memberName, visiting);
            return;
        }

        if (TryGetDictionaryTypes(type, out var keyType, out var valueType))
        {
            EnsureSupportedType(keyType, memberName, visiting);
            EnsureSupportedType(valueType, memberName, visiting);
            return;
        }

        if (IsNestedSaveObject(type))
        {
            if (!visiting.Add(type))
            {
                throw new InvalidOperationException($"Recursive auto save member {memberName} references {type.FullName}.");
            }

            foreach (var nested in DiscoverMembers(type))
            {
                EnsureSupportedType(nested.ValueType, $"{type.Name}.{nested.Tag}", visiting);
            }

            visiting.Remove(type);
            return;
        }

        throw new InvalidOperationException($"Auto save member {memberName} has unsupported type {type.FullName}.");
    }

    private static bool IsScalarType(Type type)
    {
        var valueType = Nullable.GetUnderlyingType(type) ?? type;
        return valueType == typeof(bool) ||
            valueType == typeof(byte) ||
            valueType == typeof(short) ||
            valueType == typeof(int) ||
            valueType == typeof(long) ||
            valueType == typeof(float) ||
            valueType == typeof(double) ||
            valueType == typeof(string) ||
            valueType.IsEnum;
    }

    private static bool TryGetGenericCollectionElement(Type type, Type genericDefinition, out Type elementType)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == genericDefinition)
        {
            elementType = type.GetGenericArguments()[0];
            return true;
        }

        elementType = null!;
        return false;
    }

    private static bool TryGetDictionaryTypes(Type type, out Type keyType, out Type valueType)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Dictionary<,>))
        {
            var args = type.GetGenericArguments();
            keyType = args[0];
            valueType = args[1];
            return true;
        }

        keyType = null!;
        valueType = null!;
        return false;
    }

    private static bool IsNestedSaveObject(Type type)
    {
        if (type.IsAbstract || type.IsInterface || type == typeof(object))
        {
            return false;
        }

        if (!type.IsValueType && type.GetConstructor(MemberFlags, null, Type.EmptyTypes, null) == null)
        {
            return false;
        }

        return type.GetFields(MemberFlags).Any(field => field.GetCustomAttribute<CoreSaveFieldAttribute>() != null) ||
               type.GetProperties(MemberFlags).Any(prop => prop.GetCustomAttribute<CoreSaveFieldAttribute>() != null);
    }

    private static object CreateKeyedCollection(Type type, object? template)
    {
        if (template == null) return Activator.CreateInstance(type)!;
        var comparer = type.GetProperty("Comparer")!;
        return type.GetConstructor(new[] { comparer.PropertyType })!.Invoke(new[] { comparer.GetValue(template) });
    }

    private static object? CloneValue(Type type, object? value)
    {
        if (value == null || IsScalarType(type))
        {
            return value;
        }

        if (type.IsArray && value is Array sourceArray)
        {
            var elementType = type.GetElementType()!;
            var cloned = Array.CreateInstance(elementType, sourceArray.Length);
            for (var i = 0; i < sourceArray.Length; i++)
            {
                cloned.SetValue(CloneValue(elementType, sourceArray.GetValue(i)), i);
            }

            return cloned;
        }

        if (TryGetGenericCollectionElement(type, typeof(List<>), out var listElement) && value is IList sourceList)
        {
            var cloned = (IList)Activator.CreateInstance(type)!;
            for (var i = 0; i < sourceList.Count; i++)
            {
                cloned.Add(CloneValue(listElement, sourceList[i]));
            }

            return cloned;
        }

        if (TryGetGenericCollectionElement(type, typeof(HashSet<>), out var setElement) && value is IEnumerable sourceSet)
        {
            var cloned = CreateKeyedCollection(type, value);
            var addMethod = type.GetMethod("Add", new[] { setElement })!;
            foreach (var item in sourceSet)
            {
                if (addMethod.Invoke(cloned, new[] { CloneValue(setElement, item) }) is false)
                    throw new InvalidOperationException($"Duplicate auto save default after cloning {type.FullName}.");
            }

            return cloned;
        }

        if (TryGetDictionaryTypes(type, out var keyType, out var valueType) && value is IDictionary sourceDict)
        {
            var cloned = (IDictionary)CreateKeyedCollection(type, value);
            foreach (DictionaryEntry entry in sourceDict)
            {
                cloned.Add(CloneValue(keyType, entry.Key)!, CloneValue(valueType, entry.Value));
            }

            return cloned;
        }

        if (IsNestedSaveObject(type))
        {
            var cloned = Activator.CreateInstance(type, nonPublic: true)!;
            foreach (var member in DiscoverMembers(type))
            {
                member.SetValue(cloned, CloneValue(member.ValueType, member.GetValue(value)));
            }

            return cloned;
        }

        return value;
    }

    private static void WriteValue(BinaryWriter writer, Type type, object? value)
    {
        var valueType = Nullable.GetUnderlyingType(type) ?? type;
        bool isNullable = Nullable.GetUnderlyingType(type) != null;
        if (isNullable)
        {
            writer.Write(value != null);
            if (value == null)
            {
                return;
            }
        }

        if (valueType == typeof(bool))
        {
            writer.Write((bool)value!);
            return;
        }

        if (valueType == typeof(byte))
        {
            writer.Write((byte)value!);
            return;
        }

        if (valueType == typeof(short))
        {
            writer.Write((short)value!);
            return;
        }

        if (valueType == typeof(int))
        {
            writer.Write((int)value!);
            return;
        }

        if (valueType == typeof(long))
        {
            writer.Write((long)value!);
            return;
        }

        if (valueType == typeof(float))
        {
            writer.Write((float)value!);
            return;
        }

        if (valueType == typeof(double))
        {
            writer.Write((double)value!);
            return;
        }

        if (valueType == typeof(string))
        {
            // A redundant zero length is never emitted by BinaryWriter. Older readers see an empty string.
            if (value == null) writer.Write((ushort)0x0080);
            else writer.Write((string)value);
            return;
        }

        if (valueType.IsEnum)
        {
            if (Enum.GetUnderlyingType(valueType) == typeof(ulong))
                writer.Write(Convert.ToUInt64(value, CultureInfo.InvariantCulture));
            else
                writer.Write(Convert.ToInt64(value, CultureInfo.InvariantCulture));
            return;
        }

        if (valueType.IsArray && valueType.GetArrayRank() == 1)
        {
            if (value is not Array array)
            {
                writer.Write(-1);
                return;
            }

            var elementType = valueType.GetElementType()!;
            writer.Write(array.Length);
            for (var i = 0; i < array.Length; i++)
            {
                WriteValue(writer, elementType, array.GetValue(i));
            }

            return;
        }

        if (TryGetGenericCollectionElement(valueType, typeof(List<>), out var listElement))
        {
            if (value is not IList list)
            {
                writer.Write(-1);
                return;
            }

            writer.Write(list.Count);
            for (var i = 0; i < list.Count; i++)
            {
                WriteValue(writer, listElement, list[i]);
            }

            return;
        }

        if (TryGetGenericCollectionElement(valueType, typeof(HashSet<>), out var setElement))
        {
            if (value is not IEnumerable enumerable)
            {
                writer.Write(-1);
                return;
            }

            var items = new List<object?>();
            foreach (var item in enumerable)
            {
                items.Add(item);
            }

            writer.Write(items.Count);
            for (var i = 0; i < items.Count; i++)
            {
                WriteValue(writer, setElement, items[i]);
            }

            return;
        }

        if (TryGetDictionaryTypes(valueType, out var dictKeyType, out var dictValueType))
        {
            if (value is not IDictionary dictionary)
            {
                writer.Write(-1);
                return;
            }

            writer.Write(dictionary.Count);
            foreach (DictionaryEntry entry in dictionary)
            {
                WriteValue(writer, dictKeyType, entry.Key);
                WriteValue(writer, dictValueType, entry.Value);
            }

            return;
        }

        if (IsNestedSaveObject(valueType))
        {
            writer.Write(value != null);
            if (value == null)
            {
                return;
            }

            var nestedMembers = DiscoverMembers(valueType);
            SaveBlockFormat.WriteBlocks(writer, nestedMembers.Select(member =>
                new SaveBlock(
                    member.Tag,
                    blockWriter => WriteValue(blockWriter, member.ValueType, member.GetValue(value)),
                    _ => { })));
            return;
        }

        throw new InvalidOperationException($"Unsupported auto save value type {type.FullName}.");
    }

    private static int ReadCollectionCount(BinaryReader reader, int minimumBytes = 1)
    {
        int count = reader.ReadInt32();
        // Only -1 encodes null. Each element has at least one byte, including nullable values.
        if (count < -1 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / minimumBytes)
            throw new InvalidDataException($"Invalid auto save collection count {count}.");
        return count;
    }

    private sealed class ReadContext
    {
        private readonly string tag;
        private readonly ProtoIdRemapTable? map;

        internal ReadContext(string tag, ProtoIdRemapTable? map)
        {
            this.tag = tag;
            this.map = map;
        }

        // Nested objects can contribute to equality even when the containing set or key has no marker.
        internal int Changes { get; private set; }

        internal int Map(ProtoKind? kind, int id)
        {
            if (map == null || !kind.HasValue) return id;
            if (!map.TryMap(kind.Value, id, out int result))
                throw new SaveImportRejectedException($"Missing {kind} ID {id} in auto save field {tag}.");
            if (result != id) Changes++;
            return result;
        }

        internal Exception Duplicate(string entry, bool remapped) => remapped
            ? new SaveImportRejectedException($"Duplicate {entry} after remapping auto save field {tag}.")
            : new InvalidDataException($"Duplicate {entry} in auto save field {tag}.");
    }

    private static object? ElementTemplate(object? template, int index) =>
        template is IList items && index < items.Count ? items[index] : null;

    private static object? ReadValue(BinaryReader reader, Type type, object? template, ReadContext context, ProtoFields proto)
    {
        var valueType = Nullable.GetUnderlyingType(type) ?? type;
        bool isNullable = Nullable.GetUnderlyingType(type) != null;
        if (isNullable && !reader.ReadBoolean())
        {
            return null;
        }

        if (valueType == typeof(bool))
        {
            return reader.ReadBoolean();
        }

        if (valueType == typeof(byte))
        {
            return reader.ReadByte();
        }

        if (valueType == typeof(short))
        {
            return reader.ReadInt16();
        }

        if (valueType == typeof(int))
        {
            return context.Map(proto.Id, reader.ReadInt32());
        }

        if (valueType == typeof(long))
        {
            return reader.ReadInt64();
        }

        if (valueType == typeof(float))
        {
            return reader.ReadSingle();
        }

        if (valueType == typeof(double))
        {
            return reader.ReadDouble();
        }

        if (valueType == typeof(string))
        {
            long start = reader.BaseStream.Position;
            var text = reader.ReadString();
            return text.Length == 0 && reader.BaseStream.Position - start == 2 ? null : text;
        }

        if (valueType.IsEnum)
        {
            return Enum.GetUnderlyingType(valueType) == typeof(ulong)
                ? Enum.ToObject(valueType, reader.ReadUInt64())
                : Enum.ToObject(valueType, reader.ReadInt64());
        }

        if (valueType.IsArray && valueType.GetArrayRank() == 1)
        {
            var length = ReadCollectionCount(reader);
            if (length == -1) return null;

            var elementType = valueType.GetElementType()!;
            var array = Array.CreateInstance(elementType, length);
            for (var i = 0; i < length; i++)
            {
                array.SetValue(ReadValue(reader, elementType, ElementTemplate(template, i), context, proto), i);
            }

            return array;
        }

        if (TryGetGenericCollectionElement(valueType, typeof(List<>), out var listElement))
        {
            var count = ReadCollectionCount(reader);
            if (count == -1) return null;

            var list = (IList)Activator.CreateInstance(valueType)!;
            for (var i = 0; i < count; i++)
            {
                list.Add(ReadValue(reader, listElement, ElementTemplate(template, i), context, proto));
            }

            return list;
        }

        if (TryGetGenericCollectionElement(valueType, typeof(HashSet<>), out var setElement))
        {
            var count = ReadCollectionCount(reader);
            if (count == -1) return null;

            var set = CreateKeyedCollection(valueType, template);
            int beforeSet = context.Changes;
            var addMethod = valueType.GetMethod("Add", new[] { setElement })!;
            for (var i = 0; i < count; i++)
            {
                var item = ReadValue(reader, setElement, null, context, proto);
                if (addMethod.Invoke(set, new[] { item }) is false)
                    throw context.Duplicate("set element", context.Changes != beforeSet);
            }

            return set;
        }

        if (TryGetDictionaryTypes(valueType, out var dictKeyType, out var dictValueType))
        {
            var count = ReadCollectionCount(reader, 2);
            if (count == -1) return null;

            var dictionary = (IDictionary)CreateKeyedCollection(valueType, template);
            bool remappedKeys = false;
            for (var i = 0; i < count; i++)
            {
                int beforeKey = context.Changes;
                var key = ReadValue(reader, dictKeyType, null, context, new ProtoFields(proto.Key))
                    ?? throw new InvalidDataException("Null auto save dictionary key.");
                remappedKeys |= context.Changes != beforeKey;
                if (dictionary.Contains(key)) throw context.Duplicate("dictionary key", remappedKeys);
                var valueTemplate = (template as IDictionary)?[key];
                var val = ReadValue(reader, dictValueType, valueTemplate, context, new ProtoFields(proto.Value));
                dictionary.Add(key, val);
            }

            return dictionary;
        }

        if (IsNestedSaveObject(valueType))
        {
            if (!reader.ReadBoolean())
            {
                return null;
            }

            var instance = CloneValue(valueType, template) ?? Activator.CreateInstance(valueType, nonPublic: true)!;
            var nestedMembers = DiscoverMembers(valueType);
            SaveBlockFormat.ReadBlocks(reader, nestedMembers.Select(member =>
                new SaveBlock(
                    member.Tag,
                    _ => { },
                    blockReader => member.SetValue(instance, ReadValue(blockReader, member.ValueType,
                        member.GetValue(template ?? instance), context, member.Proto)))),
                (tag, error) => throw new InvalidDataException($"Invalid nested save field: {tag}.", error));
            return instance;
        }

        throw new InvalidOperationException($"Unsupported auto save value type {type.FullName}.");
    }

    private readonly record struct ProtoFields(ProtoKind? Id, ProtoKind? Key = null, ProtoKind? Value = null)
    {
        internal static ProtoFields Discover(MemberInfo member, Type type, CoreSaveFieldAttribute? field)
        {
            var proto = new ProtoFields(member.GetCustomAttribute<CoreSaveProtoIdAttribute>()?.Kind,
                member.GetCustomAttribute<CoreSaveProtoKeyAttribute>()?.Kind,
                member.GetCustomAttribute<CoreSaveProtoValueAttribute>()?.Kind);
            if (proto == default) return proto;

            string name = $"{member.DeclaringType?.FullName}.{member.Name}";
            if (field == null) throw new InvalidOperationException($"Auto save proto member {name} requires [CoreSaveField].");
            if (proto.Id.HasValue) ValidateId(name, type, proto.Id.Value);
            if (proto.Key.HasValue || proto.Value.HasValue)
            {
                if (!TryGetDictionaryTypes(type, out var keyType, out var valueType))
                    throw new InvalidOperationException($"Auto save proto key or value on {name} requires a dictionary.");
                if (proto.Key.HasValue) ValidateId(name, keyType, proto.Key.Value);
                if (proto.Value.HasValue) ValidateId(name, valueType, proto.Value.Value);
            }
            return proto;
        }

        private static void ValidateId(string name, Type type, ProtoKind kind)
        {
            if (kind == ProtoKind.Unknown || !Enum.IsDefined(typeof(ProtoKind), kind))
                throw new InvalidOperationException($"Invalid auto save proto kind {kind} on {name}.");
            while (true)
            {
                if (type == typeof(int) || type == typeof(int?)) return;
                if (type.IsArray && type.GetArrayRank() == 1) type = type.GetElementType()!;
                else if (TryGetGenericCollectionElement(type, typeof(List<>), out var element) ||
                    TryGetGenericCollectionElement(type, typeof(HashSet<>), out element)) type = element;
                else throw new InvalidOperationException($"Auto save proto member {name} requires int or int? IDs.");
            }
        }
    }

    private sealed class MemberBinding
    {
        private readonly Func<object, object?> getValue;
        private readonly Action<object, object?> setValue;

        private MemberBinding(
            string tag,
            int order,
            Type valueType,
            ProtoFields proto,
            Func<object, object?> getValue,
            Action<object, object?> setValue)
        {
            Tag = tag;
            Order = order;
            ValueType = valueType;
            Proto = proto;
            this.getValue = getValue;
            this.setValue = setValue;
        }

        public string Tag { get; }

        public int Order { get; }

        public Type ValueType { get; }

        public ProtoFields Proto { get; }

        public static MemberBinding ForField(CoreSaveFieldAttribute attribute, FieldInfo field, ProtoFields proto)
        {
            return new MemberBinding(
                attribute.Tag,
                attribute.Order,
                field.FieldType,
                proto,
                target => field.GetValue(target),
                (target, value) => field.SetValue(target, value));
        }

        public static MemberBinding ForProperty(CoreSaveFieldAttribute attribute, PropertyInfo property, ProtoFields proto)
        {
            return new MemberBinding(
                attribute.Tag,
                attribute.Order,
                property.PropertyType,
                proto,
                target => property.GetValue(target, null),
                (target, value) => property.SetValue(target, value, null));
        }

        public object? GetValue(object target)
        {
            return getValue(target);
        }

        public void SetValue(object target, object? value)
        {
            setValue(target, value);
        }
    }
}
