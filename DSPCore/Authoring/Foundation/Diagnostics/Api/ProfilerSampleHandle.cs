namespace DSPCore;

/// <summary>可重复使用的 CPU 采样句柄。A reusable CPU sampling handle.</summary>
public readonly struct ProfilerSampleHandle
{
    internal readonly ProfilerRegistry.Entry? Entry;
    internal ProfilerSampleHandle(ProfilerRegistry.Entry entry) => Entry = entry;

    /// <summary>在当前线程开始计时。Starts timing on the current thread.</summary>
    public void Begin()
    {
        if (PerformanceMonitor.CpuProfilerOn && Entry != null) Entry.Begin();
    }

    /// <summary>在同一线程结束计时。Ends timing on the same thread.</summary>
    public void End()
    {
        if (PerformanceMonitor.CpuProfilerOn && Entry != null) Entry.End();
    }
}
