using DSPCore;

namespace ExampleMod;

// 在插件初始化时创建一次。Create once during plugin startup.
public sealed class KeyBindRegistrationExample
{
    private readonly KeyBindHandle preview;

    public KeyBindRegistrationExample(ModContext mod)
    {
        // 点击时打开设置。Open settings on press.
        mod.BindKey("open-settings", "DSPCore.Options.Title", "Ctrl+E", Options.OpenWindow);
        // 不传回调时只轮询。Omit the callback for polling alone.
        preview = mod.BindKey("preview", "Example.Preview", "Shift+P");
    }

    // 从插件 Update 调用。Call from the plugin's Update method.
    public void Update(UnityEngine.GameObject previewPanel)
    {
        bool visible = preview.IsPressed;
        if (previewPanel.activeSelf != visible) previewPanel.SetActive(visible);
    }

    // 更新提示时读取玩家当前的组合键。Read the current binding when refreshing the hint.
    public string PreviewShortcut => preview.CurrentKey.ToTokenString(0);
}
