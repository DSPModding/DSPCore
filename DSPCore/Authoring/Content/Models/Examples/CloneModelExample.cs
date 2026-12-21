using DSPCore;
using UnityEngine;

namespace ExampleMod;

internal static class CloneModelExample
{
    // 在 Data 之前调用，sourceModelIndex 指向已加载的模型。
    // Call before Data with the index of a loaded source model.
    public static void Register(ModContext mod, AssetBundle bundle, int sourceModelIndex)
    {
        mod.Resources.MountAssetBundle(bundle, "Assets/example/models/", "assets/models/");
        mod.Data(data =>
        {
            data.ImportModel("machine", "Assets/example/models/machine");
            data.CloneModel("tower-copy", sourceModelIndex);
            data.RecolorModel("blue-tower", sourceModelIndex, new Color32(60, 130, 210, 255));
        });
    }
}
