using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - 已经拿到 TutorialProto 时，用已绑定的 mod 完成注册。
// - 在 CreateProtos 中先声明引用的内容，再登记指引。
//
// Usage:
// - Prepare the TutorialProto fields before calling this chain.
// - Register before DSPCore applies proto phases.
public static class TutorialAuthoringExample
{
    public static void Register(ModContext mod, TutorialProto tutorialProto)
    {
        mod.CreateProtos(data => data.RegisterTutorial("machine-guide", tutorialProto));
    }
}
