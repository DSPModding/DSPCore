using System.Collections.Generic;

namespace UnityEngine
{
    public enum LogType { Error, Assert, Warning, Log, Exception }
    public static class Application
    {
        public static bool isBatchMode;
        public static event System.Action<string, string, LogType>? logMessageReceivedThreaded;
        public static void RaiseLogMessageReceivedThreaded(string condition, string stackTrace, LogType type)
        {
            logMessageReceivedThreaded?.Invoke(condition, stackTrace, type);
        }
    }
}

namespace DSPCore
{
    public sealed class TestPatchRegistry
    {
        public IReadOnlyList<PatchDescriptor> GetAll() => [];
    }
    internal sealed class UIMainMenu
    {
        public void OnNewGameButtonClick() { }
        public void OnContinueButtonClick() { }
    }
    internal sealed class UILoadGameWindow { }
    internal sealed class UIDialogGroup { internal static UIDialogGroup? Instance; }
    internal sealed class UIMessageBox : UnityEngine.Object
    {
        internal const int WARNING = 1;
        internal static readonly List<string> Messages = new();
        internal static void Show(string title, string text, string ok, int icon) => Messages.Add(title + text);
    }
}
