using System;
using System.Threading;

internal static class PerformanceMonitor
{
    internal static bool CpuProfilerOn;
}

namespace DSPCore.LogicTests
{
    internal static partial class Program
    {
        private static void ProfilerTests()
        {
            var root = Diagnostics.RegisterProfilerEntry("mod.root", "mod", "Root");
            var child = Diagnostics.RegisterProfilerEntry("mod.child", "mod", "Child", "mod.root");
            Equal(1, child.Entry!.Depth, "parent depth");
            True(root.Entry == Diagnostics.RegisterProfilerEntry("mod.root", "mod", "Root").Entry, "stable handle");
            Reject<InvalidOperationException>(() => Diagnostics.RegisterProfilerEntry("mod.root", "other", "Root"));
            Reject<ArgumentException>(() => Diagnostics.RegisterProfilerEntry("bad", "mod", "Bad", "unknown"));
            foreach (bool active in new[] { false, true })
            {
                PerformanceMonitor.CpuProfilerOn = active;
                root.Begin(); root.End();
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 5000; i++) { root.Begin(); child.Begin(); child.End(); root.End(); }
                Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before, "sample allocation");
                ProfilerRegistry.Slide(1);
                Equal(active, root.Entry!.Average > 0, "enabled sampling");
                var first = root.Entry.Average;
                ProfilerRegistry.Slide(2);
                Equal(first / 2, root.Entry.Average, "average includes idle frame");
            }
            var label = new System.Text.StringBuilder(256);
            var time = new System.Text.StringBuilder(256);
            var share = new System.Text.StringBuilder(256);
            root.Entry!.Average = .001234;
            ProfilerRegistry.AppendRows(label, time, share, .01);
            Contains(label.ToString(), "  Child", "child indented");
            Contains(time.ToString(), "1.234 ms", "milliseconds");
            Contains(share.ToString(), "12.34%", "share of CPU");
            var start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) ProfilerRegistry.AppendRows(label.Clear(), time.Clear(), share.Clear(), .01);
            Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "formatting uses warmed builders");
            ProfilerRegistry.Reset();
            root.Begin(); child.Begin(); child.End(); root.End();
            System.Threading.Tasks.Parallel.For(0, 100, _ => { root.Begin(); Thread.SpinWait(100); root.End(); });
            ProfilerRegistry.Slide(1);
            True(root.Entry.Average > 0, "worker samples aggregated");
            root.Begin(); ProfilerRegistry.Reset(); root.End(); ProfilerRegistry.Slide(1);
            Equal(0d, root.Entry!.Average, "no stale sample after reset");
            PerformanceMonitor.CpuProfilerOn = false;
        }
    }
}
