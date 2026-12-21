using System;
using DSPCore;

internal static class BuildingParametersExample
{
    public static void Register(ModContext mod, Func<PlanetFactory, int, int?> readMode, Action<PlanetFactory, int, int> setMode)
    {
        void Apply(PlanetFactory factory, int entityId, int[] data)
        {
            if (data.Length == 1 && readMode(factory, entityId).HasValue)
                setMode(factory, entityId, data[0]);
        }

        mod.RegisterBlueprint("sample-mode",
            (factory, objectId) => readMode(factory, objectId) is int mode ? new[] { mode } : null,
            Apply,
            options =>
            {
                options.CanPaste = (factory, id, data) => data.Length == 1 && readMode(factory, id).HasValue;
                options.ApplyPrebuild = Apply;
            });
    }
}
