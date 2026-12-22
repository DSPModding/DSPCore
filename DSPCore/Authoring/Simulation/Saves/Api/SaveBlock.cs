using System;
using System.IO;

namespace DSPCore;

/// <summary>
/// 描述一个 tagged block 存档块。
/// Describes a tagged save block.
/// </summary>
/// <param name="Tag">块标识。Block tag.</param>
/// <param name="Write">写入回调。Write callback.</param>
/// <param name="Read">读取回调。Read callback.</param>
internal sealed record SaveBlock(string Tag, Action<BinaryWriter> Write, Action<BinaryReader> Read);

/// <summary>
/// 具名存档块的恢复结果。
/// Recovery result of a named save block list.
/// </summary>
public enum SaveRecoveryStatus
{
    /// <summary>
    /// 块列表结构完整且没有字段读取失败；未知块和缺失字段属于正常版本差异。
    /// The block list is structurally intact and no field failed to import; unknown blocks and missing fields are normal version differences.
    /// </summary>
    Complete = 0,

    /// <summary>
    /// 部分数据已恢复，但块列表被截断或个别字段读取失败。
    /// Some data was recovered even though the block list was truncated or individual fields failed to import.
    /// </summary>
    Partial = 1,

    /// <summary>
    /// 块列表头或数量无效，或没有任何字段恢复成功。
    /// The block list header or count is invalid, or no field was recovered successfully.
    /// </summary>
    Failed = 2
}

/// <summary>
/// 声明一个具名存档字段及其历史别名。
/// Declares a named save field together with its historical aliases.
/// </summary>
public readonly struct SaveField
{
    internal readonly string Name;
    internal readonly Action<BinaryReader> Import;
    internal readonly string[]? Aliases;

    private SaveField(string name, Action<BinaryReader> import, string[]? aliases)
    {
        Name = name;
        Import = import;
        Aliases = aliases;
    }

    /// <summary>
    /// 创建一个具名存档字段声明，当前名称优先于别名，别名按声明顺序优先。
    /// Creates a named save field declaration where the current name outranks aliases and aliases follow declaration order.
    /// </summary>
    /// <param name="name">当前稳定的持久化名称，不能为空。Current stable persisted name; must not be empty.</param>
    /// <param name="import">读取该字段载荷的回调。Callback that imports the field payload.</param>
    /// <param name="aliases">含义与载荷相同的历史名称，不能包含空名称。Historical names with the same meaning and payload; empty names are rejected.</param>
    /// <returns>供具名块读取方法使用的字段声明。Field declaration for the named block read methods.</returns>
    public static SaveField Read(string name, Action<BinaryReader> import, params string[]? aliases)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new ArgumentException("存档字段名称不能为空。", nameof(name));
        }

        if (import == null)
        {
            throw new ArgumentNullException(nameof(import));
        }

        string[]? copiedAliases = null;
        if (aliases != null && aliases.Length > 0)
        {
            copiedAliases = new string[aliases.Length];
            for (int i = 0; i < aliases.Length; i++)
            {
                string alias = aliases[i];
                if (string.IsNullOrEmpty(alias))
                {
                    throw new ArgumentException($"存档字段 [{name}] 的别名不能为空。", nameof(aliases));
                }

                copiedAliases[i] = alias;
            }
        }

        return new SaveField(name, import, copiedAliases);
    }
}
