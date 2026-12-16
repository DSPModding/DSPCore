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

    /// <summary>开始当前线程的采样，可同时计入一个汇总项。Starts a thread-local sample with an optional aggregate entry.</summary>
    public Scope Sample(ProfilerSampleHandle total = default) => new(this, total);

    /// <summary>供 using 使用的无分配采样范围。An allocation-free sampling scope for use with using.</summary>
    public readonly struct Scope : System.IDisposable
    {
        private readonly ProfilerSampleHandle sample, total;

        internal Scope(ProfilerSampleHandle sample, ProfilerSampleHandle total)
        {
            this.sample = sample;
            this.total = total;
            total.Begin();
            sample.Begin();
        }

        /// <summary>在开始采样的线程上结束本次采样。Ends this sample on the originating thread.</summary>
        public void Dispose()
        {
            sample.End();
            total.End();
        }
    }
}
