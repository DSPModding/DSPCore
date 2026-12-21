# 生产面板

从本模组的窗口快照导出 `production` 面板，在设计器中添加编号为 `apply` 的按钮并导出 UI JSON。初始化时调用 [Register](PanelDesignExample.cs) 并保留返回的面板编号。在游戏 UI 可用后将编号传给 `CreatePanel`，打开窗口时调用返回对象的 `Open()`。

按钮点击逻辑保留在模组端。重复打开已创建的窗口时直接复用窗口，避免重复订阅。
