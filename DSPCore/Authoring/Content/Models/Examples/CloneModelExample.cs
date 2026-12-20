using DSPCore;
using UnityEngine;

namespace ExampleMod;

internal static class CloneModelExample
{
    // 在 Data 之前调用，sourceIndex 指向已加载的模型。
    // Call before Data with the index of a loaded source model.
    public static void Register(ModContext mod, ModResourcePack pack, AssetBundle bundle, int sourceIndex)
    {
        pack.MountAssetBundle(bundle, "Assets/example/models/", "assets/models/");
        mod.ImportModel("machine", "Assets/example/models/machine");
        mod.CloneModel("tower-copy", sourceIndex);
        mod.RecolorModel("blue-tower", sourceIndex, new Color32(60, 130, 210, 255));
    }
}
