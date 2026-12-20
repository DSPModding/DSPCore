# 分页和卡片浏览

窗口创建后设置 `UiPager.PageFormat`、`UiPagedList<T>.PageFormat` 或 `browser.List.PageFormat`。传入格式文本或本地化键，例如 `第 {0} 页，共 {1} 页`。当前页从 1 开始，空列表两个值均为 0。切换语言或修改格式会刷新页码。空格式和无效格式回退到 `当前页 / 总页数`。

`Ui.CardBrowser` 的新重载在总高度后接收头部、底部高度。两者须为非负有限数，并为列表和详情留出正高度。`Header` 和 `Footer` 是不随详情滚动的通栏节点，零高度时对应节点为 `null`。旧重载不预留空间。只需在创建时挂一次控件，选择、翻页和空列表刷新都会保留节点。见[示例](Examples/CardBrowserExample.cs)。
