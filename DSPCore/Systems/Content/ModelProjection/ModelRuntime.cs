using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;

namespace DSPCore;

internal static class ModelRuntime
{
    private static bool applied;
    private static readonly object SharedMaterialGate = new();
    private static System.Runtime.CompilerServices.ConditionalWeakTable<UnityEngine.Material, object> sharedMaterials = new();
    private static readonly object SharedMaterialMarker = new();
    // A clone can still fail registration after its source has been selected.
    private static System.Runtime.CompilerServices.ConditionalWeakTable<ModelProto, PrefabConfiguration> configurations = new();

    private sealed class PrefabConfiguration
    {
        internal ModelProto? Source;
        internal Action<PrefabDesc>? Configure;
        internal bool Failed;
    }

    internal static bool IsApplied
    {
        get { lock (StableProtoIdRuntime.SyncRoot) return applied; }
    }

    internal static void MarkSharedMaterial(UnityEngine.Material? material)
    {
        if (material == null) return;
        lock (SharedMaterialGate)
        {
            if (!sharedMaterials.TryGetValue(material, out _))
                sharedMaterials.Add(material, SharedMaterialMarker);
        }
    }

    private static bool IsSharedMaterial(UnityEngine.Material material)
    {
        lock (SharedMaterialGate) return sharedMaterials.TryGetValue(material, out _);
    }

    internal static void OnPrefab(ModelProto model, Action<PrefabDesc> configure)
    {
        var configuration = configurations.GetOrCreateValue(model);
        if (configuration.Failed) throw new InvalidOperationException($"Prefab configuration failed for model {model.ID}.");
        configuration.Configure += configure;
    }

    internal static void DiscardPrefabConfiguration(ModelProto model) => configurations.Remove(model);

    internal static bool NeedsPreload(ModelProto model) => model.prefabDesc == null &&
        (!configurations.TryGetValue(model, out var pending) || pending.Source == null && !pending.Failed);

    private static bool ConfigurationFailed(ModelProto model) =>
        configurations.TryGetValue(model, out var state) && state.Failed;

    internal static void ConfigurePrefab(ModelProto model)
    {
        if (!configurations.TryGetValue(model, out var pending) || pending.Failed) return;
        configurations.Remove(model);
        try
        {
            if (pending.Source is { } source)
            {
                if (!ReferenceEquals(LDB.models.Select(source.ID), source))
                    throw new InvalidOperationException($"Source model {source.ID} was not registered for clone {model.ID}.");
                // Registered sources precede their clones. Existing LDB models may still await configuration.
                if (NeedsPreload(source) && !DspCore.ProtoRegistration.HasModel(source.ID)) source.Preload();
                ConfigurePrefab(source);
                if (source.prefabDesc == null || ReferenceEquals(source.prefabDesc, PrefabDesc.none) || ConfigurationFailed(source))
                    throw new InvalidOperationException($"Cannot clone unavailable prefab {source.ID} for model {model.ID}.");
                CopyPrivateModelPaths(source, model);
                model.prefabDesc = ClonePrefab(source.prefabDesc)!;
                model.prefabDesc.modelIndex = model.ID;
            }
            if (model.prefabDesc == null || ReferenceEquals(model.prefabDesc, PrefabDesc.none))
                throw new InvalidOperationException($"Missing prefab for model {model.ID} ({model.PrefabPath}).");
            pending.Configure?.Invoke(model.prefabDesc);
        }
        catch
        {
            // A later cache rebuild must not silently reload the raw prefab for a failed clone.
            configurations.Remove(model);
            configurations.Add(model, new PrefabConfiguration { Failed = true });
            throw;
        }
    }

    public static void Apply()
    {
        lock (StableProtoIdRuntime.SyncRoot)
        {
            if (applied) return;
            applied = true;
        }
        // Existing LDB models never pass through registered-proto preload.
        if (LDB.models.dataArray is { } existing)
        {
            foreach (var model in existing)
            {
                if (model?.prefabDesc == null) continue;
                try { ConfigurePrefab(model); }
                catch (Exception ex)
                {
                    DspCore.Errors.ReportException("DSPCore.ModelRuntime", ex, new ErrorDiagnosticContext(ProtoId: model.ID));
                }
            }
        }
        var descriptors = DspCore.Models.GetAll();
        if (descriptors.Count == 0) return;

        // Vanilla Select uses dataIndices, which is rebuilt only after the batch.
        var list = (LDB.models.dataArray ?? Array.Empty<ModelProto>()).ToList();
        var indices = ProtoRegistrationRuntime.IndexById(list);
        var changed = false;
        foreach (var descriptor in descriptors)
        {
            try
            {
                changed |= ApplyDescriptor(descriptor, list, indices);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
                DspCore.Logger?.LogError($"Failed to apply DSPCore model {descriptor.ModelIndex}: {ex}");
            }
        }

        if (changed)
        {
            LDB.models.dataArray = list.ToArray();
            RebuildModelArray();
        }
    }

    private static bool ApplyDescriptor(ModelDescriptor descriptor, List<ModelProto> list, Dictionary<int, int> indices)
    {
        ModelProto clone;
        if (descriptor.PrefabPath != null)
        {
            if (indices.ContainsKey(descriptor.ModelIndex)) throw new InvalidOperationException($"Model {descriptor.ModelIndex} already exists.");
            clone = new ModelProto { ID = descriptor.ModelIndex, PrefabPath = descriptor.PrefabPath, Name = descriptor.PrefabPath, SID = descriptor.PrefabPath };
            descriptor.ConfigureModel?.Invoke(clone);
            if (!VirtualIconRegistry.TryResolveAsset(clone.PrefabPath, typeof(UnityEngine.GameObject), out _))
                throw new InvalidOperationException($"Missing mounted prefab {clone.PrefabPath}.");
            clone.Preload();
            if (clone.prefabDesc == null || ReferenceEquals(clone.prefabDesc, PrefabDesc.none))
                throw new InvalidOperationException($"Model {clone.ID} cannot load {clone.PrefabPath}.");
            ApplyImportedMaterials(clone.prefabDesc, descriptor.Materials);
        }
        else
        {
            if (!indices.TryGetValue(descriptor.SourceModelIndex, out var sourceIndex))
            {
                DspCore.Logger?.LogWarning($"DSPCore model source {descriptor.SourceModelIndex} was not found.");
                return false;
            }
            var source = list[sourceIndex];
            if (NeedsPreload(source) && !string.IsNullOrEmpty(source.PrefabPath)) source.Preload();
            ConfigurePrefab(source);
            if (ConfigurationFailed(source) || ReferenceEquals(source.prefabDesc, PrefabDesc.none) ||
                source.prefabDesc == null && !string.IsNullOrEmpty(source.PrefabPath))
                throw new InvalidOperationException($"Missing source prefab for model {source.ID} ({source.PrefabPath}).");
            clone = CloneModel(source, descriptor.ModelIndex);
            descriptor.ConfigureModel?.Invoke(clone);
        }
        if (clone.ID != descriptor.ModelIndex) throw new InvalidOperationException("Model configuration changed the assigned ID.");
        if (clone.prefabDesc != null)
        {
            ConfigurePrefab(clone);
            descriptor.ConfigurePrefab?.Invoke(clone.prefabDesc);
            if (descriptor.MaterialOverrides.Count != 0)
            {
                MaterialOverrideRuntime.Apply(clone.prefabDesc, descriptor.MaterialOverrides, clone.ID);
            }
        }
        else if (descriptor.MaterialOverrides.Count != 0)
        {
            throw new InvalidOperationException($"Model {clone.ID} has no prefab for material overrides.");
        }

        if (indices.TryGetValue(descriptor.ModelIndex, out var index))
        {
            list[index] = clone;
            return true;
        }
        StableProtoIdRuntime.Activate(ProtoKind.Model, clone.ID, descriptor.OwnerModGuid, clone.PrefabPath ?? string.Empty, useAssignment: false);
        indices.Add(descriptor.ModelIndex, list.Count);
        list.Add(clone);
        return true;
    }

    internal static void ApplyImportedMaterials(PrefabDesc prefab, UnityEngine.Material[]? materials)
    {
        if (materials == null || materials.Length == 0) return;
        prefab.materials = (UnityEngine.Material[])materials.Clone();
        foreach (var material in prefab.materials) MarkSharedMaterial(material);
        if (prefab.lodMaterials is { Length: > 0 } layers) layers[0] = prefab.materials;
    }

    internal static void Recolor(PrefabDesc prefab, UnityEngine.Color32 color, int slot)
    {
        int property = UnityEngine.Shader.PropertyToID("_Color");
        // A material can also be referenced by an untouched slot, a blueprint or a mounted bundle.
        var tinted = new Dictionary<UnityEngine.Material, UnityEngine.Material>(MaterialReferenceComparer.Instance);
        var untouched = new HashSet<UnityEngine.Material>(MaterialReferenceComparer.Instance);
        void Preserve(UnityEngine.Material[]? row, int except)
        {
            if (row == null) return;
            for (int i = 0; i < row.Length; i++)
                if (i != except && row[i] != null) untouched.Add(row[i]);
        }
        Preserve(prefab.materials, slot);
        if (prefab.lodMaterials != null)
            foreach (var row in prefab.lodMaterials) Preserve(row, slot);
        if (prefab.lodBlueprintMaterials != null)
            foreach (var row in prefab.lodBlueprintMaterials) Preserve(row, -1);

        void Tint(UnityEngine.Material[]? row)
        {
            if (row == null || slot >= row.Length || row[slot] == null || !row[slot].HasProperty(property)) return;
            var original = row[slot];
            if (!tinted.TryGetValue(original, out var replacement))
            {
                replacement = IsSharedMaterial(original) || untouched.Contains(original)
                    ? new UnityEngine.Material(original) : original;
                replacement.SetColor(property, color);
                tinted.Add(original, replacement);
            }
            row[slot] = replacement;
        }

        Tint(prefab.materials);
        if (prefab.lodMaterials != null)
            foreach (var row in prefab.lodMaterials) Tint(row);
        if (tinted.Count == 0) throw new InvalidOperationException($"No _Color material at slot {slot}.");
    }

    internal static ModelProto CloneForRegistration(ModelProto source)
    {
        bool pending = configurations.TryGetValue(source, out var configuration);
        if (ReferenceEquals(source.prefabDesc, PrefabDesc.none) || configuration?.Failed == true ||
            source.prefabDesc == null && string.IsNullOrWhiteSpace(source.PrefabPath) && configuration?.Source == null)
            throw new InvalidOperationException($"Model {source.ID} has no usable prefab to clone.");
        if (source.prefabDesc != null && !pending) return CloneModel(source, 0);

        var clone = CopyModelFields(source, 0);
        configurations.Add(clone, new PrefabConfiguration { Source = source });
        return clone;
    }

    private static ModelProto CopyModelFields(ModelProto source, int id)
    {
        var clone = new ModelProto();
        CopyPublicFields(source, clone);
        CopyPrivateModelPaths(source, clone);
        clone.ID = id;
        clone.name = clone.Name;
        clone.sid = clone.SID;
        clone.prefabDesc = null;
        return clone;
    }

    internal static ModelProto CloneModel(ModelProto source, int id)
    {
        var clone = CopyModelFields(source, id);
        clone.prefabDesc = ClonePrefab(source.prefabDesc);
        if (clone.prefabDesc != null)
        {
            clone.prefabDesc.modelIndex = id;
        }
        return clone;
    }

    private static void RebuildModelArray()
    {
        var models = LDB.models;
        if (models == null)
        {
            return;
        }

        var onAfterDeserialize = AccessTools.Method(models.GetType(), "OnAfterDeserialize", Type.EmptyTypes);
        if (onAfterDeserialize != null)
        {
            onAfterDeserialize.Invoke(models, null);
            return;
        }

        var modelArrayField = AccessTools.Field(models.GetType(), "modelArray");
        if (modelArrayField == null || models.dataArray == null)
        {
            return;
        }

        var maxId = 0;
        foreach (var model in models.dataArray)
        {
            if (model != null && model.ID > maxId)
            {
                maxId = model.ID;
            }
        }

        var modelArray = new ModelProto[maxId + 1];
        foreach (var model in models.dataArray)
        {
            if (model != null && model.ID >= 0 && model.ID < modelArray.Length)
            {
                modelArray[model.ID] = model;
            }
        }

        modelArrayField.SetValue(models, modelArray);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PrefabDesc, List<object>> Borrowed = new();

    private static PrefabDesc? ClonePrefab(PrefabDesc? source)
    {
        if (source == null)
        {
            return null;
        }

#pragma warning disable SYSLIB0050
        var clone = (PrefabDesc)FormatterServices.GetUninitializedObject(typeof(PrefabDesc));
#pragma warning restore SYSLIB0050
        CopyPublicFields(source, clone, new Dictionary<UnityEngine.Material, UnityEngine.Material>(MaterialReferenceComparer.Instance));
        // 在作者回调改写数组之前记录借用的对象，释放时按引用而非槽位区分。
        var borrowed = new List<object>();
        if (clone.lodMeshes != null) borrowed.AddRange(clone.lodMeshes);
        if (clone.lodVertas != null) borrowed.AddRange(clone.lodVertas);
        if (clone.starmapVerta != null) borrowed.Add(clone.starmapVerta);
        if (borrowed.Count != 0) Borrowed.Add(clone, borrowed);
        return clone;
    }

    internal static void DetachBorrowedResources(PrefabDesc prefab)
    {
        if (!Borrowed.TryGetValue(prefab, out var borrowed)) return;
        bool IsBorrowed(object value)
        {
            foreach (var item in borrowed)
                if (ReferenceEquals(item, value)) return true;
            return false;
        }

        // 回调可能把字段重新指向源数组，因此不能就地清空槽位。
        T[]? Owned<T>(T[]? resources) where T : class
        {
            if (resources == null) return null;
            var owned = (T[])resources.Clone();
            for (int i = 0; i < owned.Length; i++)
                if (IsBorrowed(owned[i])) owned[i] = null!;
            return owned;
        }

        prefab.lodMeshes = Owned(prefab.lodMeshes);
        prefab.lodVertas = Owned(prefab.lodVertas);
        if (prefab.starmapVerta != null && IsBorrowed(prefab.starmapVerta)) prefab.starmapVerta = null;
        Borrowed.Remove(prefab);
    }

    private static void CopyPrivateModelPaths(ModelProto source, ModelProto target)
    {
        foreach (var field in source.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            if (field.FieldType == typeof(string)) field.SetValue(target, field.GetValue(source));
        }
    }

    private static void CopyPublicFields(object source, object target, Dictionary<UnityEngine.Material, UnityEngine.Material>? materialClones = null)
    {
        foreach (var field in source.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            var value = field.GetValue(source);
            if (source is PrefabDesc && field.Name == "customData" && field.FieldType == typeof(Dictionary<string, object>))
            {
                value = value is Dictionary<string, object> data
                    ? new Dictionary<string, object>(data, data.Comparer)
                    : new Dictionary<string, object>();
            }
            else if (value is Array array)
            {
                value = CloneArray(array, materialClones);
            }

            field.SetValue(target, value);
        }
    }

    private static Array CloneArray(Array source, Dictionary<UnityEngine.Material, UnityEngine.Material>? materialClones)
    {
        var cloned = (Array)source.Clone();
        if (cloned.Rank != 1) return cloned;
        var elementType = cloned.GetType().GetElementType();
        if (elementType == typeof(UnityEngine.Material))
        {
            if (materialClones == null) return cloned;
            for (var i = 0; i < cloned.Length; i++)
            {
                if (cloned.GetValue(i) is UnityEngine.Material material)
                    cloned.SetValue(CloneMaterial(material, materialClones), i);
            }
            return cloned;
        }
        if (elementType?.IsArray == true)
        {
            for (var i = 0; i < cloned.Length; i++)
            {
                if (cloned.GetValue(i) is Array nested)
                {
                    cloned.SetValue(CloneArray(nested, materialClones), i);
                }
            }
        }

        return cloned;
    }

    private static UnityEngine.Material CloneMaterial(UnityEngine.Material source, Dictionary<UnityEngine.Material, UnityEngine.Material> clones)
    {
        if (IsSharedMaterial(source)) return source;
        if (clones.TryGetValue(source, out var existing)) return existing;
        var clone = new UnityEngine.Material(source);
        clones.Add(source, clone);
        return clone;
    }

    private sealed class MaterialReferenceComparer : IEqualityComparer<UnityEngine.Material>
    {
        internal static readonly MaterialReferenceComparer Instance = new();
        public bool Equals(UnityEngine.Material? x, UnityEngine.Material? y) => ReferenceEquals(x, y);
        public int GetHashCode(UnityEngine.Material obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }

    public static void RebuildPrefabDescArray()
    {
        PlanetFactory.PrefabDescByModelIndex = null;
        PlanetFactory.InitPrefabDescArray();
        SpaceSector.PrefabDescByModelIndex = null;
        SpaceSector.InitPrefabDescArray();
    }

    internal static void ResetForTests()
    {
        lock (StableProtoIdRuntime.SyncRoot) applied = false;
        lock (SharedMaterialGate) sharedMaterials = new();
        configurations = new();
    }
}
