# 用建筑材质绘制恒星附近的部件

[示例](StellarVirtualMappingExample.cs)把一个可读的单子网格部件固定在动画末帧。资源就绪后创建实例，传入与网格匹配且保留 CPU 数据的 `VertaBuffer`。静态部件可省略缓冲区。材质应使用没有逐顶点虚拟映射的 Shader，否则会压缩两次深度。

在游戏主线程的绘制回调中调用 `Draw`。示例使用原始尺寸，半径要覆盖相对恒星中心最远的顶点。低估半径会让部件跨过 10,000 米边界时仍走静态路径。行星上的相机位置有地表偏移，请传入实际相机坐标。

场景卸载时调用 `Dispose()`。示例只销毁自己的副本，原始网格和材质仍可由游戏使用。

## Draw a stellar part with a building material

Create [StellarVirtualMappingExample](StellarVirtualMappingExample.cs) after the assets load. Use a readable single-submesh part and supply a matching `VertaBuffer` with CPU data to freeze the last animation frame. Omit it for static parts. Use a shader without its own per-vertex mapping to avoid applying depth compression twice.

Call `Draw` on the game thread from `.OnDraw(sphere => part.Draw(sphere.starData, radius))`. Use the true camera position and a radius covering the farthest vertex from the star. An underestimated radius can keep a mesh on the static path past the 10,000 metre boundary. Call `Dispose()` on teardown to destroy the private copies and preserve the source assets.
