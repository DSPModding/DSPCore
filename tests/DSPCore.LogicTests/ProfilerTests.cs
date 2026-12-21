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
            var root = ProfilerRegistry.Register("mod.root", "mod", "Root", null);
            var child = ProfilerRegistry.Register("mod.child", "mod", "Child", "mod.root");
            Equal(1, child.Entry!.Depth, "parent depth");
            True(root.Entry == ProfilerRegistry.Register("mod.root", "mod", "Root", null).Entry, "stable handle");
            Reject<InvalidOperationException>(() => ProfilerRegistry.Register("mod.root", "other", "Root", null));
            Reject<ArgumentException>(() => ProfilerRegistry.Register("bad", "mod", "Bad", "unknown"));
            foreach (bool active in new[] { false, true })
            {
                PerformanceMonitor.CpuProfilerOn = active;
                root.Begin(); root.End();
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 5000; i++) { using var scope = child.Sample(root); }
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
            root.Begin(); child.Begin(); Thread.SpinWait(200); child.End(); root.End();
            ProfilerRegistry.Slide(1);
            True(child.Entry!.Average > 0 && root.Entry.Average >= child.Entry.Average, "parent includes nested work");
            ProfilerRegistry.Reset();
            System.Threading.Tasks.Parallel.For(0, 100, _ => { root.Begin(); Thread.SpinWait(100); root.End(); });
            ProfilerRegistry.Slide(1);
            True(root.Entry.Average > 0, "worker samples aggregated without a main-thread warmup sample");
            Equal(0d, child.Entry.Average, "reset drops the previous child sample");
            root.Begin(); ProfilerRegistry.Reset(); root.End(); ProfilerRegistry.Slide(1);
            Equal(0d, root.Entry!.Average, "no stale sample after reset");
            ProfilerNumberFormatting();
            ProfilerNestingRecovery();
            ProfilerOwnershipNormalization();
            PerformanceMonitor.CpuProfilerOn = false;
        }

        private static void ProfilerNumberFormatting()
        {
            var entry = ProfilerRegistry.Register("g06.format", "mod.a", "Format", null);
            ProfilerRegistry.Reset();
            var label = new System.Text.StringBuilder(256);
            var time = new System.Text.StringBuilder(256);
            var share = new System.Text.StringBuilder(256);
            string Format(double average, double total)
            {
                entry.Entry!.Average = average;
                label.Clear(); time.Clear(); share.Clear();
                ProfilerRegistry.AppendRows(label, time, share, total);
                // Read the two cells belonging to this row. Other mods also contribute numbers.
                var labels = label.ToString().Split(Environment.NewLine);
                int row = Array.IndexOf(labels, "Format");
                True(row >= 0 && row == Array.LastIndexOf(labels, "Format"), "format row appears exactly once");
                return time.ToString().Split(Environment.NewLine)[row] + "|" + share.ToString().Split(Environment.NewLine)[row];
            }
            var control = Format(.001234, .01);
            Contains(control, "1.234 ms", "positive time format unchanged");
            Contains(control, "12.34%", "positive share format unchanged");
            var negative = Format(-.001234, .01);
            Contains(negative, "-1.234 ms", "negative time keeps its sign");
            Contains(negative, "-12.34%", "negative share keeps its sign");
            var nan = Format(double.NaN, .01);
            Contains(nan, "NaN ms", "NaN time token");
            Contains(nan, "NaN%", "NaN share token");
            var positiveInfinity = Format(double.PositiveInfinity, .01);
            Contains(positiveInfinity, "Infinity ms", "positive infinity time token");
            Contains(positiveInfinity, "Infinity%", "positive infinity share token");
            var negativeInfinity = Format(double.NegativeInfinity, .01);
            Contains(negativeInfinity, "-Infinity ms", "negative infinity time token");
            Contains(negativeInfinity, "-Infinity%", "negative infinity share token");
            False(Format(-1e-7, .01).Contains("-"), "tiny negative rounds to unsigned zero");
            var overflow = Format(1e300, 1e-300);
            Contains(overflow, "1000000000000000.000 ms", "overflowing time clamps instead of wrapping");
            Contains(overflow, "Infinity%", "overflowing share prints infinity");
            Contains(Format(double.MaxValue, .01), "Infinity ms", "milliseconds overflow prints infinity");
            foreach (double unavailable in new[] { 0d, -1d, double.NaN })
                Equal("1.234 ms|0.00%", Format(.001234, unavailable), "missing CPU budget keeps time and clears this row's share");
            foreach (double value in new[] { -.001234, double.NaN })
            {
                entry.Entry!.Average = value;
                label.Clear(); time.Clear(); share.Clear();
                ProfilerRegistry.AppendRows(label, time, share, .01);
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++) ProfilerRegistry.AppendRows(label.Clear(), time.Clear(), share.Clear(), .01);
                Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before, "formatting negative or non-finite uses warmed builders");
            }
            ProfilerRegistry.Reset();
        }

        private static void ProfilerNestingRecovery()
        {
            var outer = ProfilerRegistry.Register("g06.recover.outer", "mod.a", "Outer", null);
            var mid = ProfilerRegistry.Register("g06.recover.mid", "mod.a", "Mid", "g06.recover.outer");
            var inner = ProfilerRegistry.Register("g06.recover.inner", "mod.a", "Inner", "g06.recover.outer");
            var other = ProfilerRegistry.Register("g06.recover.other", "mod.b", "Other", null);
            PerformanceMonitor.CpuProfilerOn = true;
            ProfilerRegistry.Reset();

            outer.Begin();
            Thread.SpinWait(200);
            inner.Begin();
            Thread.SpinWait(200);
            outer.End();
            inner.End();
            ProfilerRegistry.Slide(1);
            True(outer.Entry!.Average > 0, "outer records when inner End is missing");
            Equal(0d, inner.Entry!.Average, "unmatched inner sample is discarded");

            ProfilerRegistry.Reset();
            outer.Begin();
            mid.Begin();
            inner.Begin();
            Thread.SpinWait(200);
            inner.End();
            mid.End();
            outer.End();
            other.Begin();
            Thread.SpinWait(200);
            other.End();
            ProfilerRegistry.Slide(1);
            True(outer.Entry.Average > 0, "outer recovers after missing inner End");
            True(mid.Entry!.Average > 0, "middle sample recovers after missing inner End");
            True(inner.Entry.Average > 0, "inner sample records after recovery");
            True(other.Entry!.Average > 0, "second mod records after first mod recovery");

            ProfilerRegistry.Reset();
            for (int frame = 0; frame < 40; frame++)
            {
                outer.Begin();
                inner.Begin();
                Thread.SpinWait(50);
                outer.End();
            }
            ProfilerRegistry.Slide(1);
            True(outer.Entry.Average > 0, "outer records across repeated missing inner End");
            Equal(0d, inner.Entry.Average, "inner never records across repeated missing inner End");
            ProfilerRegistry.Reset();
            other.Begin();
            Thread.SpinWait(200);
            other.End();
            ProfilerRegistry.Slide(1);
            True(other.Entry.Average > 0, "second mod records after repeated leaks in first mod");

            ProfilerRegistry.Reset();
            outer.Begin();
            inner.Begin();
            Thread.SpinWait(200);
            outer.End();
            inner.End();
            other.Begin();
            Thread.SpinWait(200);
            other.End();
            ProfilerRegistry.Slide(1);
            True(outer.Entry.Average > 0, "out-of-order outer End records");
            Equal(0d, inner.Entry.Average, "out-of-order inner End is ignored");
            True(other.Entry.Average > 0, "frame after out-of-order End records");

            ProfilerRegistry.Reset();
            outer.Begin();
            Thread.SpinWait(200);
            other.End();
            outer.End();
            ProfilerRegistry.Slide(1);
            True(outer.Entry.Average > 0, "stray End leaves active frame intact");
            Equal(0d, other.Entry.Average, "stray End records nothing");

            ProfilerRegistry.Reset();
            for (int i = 0; i < 65; i++) outer.Begin();
            Thread.SpinWait(200);
            outer.End();
            Equal(0L, outer.Entry.Ticks, "overflow End cannot consume a tracked recursive sample");
            for (int i = 0; i < 64; i++) outer.End();
            True(outer.Entry.Ticks > 0, "tracked samples survive nested overflow");

            ProfilerRegistry.Reset();
            PerformanceMonitor.CpuProfilerOn = false;
        }

        private static void ProfilerOwnershipNormalization()
        {
            var root = ProfilerRegistry.Register("  g06.trim.root  ", " mod.a ", "Trim Root", null);
            var same = ProfilerRegistry.Register("g06.trim.root", "mod.a", "Trim Root", null);
            True(root.Entry == same.Entry, "id and owner are trimmed before comparison");
            var child = ProfilerRegistry.Register("g06.trim.child", "mod.a", "Trim Child", " g06.trim.root ");
            Equal(1, child.Entry!.Depth, "parent id is trimmed for lookup");
            True(child.Entry == ProfilerRegistry.Register("  g06.trim.child  ", "mod.a", "Trim Child", "g06.trim.root").Entry, "trimmed child registration reuses the handle");
            Reject<InvalidOperationException>(() => ProfilerRegistry.Register("g06.trim.root", "mod.b", "Trim Root", null));
            Reject<InvalidOperationException>(() => ProfilerRegistry.Register("g06.trim.root", " mod.b ", "Trim Root", null));
            Reject<InvalidOperationException>(() => ProfilerRegistry.Register(" g06.trim.root ", "mod.a", "Trim Root", "g06.trim.child"));
            Reject<ArgumentException>(() => ProfilerRegistry.Register("   ", "mod.a", "Blank Id", null));
            Reject<ArgumentException>(() => ProfilerRegistry.Register("g06.trim.blank", "   ", "Blank Owner", null));
            Reject<ArgumentException>(() => ProfilerRegistry.Register("g06.trim.orphan", "mod.a", "Orphan", "  g06.trim.missing  "));
            Reject<ArgumentException>(() => ProfilerRegistry.Register("g06.trim.ws", "mod.a", "Ws", "   "));
        }
    }
}
