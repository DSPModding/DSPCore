# 共享资源程序集 / Shared resource assembly

在插件 Awake 中调用 `ResourceRegistrationExample.Register(DspCore.Bind(this))`。把 Example.Resource.dll 放到插件旁或 assets 目录，清单包含 Example.Icons.machine.png 和 Example.Locale.zh-CN.json。挂载后的图标路径是 `Assets/example/icons/machine`。若资源嵌在插件本身，省略 UseResourceAssembly。选择程序集后再创建音频包。

Call `ResourceRegistrationExample.Register(DspCore.Bind(this))` in Awake. Place Example.Resource.dll next to the plugin or under assets. Include Example.Icons.machine.png and Example.Locale.zh-CN.json in its manifest. The icon resolves at `Assets/example/icons/machine`. Omit UseResourceAssembly for resources in the plugin itself. Create audio banks after choosing the assembly.

[ResourceRegistrationExample.cs](ResourceRegistrationExample.cs)
