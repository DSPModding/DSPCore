using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using DSPCore.NebulaAdapter;
using HarmonyLib;
using NebulaAPI;
using NebulaAPI.DataStructures;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void DataPostLoadPhaseAndVanillaRefresh()
    {
        var order = new List<string>();
        var vanillaItem = new ItemProto { ID = 1001, Name = "Iron" };
        var registeredItem = new ItemProto { ID = 9500, Name = "Custom" };
        var vanillaRecipe = new RecipeProto { ID = 1, Name = "Smelt" };
        var vanillaTech = new TechProto { ID = 1001, Name = "Tech" };
        LDB.items.dataArray = new[] { vanillaItem, registeredItem };
        LDB.recipes.dataArray = new[] { vanillaRecipe };
        LDB.techs.dataArray = new[] { vanillaTech };

        ProtoRegistrationRuntime.ResetForTests();
        DspCore.ProtoRegistration.RegisterItem(registeredItem, "mod.a");

        DspCore.ProtoRegistration.Data("mod.a", _ => order.Add("data"));
        DspCore.ProtoRegistration.DataUpdates("mod.a", _ => order.Add("updates"));
        DspCore.ProtoRegistration.DataFinalFixes("mod.a", ctx =>
        {
            order.Add("final");
            ctx.RefreshVanillaProtos();
        });
        DspCore.ProtoRegistration.DataPostLoad("mod.b", ctx =>
        {
            True(ctx.Access.CanMutate, "PostLoad allows inspection/post-mutation");
            order.Add("post.b");
        }, after: new[] { "mod.a" });
        DspCore.ProtoRegistration.DataPostLoad("mod.a", _ => order.Add("post.a"));

        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        Equal(1, vanillaItem.PreloadCalls, "vanilla item preloaded once by RefreshVanillaProtos");
        Equal(0, registeredItem.PreloadCalls, "registered item skipped by RefreshVanillaProtos");
        Equal(1, vanillaRecipe.PreloadCalls, "vanilla recipe preloaded once");
        Equal(1, vanillaTech.PreloadCalls, "vanilla tech Preload called once");
        Equal(1, vanillaTech.Preload2Calls, "vanilla tech Preload2 called once");

        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(1, registeredItem.PreloadCalls, "registered item preloaded during derived cache rebuild");

        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.PostLoad);
        SequenceEqual(new[] { "data", "updates", "final", "post.a", "post.b" }, order, "PostLoad runs after FinalFixes and respects after ordering");
    }

    private static void MountedAssetBundleHandleLookup()
    {
        var bundleFile = Path.Combine(BepInEx.Paths.ConfigPath, "laserbundle");
        Directory.CreateDirectory(BepInEx.Paths.ConfigPath);
        File.WriteAllBytes(bundleFile, new byte[] { 1, 2, 3, 4 });
        var fullPath = Path.GetFullPath(bundleFile);
        var shader = new Shader();
        AssetBundle.RegisterTestAssets(bundleFile, new Dictionary<string, UnityEngine.Object>(StringComparer.Ordinal)
        {
            ["assets/laser/beam.shader"] = shader
        });

        try
        {
            var pack = ModResources.Pack("mod.bundle", BepInEx.Paths.ConfigPath, typeof(Program).Assembly);
            var mount = pack.MountAssetBundle("laserbundle", "Assets/Laser/", "assets/laser/");
            True(mount.Bundle != null, "mount exposes AssetBundle handle");
            True(pack.TryGetAssetBundle("laserbundle", out var byName) && ReferenceEquals(mount.Bundle, byName), "lookup by filename");
            True(ModResources.TryGetAssetBundle(fullPath, out var byFull) && ReferenceEquals(mount.Bundle, byFull), "lookup by full path");
            True(ModResources.TryGetAssetBundle("Assets/Laser/", out var byPrefix) && ReferenceEquals(mount.Bundle, byPrefix), "lookup by virtual prefix");
            False(ModResources.TryGetAssetBundle("nonexistent-bundle", out _), "missing bundle returns false");
        }
        finally
        {
            AssetBundle.TestAssets.Remove(fullPath);
            VirtualIconRegistry.ResetForTests();
        }
    }

    private static void BuildingParameterRecipeMatcherTranspiler()
    {
        var machineField = AccessTools.Field(typeof(PrefabDesc), nameof(PrefabDesc.assemblerRecipeType))!;
        var recipeField = AccessTools.Field(typeof(BuildingParameters), nameof(BuildingParameters.recipeType))!;
        var target = new Label();
        var branchLabel = new Label();

        var recipeFirstBranch = new CodeInstruction(OpCodes.Beq, target);
        recipeFirstBranch.labels.Add(branchLabel);
        var machineFirstBranch = new CodeInstruction(OpCodes.Bne_Un_S, target);

        var input = new List<CodeInstruction>
        {
            // Pattern 1: [recipeType, machineType] beq target
            new(OpCodes.Ldarg_0),
            new(OpCodes.Ldfld, recipeField),
            new(OpCodes.Ldloc_0),
            new(OpCodes.Ldfld, machineField),
            recipeFirstBranch,

            // Pattern 2: [machineType, recipeType] bne.un.s target
            new(OpCodes.Ldloc_1),
            new(OpCodes.Ldfld, machineField),
            new(OpCodes.Ldarg_0),
            new(OpCodes.Ldfld, recipeField),
            machineFirstBranch,
            new(OpCodes.Ret),
        };

        var rewritten = RecipeTypeRuntime.PatchBuildingParameterRecipeChecks(input).ToList();
        Equal(input.Count + 2, rewritten.Count, "inserted two matcher calls");
        Equal(OpCodes.Call, rewritten[4].opcode, "recipe-first call inserted before branch");
        Equal(nameof(RecipeTypeRuntime.CanRecipeBeUsedByMachineType), ((System.Reflection.MethodInfo)rewritten[4].operand!).Name, "recipe-first helper");
        Equal(1, rewritten[4].labels.Count, "branch label moved to inserted call");
        Equal(OpCodes.Brtrue, rewritten[5].opcode, "beq rewritten to brtrue");
        Equal(0, rewritten[5].labels.Count, "branch label cleared from brtrue");

        Equal(OpCodes.Call, rewritten[10].opcode, "machine-first call inserted before branch");
        Equal(nameof(RecipeTypeRuntime.CanMachineTypeUseRecipeType), ((System.Reflection.MethodInfo)rewritten[10].operand!).Name, "machine-first helper");
        Equal(OpCodes.Brfalse, rewritten[11].opcode, "bne.un.s rewritten to brfalse");

        var secondPass = RecipeTypeRuntime.PatchBuildingParameterRecipeChecks(rewritten).ToList();
        Equal(rewritten.Count, secondPass.Count, "transpiler is idempotent");
    }

    private static void MegaStructureReceiverProductUpdateAndPowerLabels()
    {
        var descriptor = new MegaStructureDescriptor("mod.ergo:decompressor", "mod.ergo", "Decompressor")
        {
            ReceiverProducts = new[] { new MegaStructureReceiverProduct(1101, 6000000L, true) },
            FormatPowerLabels = _ => new MegaStructurePowerLabels(Label2: "Power", ShowLegend4: false)
        };
        MegaStructures.Register(descriptor);

        int revBefore = MegaStructures.Revision;
        True(MegaStructures.UpdateReceiverProducts("mod.ergo:decompressor",
            products => products.Select(p => p with { ProductHeat = p.ProductHeat * 10 }).ToArray()), "receiver products updated");
        True(MegaStructures.Revision > revBefore, "revision bumped on receiver update");
        var updated = MegaStructures.GetAll().Single(d => d.Key == "mod.ergo:decompressor");
        Equal(60000000L, updated.ReceiverProducts[0].ProductHeat, "updated product heat visible");
        True(updated.FormatPowerLabels?.Invoke(null!) is { Label2: "Power", ShowLegend4: false }, "power label override preserved");
        False(MegaStructures.UpdateReceiverProducts(MegaStructures.VanillaDysonSphereKey, p => p), "cannot mutate vanilla sphere");
        Reject<ArgumentException>(() => MegaStructures.UpdateReceiverProducts("mod.ergo:decompressor",
            _ => new[] { new MegaStructureReceiverProduct(1101, 0L) }));
    }

    private static void MultiplayerStateChangeRelay()
    {
        var transport = new StateChangeTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            var applied = new List<int>();
            Multiplayer.RegisterStateChange("mod.sync/value", "mod.sync", reader =>
            {
                int value = reader.ReadInt32();
                if (value < 0) return false;
                applied.Add(value);
                return true;
            });

            // Client sends -> goes through SendHostRelay
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 5, new ushort[] { 1, 5 }));
            True(Multiplayer.SendStateChange("mod.sync/value", w => w.Write(42)), "client sends via host relay");
            Equal(1, transport.HostRelays.Count, "client used host relay");

            // Client receives host packet -> applies; ignores non-host packet
            var payload42 = Multiplayer.Write(w => w.Write(42));
            Multiplayer.DispatchPacket("mod.sync/value", payload42, new MultiplayerPacketContext(5, false));
            Equal(0, applied.Count, "client ignores non-host broadcast");
            Multiplayer.DispatchPacket("mod.sync/value", payload42, new MultiplayerPacketContext(1, true));
            SequenceEqual(new[] { 42 }, applied, "client applies host broadcast");

            // Host receives remote client change -> validates, applies, relays to others
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 5, 7 }));
            var payload99 = Multiplayer.Write(w => w.Write(99));
            Multiplayer.DispatchHostRelay("mod.sync/value", payload99, new MultiplayerPacketContext(5, false));
            SequenceEqual(new[] { 42, 99 }, applied, "host applied valid remote client change");
            Equal(1, transport.OthersSends.Count, "host relayed valid change to others");
            Equal((ushort)5, transport.OthersSends[0].Excluded, "sender excluded from relay");

            // Host rejects invalid change -> no relay
            var payloadBad = Multiplayer.Write(w => w.Write(-1));
            Multiplayer.DispatchHostRelay("mod.sync/value", payloadBad, new MultiplayerPacketContext(5, false));
            Equal(1, transport.OthersSends.Count, "rejected change not relayed");

            // Host ignores unknown disconnected sender
            Multiplayer.DispatchHostRelay("mod.sync/value", payload99, new MultiplayerPacketContext(99, false));
            Equal(2, applied.Count, "disconnected sender ignored");

            // Loop guard while handling remote request
            transport.IsHandlingRemoteRequest = true;
            False(Multiplayer.SendStateChange("mod.sync/value", w => w.Write(100)), "loop guard blocks send during remote request");
            transport.IsHandlingRemoteRequest = false;
            True(Multiplayer.SendStateChange("mod.sync/value", w => w.Write(100)), "host broadcasts directly");
            Equal(1, transport.PacketSends.Count, "host used SendPacket");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
        }
    }

    private static void MultiplayerJoinSyncAndClientIntoOtherSave()
    {
        var snapshot = new ProtoIdSnapshot([]);
        var events = new List<string>();
        Multiplayer.RegisterModSync("mod.immediate", "1.0", w => w.Write(11));
        Multiplayer.RegisterModSyncWhenWorldReady("mod.deferred", "1.0", w => w.Write(22));
        var frame = Multiplayer.Write(w => NebulaProtoIdHandshake.Export(w, snapshot));

        DspCore.ResetForTests();
        Saves.Register("mod.immediate", _ => { }, _ => { }, () => events.Add("immediate:intoOtherSave"));
        Saves.Register("mod.deferred", _ => { }, _ => { }, () => events.Add("deferred:intoOtherSave"));
        Multiplayer.RegisterModSync("mod.immediate", "1.0", importJoinState: r => events.Add("immediate:import=" + r.ReadInt32()));
        Multiplayer.RegisterModSyncWhenWorldReady("mod.deferred", "1.0", importWhenWorldReady: r => events.Add("deferred:worldReady=" + r.ReadInt32()));

        Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 5, new ushort[] { 1, 5 }));
        Multiplayer.Read(frame, r => NebulaProtoIdHandshake.Import(r, snapshot));
        SequenceEqual(new[] { "immediate:import=11" }, events, "immediate ran during handshake; deferred waited for world");

        SaveRuntime.OnNewGame();
        SequenceEqual(new[] { "immediate:import=11", "deferred:intoOtherSave", "deferred:worldReady=22" }, events,
            "client OnNewGame skipped IntoOtherSave for immediate sync and flushed deferred sync after IntoOtherSave");

        // Subsequent offline new game runs IntoOtherSave for both mods
        events.Clear();
        Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
        SaveRuntime.OnNewGame();
        SequenceEqual(new[] { "deferred:intoOtherSave", "immediate:intoOtherSave" }, events, "offline NewGame runs IntoOtherSave normally");
    }

    private static void MultiplayerPlayerStateQuery()
    {
        var adapter = new NebulaMultiplayerTransport(new BepInEx.Logging.ManualLogSource());
        var session = new Session
        {
            IsServer = true,
            LocalPlayer = new NebulaAPI.Player
            {
                IsHost = true,
                Data = new PlayerData
                {
                    PlayerId = 1,
                    Username = "Host",
                    LocalPlanetId = 101,
                    LocalStarId = 1,
                    UPosition = new Double3(1.5, 2.5, 3.5),
                    LocalPlanetPosition = new Float3(4f, 5f, 6f)
                }
            }
        };
        var roster = new NebulaPlayerRoster.Roster();
        roster.Connected[7] = new NebulaAPI.Player
        {
            IsHost = false,
            Data = new PlayerData
            {
                PlayerId = 7,
                Username = "Alice",
                LocalPlanetId = 302,
                LocalStarId = 3,
                UPosition = new Double3(10.0, 20.0, 30.0),
                LocalPlanetPosition = new Float3(1f, 2f, 3f)
            }
        };
        NebulaModAPI.MultiplayerSession = session;
        NebulaPlayerRoster.Players = roster;
        Multiplayer.RegisterTransport(adapter);
        try
        {
            True(Multiplayer.TryGetPlayerState(1, out var hostState), "local host state resolved");
            Equal("Host", hostState.Username, "host username");
            Equal(101, hostState.PlanetId, "host planet");

            True(Multiplayer.TryGetPlayerState(7, out var remoteState), "remote player state resolved");
            Equal("Alice", remoteState.Username, "remote username");
            Equal(302, remoteState.PlanetId, "remote planet");
            Equal(3, remoteState.StarId, "remote star");

            True(Multiplayer.TryGetPlayerLocation(7, out var planetId, out var uPos), "remote location resolved");
            Equal(302, planetId, "location planetId");
            Equal(new VectorLF3(10.0, 20.0, 30.0), uPos, "location uPosition");

            False(Multiplayer.TryGetPlayerState(99, out _), "unknown player returns false");
            False(Multiplayer.TryGetPlayerLocation(0, out _, out _), "player 0 returns false");
        }
        finally
        {
            Multiplayer.UnregisterTransport(adapter);
            NebulaPlayerRoster.Players = null;
            NebulaModAPI.MultiplayerSession = null!;
        }
    }

    private static void OptionTypedCoexistenceAndBindExisting()
    {
        var modConfig = new BepInEx.Configuration.ConfigFile();
        OptionRuntime.BindForTests();
        const string owner = "mod.typed";
        Options.UseConfigFile(owner, "config", modConfig);
        var page = Options.Page("settings", owner, "Typed Mod");
        var section = page.Section("config");

        // 1. Pre-existing strongly-typed BepInEx ConfigEntry<double> hosted via BindExisting
        var rawSpeed = modConfig.Bind("config", "SpeedFactor", 0.25d, "Assembly speed factor");
        var rawFlag = modConfig.Bind("config", "EnableFeature", true, "Feature toggle");
        var rawMode = modConfig.Bind("config", "Mode", TestMode.Second, "Mode enum");

        var speedOpt = section.BindExisting(rawSpeed, new OptionUi(DisplayName: "Speed") { CanReset = true });
        var flagOpt = section.BindExisting(rawFlag, new OptionUi(DisplayName: "Enable"));
        var modeOpt = section.BindExisting(rawMode, new OptionUi(DisplayName: "Mode"));

        double lastSpeed = 0d;
        int speedEvents = 0;
        int rawSpeedEvents = 0;
        speedOpt.Changed += v => { lastSpeed = v; speedEvents++; };
        rawSpeed.SettingChanged += (_, _) => rawSpeedEvents++;

        // Updating via OptionEntry writes back to original ConfigEntry<double> with full precision
        speedOpt.Value = 0.123456789012345d;
        Equal(0.123456789012345d, rawSpeed.Value, "OptionEntry write updates existing ConfigEntry<double>");
        Equal(1, rawSpeedEvents, "existing ConfigEntry SettingChanged fired once");
        Equal(1, speedEvents, "OptionEntry Changed fired once");
        Equal(0.123456789012345d, lastSpeed, "Changed callback received full double value");

        // Updating via original ConfigEntry<double> notifies OptionEntry
        rawSpeed.Value = 1.5d;
        Equal(1.5d, speedOpt.Value, "ConfigEntry write visible from OptionEntry");
        Equal(2, speedEvents, "OptionEntry Changed fired on external ConfigEntry write");
        Equal(1.5d, lastSpeed, "Changed callback received external write");

        // Reset restores original default value
        speedOpt.Reset();
        Equal(0.25d, rawSpeed.Value, "Reset restores original double default");

        // Updating bool and enum via OptionRuntime.SetString (simulating in-game Apply)
        True(OptionRuntime.SetString(owner, "config", "EnableFeature", "False"), "SetString updates hosted bool entry");
        False(rawFlag.Value, "raw ConfigEntry<bool> updated");
        False(flagOpt.Value, "OptionEntry<bool> updated");

        True(OptionRuntime.SetString(owner, "config", "Mode", "First"), "SetString updates hosted enum entry");
        Equal(TestMode.First, rawMode.Value, "raw ConfigEntry<TEnum> updated");
        Equal(TestMode.First, modeOpt.Value, "OptionEntry<TEnum> updated");

        // 2. Option bound first via DSPCore can still be bound as strongly-typed ConfigEntry<T> afterwards
        var dOpt = section.BindDouble("NewDouble", 0.5d, "Native double option");
        var typedAfter = modConfig.Bind("config", "NewDouble", 0.5d, "Native double option");
        Equal(0.5d, typedAfter.Value, "subsequent Config.Bind<double> succeeds without InvalidCastException");
        typedAfter.Value = 2.75d;
        Equal(2.75d, dOpt.Value, "subsequent typed bind shares underlying entry");

        // 3. Range BindExisting on int and double
        var rawLevel = modConfig.Bind("config", "Level", 2, "Level");
        var levelOpt = section.BindExisting(rawLevel, 1, 5, new OptionUi(DisplayName: "Level"));
        var levelDesc = DspCore.Options.GetAll().Single(d => d.OwnerModGuid == owner && d.Key == "Level");
        Equal(OptionValueKind.IntRange, levelDesc.Kind, "int range BindExisting registers IntRange descriptor");
        levelOpt.Value = 99;
        Equal(5, rawLevel.Value, "int range BindExisting clamps upper bound");
    }

    private sealed class StateChangeTransport : IMultiplayerSessionTransport
    {
        public readonly List<(string Id, byte[] Payload)> PacketSends = new();
        public readonly List<(string Id, byte[] Payload)> HostRelays = new();
        public readonly List<(ushort Excluded, string Id, byte[] Payload)> OthersSends = new();

        public MultiplayerSessionState Session => Multiplayer.Session;
        public bool IsHandlingRemoteRequest { get; set; }
        public ushort RemoteRequestAuthor => 0;

        public bool SendPacket(string packetId, byte[] payload, MultiplayerSendTarget target, int targetId)
        {
            PacketSends.Add((packetId, payload));
            return true;
        }

        public bool SendHostRelay(string packetId, byte[] payload)
        {
            HostRelays.Add((packetId, payload));
            return true;
        }

        public bool RequestPlanetData(string requestId, int planetId) => true;
        public bool SendPacketToPlayer(string packetId, byte[] payload, ushort playerId) => true;

        public bool SendPacketToOthers(string packetId, byte[] payload, ushort excludedPlayerId)
        {
            OthersSends.Add((excludedPlayerId, packetId, payload));
            return true;
        }
    }
}
