# 按银河或恒星订阅逻辑帧 / Galaxy and star callbacks

[GalaxyLifecycleExample](GalaxyLifecycleExample.cs) 将编号和逻辑帧传给模组自己的采样函数。释放返回的句柄可停止采样。

The example passes the ID and tick to your sampler. Dispose the returned handle to stop sampling.
