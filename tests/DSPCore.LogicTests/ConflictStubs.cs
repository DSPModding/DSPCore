using System.Collections.Generic;

namespace UnityEngine
{
    public static class Application { public static bool isBatchMode; }
}

namespace DSPCore
{
    public sealed class TestPatchRegistry
    {
        public IReadOnlyList<PatchDescriptor> GetAll() => [];
    }
    internal sealed class UIMainMenu { }
    internal sealed class UIDialogGroup { internal static UIDialogGroup? Instance; }
    internal sealed class UIMessageBox : UnityEngine.Object
    {
        internal const int WARNING = 1;
        internal static readonly List<string> Messages = new();
        internal static void Show(string title, string text, string ok, int icon) => Messages.Add(title + text);
    }
}
