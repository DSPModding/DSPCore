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

    public static void Apply()
    {
        if (applied)
        {
            return;
        }

        applied = true;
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
        if (!indices.TryGetValue(descriptor.SourceModelIndex, out var sourceIndex))
        {
            DspCore.Logger?.LogWarning($"DSPCore model source {descriptor.SourceModelIndex} was not found.");
            return false;
        }

        var source = list[sourceIndex];
        var clone = CloneModel(source);
        clone.ID = descriptor.ModelIndex;
        clone.name = clone.Name;
        clone.sid = clone.SID;
        clone.prefabDesc = ClonePrefab(source.prefabDesc);
        if (clone.prefabDesc != null)
        {
            clone.prefabDesc.modelIndex = descriptor.ModelIndex;
        }

        descriptor.ConfigureModel?.Invoke(clone);
        if (clone.prefabDesc != null)
        {
            descriptor.ConfigurePrefab?.Invoke(clone.prefabDesc);
        }

        if (indices.TryGetValue(descriptor.ModelIndex, out var index))
        {
            list[index] = clone;
        }
        else
        {
            indices.Add(descriptor.ModelIndex, list.Count);
            list.Add(clone);
        }

        DspCore.Logger?.LogInfo($"Applied DSPCore model clone {descriptor.SourceModelIndex} -> {descriptor.ModelIndex}.");
        return true;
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

    private static ModelProto CloneModel(ModelProto source)
    {
        var clone = new ModelProto();
        CopyPublicFields(source, clone);
        return clone;
    }

    private static PrefabDesc? ClonePrefab(PrefabDesc? source)
    {
        if (source == null)
        {
            return null;
        }

#pragma warning disable SYSLIB0050
        var clone = (PrefabDesc)FormatterServices.GetUninitializedObject(typeof(PrefabDesc));
#pragma warning restore SYSLIB0050
        CopyPublicFields(source, clone);
        return clone;
    }

    private static void CopyPublicFields(object source, object target)
    {
        foreach (var field in source.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            var value = field.GetValue(source);
            if (value is Array array)
            {
                value = CloneArray(array);
            }

            field.SetValue(target, value);
        }
    }

    private static Array CloneArray(Array source)
    {
        var cloned = (Array)source.Clone();
        if (cloned.Rank == 1 && cloned.GetType().GetElementType()?.IsArray == true)
        {
            for (var i = 0; i < cloned.Length; i++)
            {
                if (cloned.GetValue(i) is Array nested)
                {
                    cloned.SetValue(CloneArray(nested), i);
                }
            }
        }

        return cloned;
    }

    public static void RebuildPrefabDescArray()
    {
        PlanetFactory.PrefabDescByModelIndex = null;
        PlanetFactory.InitPrefabDescArray();
    }

    internal static void ResetForTests()
    {
        applied = false;
    }
}
