using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void GalaxyLifecycleBoundaryTests()
    {
        static void ImportRaw(Action<BinaryWriter> write)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true)) write(writer);
            using var reader = new BinaryReader(new MemoryStream(stream.ToArray()), Encoding.UTF8);
            CreateGalaxyLifecycleSaveHandler().Import(reader);
        }

        Reject<InvalidDataException>(() => ImportRaw(writer =>
        {
            writer.Write(1);
            writer.Write(-1);
        }));
        Reject<InvalidDataException>(() => ImportRaw(writer =>
        {
            writer.Write(1);
            writer.Write(0);
            writer.Write(-1);
        }));

        DspCore.ResetForTests();
        int factoryCalls = 0;
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("factory.reentry", "mod.test", current =>
        {
            if (++factoryCalls == 1) GalaxyLifecycleRuntime.EnsureGalaxy(current);
            return new CallbackGalaxySystem();
        }));
        GalaxyLifecycleRuntime.EnsureGalaxy(new GalaxyData { stars = Array.Empty<StarData>() });
        Equal(1, factoryCalls, "a factory reentering ensure must not create itself twice");

        DspCore.ResetForTests();
        var starAttempts = new List<int>();
        DspCore.StarSystems.Register(new StarSystemDescriptor("retry.star", "mod.test", star =>
        {
            starAttempts.Add(star.id);
            return new CallbackStarSystem();
        }));
        var galaxy = new GalaxyData { stars = new StarData[] { null!, new StarData { id = 2 } } };
        GalaxyLifecycleRuntime.EnsureGalaxy(galaxy);
        SequenceEqual(new[] { 2 }, starAttempts, "non-null star initializes while another slot is null");
        galaxy.stars[0] = new StarData { id = 1 };
        GalaxyLifecycleRuntime.EnsureGalaxy(galaxy);
        SequenceEqual(new[] { 2, 1 }, starAttempts, "star added after a null slot is not skipped by cached counts");

        DspCore.ResetForTests();
        var galaxyCreated = new List<GalaxyData>();
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("switch.galaxy", "mod.test", galaxy =>
        {
            galaxyCreated.Add(galaxy);
            return new CallbackGalaxySystem();
        }));
        DspCore.StarSystems.Register(new StarSystemDescriptor("switch.star", "mod.test", _ => new CallbackStarSystem()));
        var incompleteGalaxy = new GalaxyData { stars = new StarData[] { null! } };
        GalaxyLifecycleRuntime.EnsureGalaxy(incompleteGalaxy);
        var nextGalaxy = new GalaxyData { stars = new StarData[] { new StarData { id = 5 } } };
        GalaxyLifecycleRuntime.EnsureGalaxy(nextGalaxy);
        SequenceEqual(new[] { incompleteGalaxy, nextGalaxy }, galaxyCreated, "switching galaxies after an incomplete ensure rebuilds systems");

        DspCore.ResetForTests();
        var clearCreated = 0;
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("reentrant.clear", "mod.test", _ =>
        {
            clearCreated++;
            return new CallbackGalaxySystem
            {
                DuringInit = () =>
                {
                    if (clearCreated == 1) GalaxyLifecycleRuntime.ClearAllState();
                }
            };
        }));
        var clearingGalaxy = new GalaxyData { stars = new StarData[] { new StarData { id = 1 } } };
        GalaxyLifecycleRuntime.EnsureGalaxy(clearingGalaxy);
        Equal(1, clearCreated, "first ensure creates the system before clearing");
        Equal(12, ExportGalaxyLifecycleSave().Length, "reentrant clear is not overwritten by outer ensure");
        GalaxyLifecycleRuntime.EnsureGalaxy(clearingGalaxy);
        Equal(2, clearCreated, "cleared state is ensured again on the next call");
        True(ExportGalaxyLifecycleSave().Length > 12, "second ensure caches the recreated system");

        DspCore.ResetForTests();
        var secondCreated = 0;
        var registered = false;
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("reentrant.first", "mod.test", _ =>
            new CallbackGalaxySystem
            {
                DuringInit = () =>
                {
                    if (registered) return;
                    registered = true;
                    DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("reentrant.second", "mod.other", _ =>
                    {
                        secondCreated++;
                        return new CallbackGalaxySystem();
                    }));
                }
            }));
        var active = new GalaxyData();
        GalaxyLifecycleRuntime.EnsureGalaxy(active);
        Equal(1, secondCreated, "system registered during Init is initialized in the same ensure pass");
        var original = ExportGalaxyLifecycleSave();
        GalaxyLifecycleRuntime.EnsureGalaxy(active);
        Equal(1, secondCreated, "stable galaxy does not recreate the late registration");
        SequenceEqual(original, ExportGalaxyLifecycleSave(), "repeat ensure preserves both owners' save records");
        GalaxyLifecycleRuntime.ClearAllState();
        GalaxyLifecycleRuntime.EnsureGalaxy(active);
        Equal(2, secondCreated, "world cleanup invalidates both owners even when the galaxy object is reused");
        SequenceEqual(original, ExportGalaxyLifecycleSave(), "clean recreation restores the same registrations exactly once");
    }

    private sealed class CallbackGalaxySystem : CoreGalaxySystem
    {
        public Action? DuringInit;

        public override void Init() => DuringInit?.Invoke();
    }

    private sealed class CallbackStarSystem : CoreStarSystem
    {
    }
}
