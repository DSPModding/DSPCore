using DSPCore;
using UnityEngine;

namespace ExampleMod;

internal static class CloneModelExample
{
    // 在 Awake 传入已加载的资源包和要复制的模型编号。
    public static void Register(ModContext mod, AssetBundle bundle, int sourceModelIndex)
    {
        // 旧存档记录了模型的预制体路径，复用已有包时也要保持这个前缀。
        var source = mod.Resources.FromAssetBundle(bundle);
        source.Mount("models", "Assets/example/models/");

        // 等到 CreateProtos 再导入预制体，并从同一来源模型分别复制普通版和蓝色版。
        mod.CreateProtos(data =>
        {
            data.ImportModel("machine", "Assets/example/models/machine");
            data.CloneModel("tower-copy", sourceModelIndex);
            data.RecolorModel("blue-tower", sourceModelIndex, new Color32(60, 130, 210, 255));
        });
    }
}
