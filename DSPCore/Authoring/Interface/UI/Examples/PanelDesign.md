# 生产面板

在 UI 设计器新建 `production`，来源填写插件 GUID，添加编号为 `apply` 的按钮并导出 UI JSON。将 JSON 随模组分发，在插件初始化时读取并调用 [Register](PanelDesignExample.cs)。在游戏 UI 可用后调用 `Create`，打开窗口时调用返回对象的 `Open()`。

按钮点击逻辑保留在模组端。重复打开已创建的窗口时直接复用窗口，避免重复订阅。
