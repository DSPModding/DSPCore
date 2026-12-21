using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using DSPCore;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static class FoundationRegistryBoundaryTests
{
    internal static void Run()
    {
        DspCore.ResetForTests();
        BgmOverrideRuntime.ResetForTests();
        try
        {
            IconSetValidationOwnershipAndSnapshots();
            DiagnosticConcurrentReportStaysManual();
            RepeatedBgmPlayRetriesRegistration();
        }
        finally
        {
            BgmOverrideRuntime.ResetForTests();
            DspCore.ResetForTests();
        }
    }

    private static void IconSetValidationOwnershipAndSnapshots()
    {
        var icons = new IconSetRegistry();
        Throws<ArgumentNullException>(() => icons.Register(null!));
        Throws<ArgumentException>(() => icons.Register(new IconDescriptor("", "mod.a", "a.png")));
        Throws<ArgumentException>(() => icons.Register(new IconDescriptor("   ", "mod.a", "a.png")));
        Throws<ArgumentException>(() => icons.Register(new IconDescriptor("icon", "", "a.png")));
        Throws<ArgumentException>(() => icons.Register(new IconDescriptor("icon", "   ", "a.png")));
        Equal(0, icons.GetAll().Count, "invalid icon registrations leave the registry empty");

        False(icons.TryGet(null!, out _), "null icon lookup returns false");
        False(icons.TryGet("", out _), "empty icon lookup returns false");
        False(icons.TryGet("   ", out _), "blank icon lookup returns false");
        False(icons.TryGet("missing", out _), "missing icon lookup returns false");

        var first = new IconDescriptor("icon", "mod.a", "first.png");
        icons.Register(first);
        True(icons.TryGet("icon", out var found), "registered icon can be looked up");
        True(ReferenceEquals(first, found), "icon lookup returns the registered descriptor");

        var snapshot = icons.GetAll();
        Equal(1, snapshot.Count, "icon snapshot starts with one descriptor");
        var replacement = new IconDescriptor("icon", "mod.a", "second.png");
        icons.Register(replacement);
        True(icons.TryGet("icon", out found), "same-mod replacement can be looked up");
        True(ReferenceEquals(replacement, found), "same-mod registration replaces the earlier descriptor");
        Equal(1, snapshot.Count, "earlier icon snapshot is not mutated by replacement");
        Equal("first.png", snapshot.Single().AssetPath, "earlier icon snapshot keeps the old descriptor");

        Throws<InvalidOperationException>(
            () => icons.Register(new IconDescriptor("icon", "mod.b", "other.png")),
            "another mod cannot overwrite an existing icon id");
        True(icons.TryGet("icon", out found), "rejected cross-mod icon registration keeps the owner");
        True(found.OwnerModGuid == "mod.a" && found.AssetPath == "second.png", "cross-mod rejection keeps the original descriptor");

        icons.Register(new IconDescriptor("icon2", "mod.b", "third.png"));
        Equal(2, icons.GetAll().Count, "new icon id is stored");
        Equal(1, snapshot.Count, "existing icon snapshot still excludes later registrations");

        Parallel.For(0, 64, new ParallelOptions { MaxDegreeOfParallelism = 2 }, i =>
        {
            var id = "parallel." + (i % 8);
            icons.Register(new IconDescriptor(id, "mod.parallel", "p" + i + ".png"));
            if (!icons.TryGet(id, out _))
            {
                throw new InvalidOperationException("parallel icon registration was not visible to lookup.");
            }
        });
        var published = icons.GetAll();
        Equal(10, published.Count, "parallel registrations keep one descriptor per id");
        for (int slot = 0; slot < 8; slot++)
        {
            string key = "parallel." + slot;
            True(icons.TryGet(key, out var current) && ReferenceEquals(current, published.Single(d => d.Id == key)),
                "enumeration and lookup agree after concurrent replacements");
            True(Enumerable.Range(0, 8).Any(batch => current.AssetPath == $"p{batch * 8 + slot}.png"),
                "concurrent updates cannot publish a path registered for a different icon");
        }
    }

    private static void DiagnosticConcurrentReportStaysManual()
    {
        var diagnostics = new DiagnosticRegistry();
        Throws<ArgumentNullException>(() => diagnostics.Report(null!));
        Equal(0, diagnostics.GetIssues().Count, "null diagnostic report is rejected");

        for (int i = 0; i < 400; i++)
        {
            DspCore.ProtoRegistration.RegisterItem(new ItemProto
            {
                ID = 2000 + i,
                GridIndex = 1000 + (i % 200)
            }, "mod.diag");
        }

        const int manualReports = 200;
        using var start = new ManualResetEventSlim(false);
        var reportTask = Task.Run(() =>
        {
            start.Wait();
            for (int i = 0; i < manualReports; i++)
            {
                diagnostics.Report(new DiagnosticIssue(
                    DiagnosticSeverity.Info,
                    "mod.manual",
                    "manual." + i,
                    "manual diagnostic " + i));
                Thread.Yield();
            }
        });
        var checkTask = Task.Run(() =>
        {
            start.Wait();
            for (int i = 0; i < 40; i++)
            {
                diagnostics.RunBuiltInChecks();
            }
        });

        start.Set();
        Task.WaitAll(reportTask, checkTask);

        var beforeRefresh = diagnostics.GetIssues();
        diagnostics.RunBuiltInChecks();
        var issues = diagnostics.GetIssues();
        Equal(beforeRefresh.Count, issues.Count, "repeated scans replace derived issues without accumulating or losing reports");
        for (int i = 0; i < manualReports; i++)
        {
            var code = "manual." + i;
            var retained = issues.Single(issue => issue.Code == code);
            Equal("mod.manual", retained.OwnerModGuid, "a refresh must preserve report attribution");
            Equal(DiagnosticSeverity.Info, retained.Severity, "grid conflicts cannot promote an advisory report");
        }

        True(issues.Any(issue => issue.Code == "proto.gridIndex.duplicate"), "built-in check still records duplicate GridIndex issues");
        var builtInField = typeof(DiagnosticRegistry).GetField("builtInIssues", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var builtIn = (IEnumerable<DiagnosticIssue>)builtInField.GetValue(diagnostics)!;
        False(builtIn.Any(issue => issue.Code.StartsWith("manual.", StringComparison.Ordinal)),
            "concurrent manual reports do not leak into built-in results");
    }

    private static void RepeatedBgmPlayRetriesRegistration()
    {
        BgmOverrideRuntime.ResetForTests();
        VFAudio.audioVolume = 1f;
        VFAudio.musicVolume = 1f;
        Time.unscaledDeltaTime = 0f;

        var bank = new AudioBank(
            typeof(FoundationRegistryBoundaryTests).Assembly,
            "FoundationRegistryBoundaryTests.bundle",
            new[] { "track" });
        var runtime = (EmbeddedAudioRuntime)typeof(AudioBank)
            .GetField("runtime", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(bank)!;
        var sources = (List<AudioSource>)typeof(EmbeddedAudioRuntime)
            .GetField("sources", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(runtime)!;
        sources.Add(new AudioSource
        {
            gameObject = new GameObject("track"),
            clip = new AudioClip("track", 10f)
        });
        typeof(EmbeddedAudioRuntime)
            .GetField("loaded", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, true);

        True(bank.Play(0), "initial BGM play succeeds");
        True(BgmOverrideRuntime.Owner == runtime, "initial BGM play registers ownership");
        BgmOverrideRuntime.Owner = null;
        True(bank.Play(0), "repeated BGM play on the current override succeeds");
        True(BgmOverrideRuntime.Owner == runtime, "repeated BGM play retries registration for the current override");
        True(sources[0].IsPlaying, "reacquiring ownership still starts the requested track");
        bank.RestoreVanilla(0f);
        False(sources[0].IsPlaying, "restoring the recovered bank stops its source");
        Equal(1, BgmOverrideRuntime.RestoreCalls, "recovery has one matching restore");
        bank.Unload();
        Equal(1, BgmOverrideRuntime.RestoreCalls, "teardown cannot restore twice");
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}: expected {expected}, got {actual}.");
        }
    }

    private static void True(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void False(bool value, string message)
    {
        if (value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Throws<T>(Action action, string message = "Expected exception was not thrown")
        where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }

        throw new InvalidOperationException(message);
    }
}
