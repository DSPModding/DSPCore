using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using crecheng.DSPModSave;

namespace DSPCore;

#pragma warning disable CS0618

internal static class LegacySaveRegistration
{
    internal static void RegisterLoadedPlugins()
    {
        foreach (var plugin in Chainloader.PluginInfos.Values)
        {
            Register(plugin.Instance);
        }
    }

    internal static void Register(object mod)
    {
        if (mod is not IModCanSave legacy)
        {
            return;
        }

        var modGuid = mod is BaseUnityPlugin plugin ? plugin.Info.Metadata.GUID : mod.GetType().FullName ?? mod.GetType().Name;
        var loadOrder = CoreLoadOrder.Postload;
        var attribute = mod.GetType().GetCustomAttributes(typeof(ModSaveSettingsAttribute), true)
            .OfType<ModSaveSettingsAttribute>()
            .FirstOrDefault();
        if (attribute?.LoadOrder == LoadOrder.Preload)
        {
            loadOrder = CoreLoadOrder.Preload;
        }

        DspCore.Saves.Register(modGuid, new LegacySaveHandlerAdapter(legacy), loadOrder);
    }

    private sealed class LegacySaveHandlerAdapter : ICoreSaveHandler
    {
        private readonly IModCanSave legacy;

        public LegacySaveHandlerAdapter(IModCanSave legacy)
        {
            this.legacy = legacy;
        }

        public void Export(BinaryWriter writer)
        {
            legacy.Export(writer);
        }

        public void Import(BinaryReader reader)
        {
            legacy.Import(reader);
        }

        public void IntoOtherSave()
        {
            legacy.IntoOtherSave();
        }
    }
}
