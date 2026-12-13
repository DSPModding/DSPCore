using System;
using System.IO;

namespace DSPCore;

/// <summary>
/// 描述从旧 DSPModSave `.moddsv` 文件读取缺失存档块的选项，仅在 `.dspcore` 中没有该模组数据时生效。
/// Describes options for reading a missing save block from a legacy DSPModSave `.moddsv` file; it only applies when the `.dspcore` file has no data for that mod.
/// </summary>
public sealed record DspModSaveImport
{
    /// <summary>
    /// 创建一个旧 DSPModSave 兜底导入选项。
    /// Creates a legacy DSPModSave fallback import option.
    /// </summary>
    /// <param name="import">旧存档块读取回调。Legacy save block read callback.</param>
    public DspModSaveImport(Action<BinaryReader> import)
    {
        Import = import ?? throw new ArgumentNullException(nameof(import));
    }

    /// <summary>
    /// 旧存档块的读取回调，收到的是旧文件里属于该模组的原始字节。
    /// Read callback for the legacy block; it receives the raw bytes that belonged to this mod in the legacy file.
    /// </summary>
    public Action<BinaryReader> Import { get; }

    /// <summary>
    /// 选中旧数据块后、原版导入实体前预读该块。正式导入从块首重新读取。
    /// Inspects the selected legacy block before vanilla entity import. The regular import reads from the start again.
    /// </summary>
    public Action<BinaryReader>? BeforeGameImport { get; init; }

    /// <summary>
    /// 旧 `.moddsv` 中的键名；为空时使用注册的模组 GUID。仅当模组改过 GUID 时才需要显式指定。
    /// Key name inside the legacy `.moddsv` file; when null the registered mod GUID is used. Set it only when the mod changed its GUID.
    /// </summary>
    public string? FileKey { get; init; }

    /// <summary>
    /// 允许读取的单个旧存档块上限字节数，默认 8 MB。
    /// Maximum bytes accepted for one legacy block; defaults to 8 MB.
    /// </summary>
    public long MaxBlockBytes { get; init; } = DefaultMaxBlockBytes;

    /// <summary>
    /// 单个旧存档块的默认上限字节数。
    /// Default maximum bytes for one legacy block.
    /// </summary>
    public const long DefaultMaxBlockBytes = 8L * 1024 * 1024;
}
