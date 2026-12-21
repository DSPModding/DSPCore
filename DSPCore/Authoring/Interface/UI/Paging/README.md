# 分页和卡片浏览

窗口创建后设置 `UiPager.PageFormat`、`UiPagedList<T>.PageFormat` 或 `browser.List.PageFormat`。传入格式文本或本地化键，例如 `第 {0} 页，共 {1} 页`。当前页从 1 开始，空列表两个值均为 0。切换语言或修改格式会刷新页码。空格式和无效格式回退到 `当前页 / 总页数`。

`Ui.CardBrowser` 通过末尾的 `configure` 回调设置 `HeaderHeight` 和 `FooterHeight`。两者须为非负有限数，并为列表和详情留出正高度。`Header` 和 `Footer` 是不随详情滚动的通栏节点，零高度时对应节点为 `null`。默认两项均为零。只需在创建时挂一次控件，选择、翻页和空列表刷新都会保留节点。见[示例](Examples/CardBrowserExample.cs)。

滚轮翻页使用 Unity 的前景命中结果。`AttachWheel(area)` 在区域底层补充透明命中面，遮挡窗口需要启用射线检测，内层滚动区优先。输入框编辑期间不翻页。用 `DetachWheel()` 移除独立绑定，列表用 `WheelPaging` 开关。

`EmptyText` 可传本地化键，空值使用框架默认提示。语言或翻译版本变化时会重绑可见行和详情，即使 `VersionSelector` 没变。请在绑定回调里取当前译文，避免重复挂载事件。
