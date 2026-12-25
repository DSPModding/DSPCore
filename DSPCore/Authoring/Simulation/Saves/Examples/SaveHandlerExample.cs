using System.IO;
using DSPCore;

namespace ExampleMod;

public sealed class SaveHandlerExample
{
    public int Counter { get; private set; }
    public int TotalRuns { get; private set; }

    public void Register(ModContext mod)
    {
        mod.Save.Register(Load, Save, options =>
            options.LegacyDspModSaveImport = new DspModSaveImport(r => Counter = r.ReadInt32()));
        mod.GlobalData.Load(reader => TotalRuns = reader?.ReadInt32() ?? 0);
    }

    public void RecordRun(ModContext mod)
    {
        TotalRuns++;
        mod.GlobalData.Save(writer => writer.Write(TotalRuns));
    }

    private void Load(BinaryReader? reader)
    {
        Counter = 0;
        if (reader == null) return;
        Counter = reader.ReadInt32() switch
        {
            1 => 0,
            2 => reader.ReadInt32(),
            _ => throw new SaveImportRejectedException("Unsupported counter version.")
        };
    }

    private void Save(BinaryWriter writer)
    {
        writer.Write(2);
        writer.Write(Counter);
    }
}
