using System;

namespace DSPCore;

/// <summary>配置一条矿脉声明，直到调用 Register 才会登记。Configures a vein declaration for registration on Register.</summary>
public sealed class VeinBuilder
{
    private readonly VeinDescriptor draft;

    internal VeinBuilder(VeinDescriptor draft) => this.draft = draft;

    /// <summary>覆盖默认使用稳定键的矿脉名称。Overrides the vein name that defaults to the stable key.</summary>
    public VeinBuilder Name(string nameKey)
    {
        if (string.IsNullOrWhiteSpace(nameKey)) throw new ArgumentException("Expected a vein name.", nameof(nameKey));
        draft.Name = nameKey.Trim();
        return this;
    }

    /// <summary>设置矿脉说明或翻译键。Sets the vein description or translation key.</summary>
    public VeinBuilder Description(string descriptionKey)
    {
        draft.Description = descriptionKey ?? throw new ArgumentNullException(nameof(descriptionKey));
        return this;
    }

    /// <summary>设置图标路径和可选标签。Sets the icon path and optional tag.</summary>
    public VeinBuilder Icon(string path, string tag = "")
    {
        if (tag == null) throw new ArgumentNullException(nameof(tag));
        draft.IconPath = path ?? throw new ArgumentNullException(nameof(path));
        draft.IconTag = tag;
        return this;
    }

    /// <summary>设置单次开采耗时，默认为 60 个游戏刻。Sets ticks per mining cycle, defaulting to 60.</summary>
    public VeinBuilder MiningTime(int ticks)
    {
        if (ticks <= 0) throw new ArgumentOutOfRangeException(nameof(ticks));
        draft.MiningTime = ticks;
        return this;
    }

    /// <summary>设置开采特效编号。Sets the mining effect ID.</summary>
    public VeinBuilder MiningEffect(int effectId)
    {
        if (effectId < 0) throw new ArgumentOutOfRangeException(nameof(effectId));
        draft.MiningEffect = effectId;
        return this;
    }

    /// <summary>设置开采音效编号。Sets the mining audio ID.</summary>
    public VeinBuilder MiningAudio(int audioId)
    {
        if (audioId < 0) throw new ArgumentOutOfRangeException(nameof(audioId));
        draft.MiningAudio = audioId;
        return this;
    }

    /// <summary>设置连续矿石模型的起始索引和数量。Sets the first rock model index and consecutive variant count.</summary>
    public VeinBuilder Model(int modelIndex, int modelCount = 1)
    {
        if (modelIndex <= 0 || modelIndex >= ModelProto.MAX_ARRAY_SIZE) throw new ArgumentOutOfRangeException(nameof(modelIndex));
        if (modelCount <= 0 || modelCount > ModelProto.MAX_ARRAY_SIZE - modelIndex) throw new ArgumentOutOfRangeException(nameof(modelCount));
        draft.ModelIndex = modelIndex;
        draft.ModelCount = modelCount;
        return this;
    }

    /// <summary>设置采矿机底座和采集圈模型索引。Sets the miner base and circle model indices.</summary>
    public VeinBuilder MinerModels(int baseModelIndex, int circleModelIndex)
    {
        if (baseModelIndex <= 0 || baseModelIndex >= ModelProto.MAX_ARRAY_SIZE) throw new ArgumentOutOfRangeException(nameof(baseModelIndex));
        if (circleModelIndex <= 0 || circleModelIndex >= ModelProto.MAX_ARRAY_SIZE) throw new ArgumentOutOfRangeException(nameof(circleModelIndex));
        draft.MinerBaseModelIndex = baseModelIndex;
        draft.MinerCircleModelIndex = circleModelIndex;
        return this;
    }

    /// <summary>设置矿脉判定半径。Sets the vein detection radius.</summary>
    public VeinBuilder CircleRadius(float radius)
    {
        if (!(radius > 0) || float.IsInfinity(radius)) throw new ArgumentOutOfRangeException(nameof(radius));
        draft.CircleRadius = radius;
        return this;
    }

    /// <summary>控制沙盒笔刷显示，默认开启。Controls sandbox brush visibility, enabled by default.</summary>
    public VeinBuilder ShowInSandbox(bool show = true)
    {
        draft.ShowInSandbox = show;
        return this;
    }

    /// <summary>在每次投射时调整原型，已分配编号不可更改。Configures the proto on each projection without changing its allocated ID.</summary>
    public VeinBuilder Configure(Action<VeinProto> configure)
    {
        draft.Configure = configure ?? throw new ArgumentNullException(nameof(configure));
        return this;
    }

    /// <summary>登记当前配置并返回稳定编号，同键再次登记会沿用编号。Registers a snapshot and returns the stable ID, reusing it on replacement.</summary>
    public int Register() => DspCore.Veins.Register(draft.Snapshot());
}
