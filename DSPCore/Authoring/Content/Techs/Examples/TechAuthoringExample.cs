using DSPCore;
using UnityEngine;

namespace ExampleMod;

public static class TechAuthoringExample
{
    public static System.IDisposable Register(ModContext mod, TechProto techProto)
    {
        mod.CreateProtos(data =>
        {
            techProto.PreTechs = new[] { 1001 };
            data.RegisterTech("example.tech", techProto
                .SetIconTag("extech")
                .SetPage(TechPage.Technology)
                .VisibleWhen(history => history.TechUnlocked(1001))
                .GrantItems(new[] { 1101 }, new[] { 1 })
                .SetPropertyOverrideItems(new[] { 6001 }, new[] { 200 }));
        });

        // 科技树关闭时也接收解锁通知。History reports unlocks even when the tree is closed.
        return mod.OnTechUnlocked((id, level, direct) =>
        {
            if (id == 1001) Debug.Log($"Unlocked {id}, level {level}, direct={direct}");
        });
    }
}
