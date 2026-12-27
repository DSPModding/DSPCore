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
    private static void OnProtosLoadedAndVanillaRefresh()
    {
        var order = new List<string>();
        var vanillaItem = new ItemProto { ID = 1001, Name = "Iron" };
        var registeredItem = new ItemProto { ID = 9500, Name = "Custom" };
        var vanillaRecipe = new RecipeProto { ID = 1, Name = "Smelt" };
        var vanillaTech = new TechProto { ID = 1001, Name = "Tech" };
        LDB.items.dataArray = new[] { vanillaItem };
        LDB.recipes.dataArray = new[] { vanillaRecipe };
        LDB.techs.dataArray = new[] { vanillaTech };

        ProtoRegistrationRuntime.ResetForTests();
        var writer = DspCore.Bind("mod.a", ModKind.Standard);
        var reader = DspCore.Bind("mod.b", ModKind.Standard);
        writer.CreateProtos(ctx =>
        {
            ctx.RegisterItem("machine", registeredItem);
            order.Add("data");
        });
        False(ProtoIds.TryGetItemId("mod.a:machine", out _), "scheduling must not register an item during startup");
        writer.ModifyProtos(_ => order.Add("updates"));
        writer.FinalizeProtos(ctx =>
        {
            order.Add("final");
            ctx.RefreshVanillaProtos();
        });
        reader.OnProtosLoaded(ctx =>
        {
            False(ctx.CanMutate, "PostLoad is read-only");
            Reject<InvalidOperationException>(ctx.RefreshVanillaProtos);
            True(ReferenceEquals(ctx.GetItem("mod.a:machine"), registeredItem) && registeredItem.PreloadCalls == 3, "foreign reader sees the initialized object");
            order.Add("post.b");
        }).After("mod.a");
        writer.OnProtosLoaded(_ => order.Add("post.a"));

        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        Reject<InvalidOperationException>(() => writer.CreateProtos(_ => { }));
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        // Initial publication, one explicit refresh, then finalization must all refresh the same graph.
        Equal(3, vanillaItem.PreloadCalls, "vanilla relationships updated at all three boundaries");
        Equal(0, DspCore.Errors.Reports.Count, "Data inserted the custom item without a duplicate-ID error");
        True(ReferenceEquals(registeredItem, LDB.items.Select(9500)), "registered item in LDB before post-load");
        Equal(3, registeredItem.PreloadCalls, "registered item refreshed alongside vanilla");
        Equal(3, vanillaRecipe.PreloadCalls, "recipe references refreshed");
        Equal(3, vanillaTech.PreloadCalls, "tech preload follows relationship changes");
        Equal(3, vanillaTech.Preload2Calls, "tech second pass paired with preload");

        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.PostLoad);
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
        Equal("PasteRecipeFirst", ((System.Reflection.MethodInfo)rewritten[4].operand!).Name, "recipe-first helper");
        Equal(1, rewritten[4].labels.Count, "branch label moved to inserted call");
        Equal(OpCodes.Brtrue, rewritten[5].opcode, "beq rewritten to brtrue");
        Equal(0, rewritten[5].labels.Count, "branch label cleared from brtrue");

        Equal(OpCodes.Call, rewritten[10].opcode, "machine-first call inserted before branch");
        Equal("PasteMachineFirst", ((System.Reflection.MethodInfo)rewritten[10].operand!).Name, "machine-first helper");
        Equal(OpCodes.Brfalse, rewritten[11].opcode, "bne.un.s rewritten to brfalse");

        var secondPass = RecipeTypeRuntime.PatchBuildingParameterRecipeChecks(rewritten).ToList();
        Equal(rewritten.Count, secondPass.Count, "transpiler is idempotent");
    }

    private static void MegaStructureReceiverProductUpdateAndPowerLabels()
    {
        var owner = DspCore.Bind("mod.ergo", ModKind.Standard);
        var descriptor = new MegaStructureDescriptor(owner, "mod.ergo:decompressor", "Decompressor")
        {
            ReceiverProducts = new[] { new MegaStructureReceiverProduct(1101, 6000000L, true) },
            FormatPowerLabels = _ => new MegaStructurePowerLabels { Label2 = "Power", ShowLegend4 = false }
        };
        MegaStructures.Register(descriptor);

        int revBefore = MegaStructures.Revision;
        True(owner.UpdateReceiverProducts("mod.ergo:decompressor",
            products => products.Select(p => p with { ProductHeat = p.ProductHeat * 10 }).ToArray()), "receiver products updated");
        True(MegaStructures.Revision > revBefore, "revision bumped on receiver update");
        var updated = MegaStructures.GetAll().Single(d => d.Key == "mod.ergo:decompressor");
        Equal(60000000L, updated.ReceiverProducts[0].ProductHeat, "updated product heat visible");
        True(updated.FormatPowerLabels?.Invoke(null!) is { Label2: "Power", ShowLegend4: false }, "power label override preserved");
        False(owner.UpdateReceiverProducts(MegaStructures.VanillaDysonSphereKey, p => p), "cannot mutate vanilla sphere");
        Reject<ArgumentException>(() => owner.UpdateReceiverProducts("mod.ergo:decompressor",
            _ => new[] { new MegaStructureReceiverProduct(1101, 0L) }));
        Equal(60000000L, MegaStructures.GetAll().Single(d => d.Key == "mod.ergo:decompressor").ReceiverProducts.Single().ProductHeat, "rejected heat leaves the last usable receiver intact");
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
                Multiplayer.SendStateChange("mod.sync/value", w => w.Write(value));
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

            Equal(1, transport.HostRelays.Count, "applying a host broadcast does not echo it back");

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
        DspCore.Bind("mod.immediate", ModKind.Standard).Save.Register(r => { if (r == null) events.Add("immediate:intoOtherSave"); }, _ => { });
        DspCore.Bind("mod.deferred", ModKind.Standard).Save.Register(r => { if (r == null) events.Add("deferred:intoOtherSave"); }, _ => { });
        Multiplayer.RegisterModSync("mod.immediate", "1.0", importJoinState: r => events.Add("immediate:import=" + r.ReadInt32()));
        Multiplayer.RegisterModSyncWhenWorldReady("mod.deferred", "1.0", importWhenWorldReady: r => events.Add("deferred:worldReady=" + r.ReadInt32()));

        Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 5, new ushort[] { 1, 5 }));
        Multiplayer.Read(frame, r => NebulaProtoIdHandshake.Import(r, snapshot));
        SequenceEqual(new[] { "immediate:import=11" }, events, "immediate ran during handshake; deferred waited for world");

        var demo = GameMain.data = new GameData();
        DSPGame.IsMenuDemo = true;
        try
        {
            SaveRuntimePatches.BeforeEndGame();
            DSPGame.IsMenuDemo = false; // StartGame clears this before Unity runs OnDestroy.
            SaveRuntimePatches.GameDataDestroy(demo);
        }
        finally
        {
            DSPGame.IsMenuDemo = false;
            GameMain.data = null;
        }
        Lifecycle.OnNewGame(() => events.Add("author"));
        SaveRuntimePatches.GameDataNewGame(new GameData(), false);
        SequenceEqual(new[] { "immediate:import=11" }, events, "failed new game preserves both join paths");
        SaveRuntimePatches.GameDataNewGame(new GameData(), true);
        SequenceEqual(new[] { "immediate:import=11", "deferred:intoOtherSave", "author", "deferred:worldReady=22" }, events,
            "client OnNewGame skipped IntoOtherSave for immediate sync and flushed deferred sync after IntoOtherSave");

        // Subsequent offline new game runs IntoOtherSave for both mods
        events.Clear();
        Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
        SaveRuntimePatches.GameDataNewGame(new GameData(), true);
        SequenceEqual(new[] { "deferred:intoOtherSave", "immediate:intoOtherSave", "author" }, events, "offline NewGame runs IntoOtherSave normally");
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
        var section = DspCore.Bind(owner, ModKind.Standard, config: modConfig).OptionsSection("config", "Typed Mod", pageId: "settings");

        // 1. Pre-existing strongly-typed BepInEx ConfigEntry<double> hosted via BindExisting
        var rawSpeed = modConfig.Bind("config", "SpeedFactor", 0.25d, "Assembly speed factor");
        var rawFlag = modConfig.Bind("config", "EnableFeature", true, "Feature toggle");
        var rawMode = modConfig.Bind("config", "Mode", TestMode.Second, "Mode enum");

        var speedOpt = section.BindExisting(rawSpeed).DisplayName("Speed").CanReset();
        var flagOpt = section.BindExisting(rawFlag).DisplayName("Enable");
        var modeOpt = section.BindExisting(rawMode).DisplayName("Mode");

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

        speedOpt.Value = rawSpeed.Value;
        Equal((1, 1), (rawSpeedEvents, speedEvents), "setting an unchanged value triggers no write loop");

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
        var levelOpt = section.BindExisting(rawLevel, 1, 5).DisplayName("Level");
        var levelDesc = DspCore.Options.GetAll().Single(d => d.OwnerModGuid == owner && d.Key == "Level");
        Equal(OptionValueKind.IntRange, levelDesc.Kind, "int range BindExisting registers IntRange descriptor");
        levelOpt.Value = 99;
        Equal(5, rawLevel.Value, "int range BindExisting clamps upper bound");
    }

    private static void OptionOptInSettingsVisibility()
    {
        var modConfig = new BepInEx.Configuration.ConfigFile();
        OptionRuntime.BindForTests();
        const string owner = "mod.optin";
        var section = DspCore.Bind(owner, ModKind.Standard, config: modConfig).OptionsSection("General", "Opt-In Mod", pageId: "main");

        // Default: ShowInSettings is false!
        var hiddenByDefault = section.BindBool("HiddenByDefault", true, "Should stay out of vanilla settings");
        var descDefault = DspCore.Options.GetAll().Single(d => d.OwnerModGuid == owner && d.Key == "HiddenByDefault");
        False(descDefault.ShowInSettings, "OptionSection binds keep ShowInSettings=false by default");

        // Fluent opt-in via .ShowInSettings(...)
        hiddenByDefault.DisplayName("展示名称").Order(15).CanReset(true).ShowInSettings();
        var descOptedIn = DspCore.Options.GetAll().Single(d => d.OwnerModGuid == owner && d.Key == "HiddenByDefault");
        True(descOptedIn.ShowInSettings, "ShowInSettings enables ShowInSettings");
        Equal("展示名称", descOptedIn.DisplayName, "ShowInSettings updates display name");
        Equal(15, descOptedIn.Order, "ShowInSettings updates order");
        True(descOptedIn.CanReset, "ShowInSettings updates CanReset");

        // Fluent opt-out via .HideFromSettings()
        hiddenByDefault.HideFromSettings();
        False(DspCore.Options.GetAll().Single(d => d.OwnerModGuid == owner && d.Key == "HiddenByDefault").ShowInSettings,
            "HideFromSettings hides option from vanilla settings page");

        // Explicit ShowInSettings() view opts in all items registered through it
        var settingsSection = section.ShowInSettings();
        settingsSection.BindInt("VisibleInt", 7, "Shown in settings");
        True(DspCore.Options.GetAll().Single(d => d.OwnerModGuid == owner && d.Key == "VisibleInt").ShowInSettings,
            "ShowInSettings sets ShowInSettings=true");

        // A single entry can opt in without exposing the whole section.
        section.BindBool("ExplicitFlag", false, "Explicitly shown").DisplayName("Flag").ShowInSettings();
        True(DspCore.Options.GetAll().Single(d => d.OwnerModGuid == owner && d.Key == "ExplicitFlag").ShowInSettings,
            "Explicit ShowInSettings is preserved");
    }

    private static void MultiplayerRemoteInventoryAndPendingDeliveries()
    {
        MultiplayerInventoryRuntime.ResetForTests();
        MultiplayerInventoryRuntime.Initialize();

        var localPkg = new StorageComponent
        {
            size = 4,
            isPlayerInventory = true,
            grids = new StorageComponent.GRID[4]
        };
        StorageComponent.itemStackCount = new int[2000];
        StorageComponent.itemStackCount[1101] = 100;
        GameMain.data = new GameData { mainPlayer = new Player { package = localPkg, sandCount = 500 } };

        // 1. Single-player local give & take
        PlayerInventoryResult giveRes = default;
        Multiplayer.RequestGivePlayerItem(0, 1101, 40, 20, r => giveRes = r);
        Equal(PlayerInventoryResultStatus.Succeeded, giveRes.Status, "single-player give succeeds");
        Equal(40, giveRes.ActualCount, "single-player added 40 items");
        Equal(40, localPkg.GetItemCount(1101), "package holds 40 items");

        PlayerInventoryResult takeRes = default;
        Multiplayer.RequestTakePlayerItem(0, 1101, 15, r => takeRes = r);
        Equal(PlayerInventoryResultStatus.Succeeded, takeRes.Status, "single-player take succeeds");
        Equal(15, takeRes.ActualCount, "single-player took 15 items");
        Equal(25, localPkg.GetItemCount(1101), "package holds 25 remaining items");

        int settled = 0;
        Multiplayer.RequestTakePlayerItems(0, [new(1101, 10), new(1101, 20)], (paid, receipts) =>
        {
            if (!paid && receipts.Count == 2 && receipts[0].ActualCount == 10 && receipts[1].ActualCount == 15) settled++;
        });
        Equal(1, settled, "partial batch delivers ordered receipts once");

        var main = GameMain.mainPlayer!;
        main.deliveryPackage = new DeliveryPackage { unlocked = true, grids = [new() { itemId = 1101, stackSize = 1 }] };
        Multiplayer.RequestGivePlayerItem(0, 1101, 402, 401, r => giveRes = r);
        Equal(401, giveRes.ActualCount, "receipt counts both inventories");
        Equal(400, giveRes.ActualInc, "actual points use vanilla split");
        Equal(1, giveRes.RemainingCount, "overflow stays undelivered");
        Equal(1, main.deliveryPackage.grids[0].count, "delivery slot filled once");
        Multiplayer.RequestGivePlayerItem(0, 1099, 50, 0, r => giveRes = r);
        Equal(550L, main.sandCount, "soil is credited outside inventory");
        Equal(0, giveRes.RemainingCount, "credited soil is not retried");
        main.package = null;
        Multiplayer.RequestGivePlayerItem(0, 1101, 1, 0, r => giveRes = r);
        Equal(PlayerInventoryResultStatus.Unavailable, giveRes.Status, "player exists before package initialization");
        main.package = localPkg;

        // 2. NebulaAdapter IMultiplayerPlayerInventoryProvider snapshot
        var remotePkg = new StorageComponent { size = 2, isPlayerInventory = true, grids = new StorageComponent.GRID[2] };
        remotePkg.grids[0] = new StorageComponent.GRID { itemId = 1101, count = 60, stackSize = 100 };
        var session = new Session { IsServer = true };
        session.LocalPlayer.Id = 1;
        session.LocalPlayer.IsHost = true;
        var roster = new NebulaPlayerRoster.Roster();
        roster.Connected[7] = new NebulaAPI.Player
        {
            Data = new PlayerData
            {
                PlayerId = 7,
                Username = "ClientBob",
                Mecha = new MechaDataStub { Inventory = remotePkg, SandCount = 999 }
            }
        };
        NebulaModAPI.MultiplayerSession = session;
        NebulaPlayerRoster.Players = roster;
        var nebulaTransport = new NebulaMultiplayerTransport(new BepInEx.Logging.ManualLogSource());
        try
        {
            Multiplayer.RegisterTransport(nebulaTransport);
            True(Multiplayer.TryGetPlayerInventory(7, out var snap), "NebulaAdapter resolves remote player inventory snapshot");
            True(snap.IsConnected, "remote connection is alive");
            Equal("ClientBob", snap.Username, "remote username matches");
            Equal(60, snap.GetItemCount(1101), "remote inventory count matches");
            Equal(140, snap.EstimateFreeSpace(1101), "remote free space estimation matches");
            Equal(999L, snap.SandCount, "remote sand count matches");
        }
        finally
        {
            Multiplayer.UnregisterTransport(nebulaTransport);
            NebulaPlayerRoster.Players = null;
            NebulaModAPI.MultiplayerSession = null!;
        }

        // 3. Host-to-client offline reconnect delivery queue & save persistence
        var transport = new StateChangeTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1 }));

            PlayerInventoryResult queued = default;
            Multiplayer.RequestGivePlayerItem(9, 1101, 30, 12, r => queued = r, reconnectDeliveryKey: "ClientBob");
            Equal(PlayerInventoryResultStatus.QueuedForReconnect, queued.Status, "offline player give queues for reconnect");
            Equal(1, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("ClientBob"), "1 pending delivery queued");

            Multiplayer.RequestTakePlayerItem(0, 1101, 30);
            Multiplayer.DeliverPendingPlayerItems(0, "ClientBob");
            Equal(370, localPkg.GetItemCount(1101), "pending delivery never credits host");
            Equal(1, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("ClientBob"), "unknown player cannot claim remote items locally");

            // Verify save handler roundtrip preserves pending delivery queue
            var handler = DspCore.Saves.GetAll().Single(r => r.ModGuid == "DSPCore.PendingPlayerDeliveries").Handler;
            using var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) handler.Export(bw);
            handler.IntoOtherSave();
            Equal(0, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("ClientBob"), "IntoOtherSave clears pending deliveries");
            ms.Position = 0;
            var previous = ProtoIdLoadContext.Current;
            try
            {
                ProtoIdLoadContext.Current = new ProtoIdRemapTable(
                    new ProtoIdSnapshot([new(ProtoKind.Item, "owner", "delivery", 1101)]),
                    new ProtoIdSnapshot([new(ProtoKind.Item, "owner", "delivery", 1102)]));
                using var br = new BinaryReader(ms);
                handler.Import(br);
            }
            finally { ProtoIdLoadContext.Current = previous; }
            Equal(1, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("ClientBob"), "Import restores pending deliveries");

            // When ClientBob reconnects as player 12, DeliverPendingPlayerItems sends give packet to player 12
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 12 }));
            int callbacks = 0;
            int sends = transport.TargetedSends.Count;
            PlayerInventoryResult refused = default;
            Multiplayer.RequestTakePlayerItem(12, 1101, 2, r => { refused = r; callbacks++; });
            Equal(PlayerInventoryResultStatus.Unavailable, refused.Status, "remote debit is refused");
            Equal(1, callbacks, "one rejection receipt");
            Equal(sends, transport.TargetedSends.Count, "no remote debit request");
            transport.DeliveryUser = "ClientBob";
            Multiplayer.DeliverPendingPlayerItems(12, "ClientBob");
            Equal(0, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("ClientBob"), "pending delivery dispatched on reconnect");
            True(transport.TargetedSends.Any(s => s.PlayerId == 12 && s.Id == "dspcore.mp.inv.give.req"),
                "host dispatched give request packet to reconnected player 12");
            var give = transport.TargetedSends.Last().Payload;
            Equal(1102, BitConverter.ToInt32(give, 8), "pending item uses current stable ID");
            long request = BitConverter.ToInt64(give, 0);
            byte[] Ack(int taken) => Multiplayer.Write(w => { w.Write(request); w.Write((byte)PlayerInventoryResultStatus.Succeeded); w.Write(taken); w.Write(12); w.Write(0); });
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", Ack(30), new(0, false));
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", Ack(31), new(12, false));
            var partial = Multiplayer.Write(w =>
            {
                w.Write(BitConverter.ToInt64(give, 0));
                w.Write((byte)PlayerInventoryResultStatus.Partial);
                w.Write(1); w.Write(0); w.Write(29);
            });
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", partial, new(12, false));
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", partial, new(12, false));
            Multiplayer.DeliverPendingPlayerItems(12, "ClientBob");
            var retry = transport.TargetedSends.Last().Payload;
            Equal(29, BitConverter.ToInt32(retry, 12), "retry only undelivered quantity");
            Equal(12, BitConverter.ToInt32(retry, 16), "retry conserves all uncredited points");
            Multiplayer.RequestGivePlayerItem(9, 1101, int.MaxValue, 0, null, "overflow");
            Multiplayer.RequestGivePlayerItem(9, 1101, 1, 0, null, "overflow");
            Equal(2, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("overflow"), "queue splits overflowing batches");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerInventoryRuntime.ResetForTests();
            GameMain.data = null;
        }
    }

    private static void MultiplayerPragmaticLowCodeSync()
    {
        MultiplayerPragmaticRuntime.ResetForTests();
        MultiplayerPragmaticRuntime.Initialize();

        var transport = new StateChangeTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 2 }));

            int value = 1, sends = 0;
            byte[]? sent = null;
            SnapshotPublisher? publisher = null;
            publisher = new SnapshotPublisher(w => w.Write(value), body =>
            {
                sent = Multiplayer.Write(body);
                if (sends == 3) publisher!.Invalidate();
                return ++sends != 2;
            });
            True(publisher.Publish(), "first snapshot");
            Equal(1, BitConverter.ToInt32(sent!, 0), "raw body unchanged");
            False(publisher.Publish(), "identical snapshot");
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10000; i++) publisher.Publish();
            Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "unchanged snapshot allocation");
            value++;
            False(publisher.Publish(), "rejected change");
            True(publisher.Publish(), "unaccepted change retried");
            publisher.Invalidate();
            True(publisher.Publish(), "forced baseline");
            Equal(4, sends, "only changed or invalidated snapshots sent");
            True(publisher.Publish(), "invalidation during send survives completion");

            int hostScore = 10;
            int clientScore = 0;
            var channel = Multiplayer.RegisterAutoSync(
                "score",
                "mod.pragmatic",
                w => w.Write(hostScore),
                r => clientScore = r.ReadInt32(),
                minIntervalSeconds: 0.05f,
                registerJoinSync: false);

            channel.MarkDirty();
            True(channel.IsDirty, "MarkDirty flags channel on host");
            MultiplayerPragmaticRuntime.Update();
            False(channel.IsDirty, "Update flushes due dirty channel");
            Equal(1, transport.PacketSends.Count, "AutoSync broadcast 1 packet");

            transport.RejectPackets = true;
            False(channel.FlushNow(), "transport rejected broadcast");
            True(channel.IsDirty, "rejected broadcast remains pending");
            transport.RejectPackets = false;
            True(channel.FlushNow(), "retry succeeded");
            False(channel.IsDirty, "successful retry clears pending flag");
            Multiplayer.RegisterModSync("mod.pragmatic", "version");
            var first = Multiplayer.RegisterAutoSync("first", "mod.pragmatic", _ => { }, _ => { }, 60);
            var second = Multiplayer.RegisterAutoSync("second", "mod.pragmatic", _ => { }, _ => { });
            var syncs = Multiplayer.GetAdapterSnapshot().ModSyncs;
            True(syncs.Any(s => s.ModGuid == "mod.pragmatic" && s.Version == "version") &&
                syncs.Any(s => s.ModGuid == first.PacketId) && syncs.Any(s => s.ModGuid == second.PacketId), "independent join callbacks");
            first.FlushNow();
            first.MarkDirty();
            MultiplayerPragmaticRuntime.Update();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) MultiplayerPragmaticRuntime.Update();
            Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before, "throttled sync does not copy channel list");

            var stream = DspCore.Bind("stream.owner", ModKind.Standard).CreateHostRequestStream(20);
            var request = Multiplayer.Write(w => { w.Write(42L); w.Write(1L); w.Write(3); });
            var remote = new MultiplayerPacketContext(2, false);
            int result = 0;
            void Receive(BinaryReader r, ushort player) => result += player + r.ReadInt32();
            False(stream.Dispatch(request, null!, 42, Receive), "missing sender context");
            False(stream.Dispatch(null!, remote, 42, Receive), "null packet rejected before sequence consumption");
            for (int length = 0; length < 16; length++)
                False(stream.Dispatch(request[..length], remote, 42, Receive), "truncated packet header");
            False(stream.Dispatch([.. request, 0], remote, 42, Receive), "oversized packet must not consume its sequence");
            False(stream.Dispatch(request, remote, 43, Receive), "stale room");
            False(stream.Dispatch(request, new(3, false), 42, Receive), "nonmember");
            True(stream.Dispatch(request, remote, 42, Receive), "accepted frame");
            False(stream.Dispatch(request, remote, 42, Receive), "duplicate frame");
            Multiplayer.NotifyPlayerLeft(2);
            True(stream.Dispatch(request, remote, 42, Receive), "rejoined player");
            Equal(10, result, "accepted bodies only");

            // Simulate client receiving AutoSync packet
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            False(first.IsDirty, "role change clears pending state");
            Multiplayer.DispatchPacket(channel.PacketId, transport.PacketSends[0].Payload, remote);
            Equal(0, clientScore, "non-host snapshot ignored");
            True(Multiplayer.DispatchPacket(transport.PacketSends[0].Id, transport.PacketSends[0].Payload,
                new MultiplayerPacketContext(1, SenderIsHost: true, IsLocalEcho: false)), "client dispatched AutoSync packet");
            Equal(10, clientScore, "client received synced host score");

            Multiplayer.NotifySessionChanged(new(true, true, false, 1, [1, 2]));
            AutoSyncFailuresAndReentry(transport);

            // SyncValue<T>
            var wave = Multiplayer.SyncValue("wave", "mod.pragmatic", 1, minIntervalSeconds: 0.05f);
            int beforeWave = transport.PacketSends.Count;
            var observed = new List<int>();
            using var change = wave.OnChanged(v =>
            {
                if (v == 5) wave.Value = 6;
                if (v == 6) wave.FlushNow();
            });
            using var broken = wave.OnChanged(v => { observed.Add(v); throw new InvalidOperationException("listener"); });
            using var observer = wave.OnChanged(v => observed.Add(10 * v));
            wave.Value = 5;
            MultiplayerPragmaticRuntime.FlushDue(System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency);
            Equal(6, wave.Value, "nested update wins");
            SequenceEqual(new[] { 6, 60 }, observed, "listeners skip stale values and survive other handlers throwing");
            Equal(beforeWave + 1, transport.PacketSends.Count, "Changed flush is not requeued by either setter");
            var wavePacket = transport.PacketSends.Last();
            Equal(6, BitConverter.ToInt32(wavePacket.Payload), "nested value broadcast");
            Multiplayer.NotifySessionChanged(new(true, false, true, 2, [1, 2]));
            var wave7 = Multiplayer.Write(w => w.Write(7));
            Multiplayer.DispatchPacket(wavePacket.Id, wave7, remote);
            Multiplayer.DispatchPacket(wavePacket.Id, wave7, new(1, true, true));
            Equal(6, wave.Value, "non-host and local echoes ignored");
            Multiplayer.DispatchPacket(wavePacket.Id, wave7, new(1, true));
            SequenceEqual(new[] { 6, 60, 7, 70 }, observed, "host value reaches all client listeners");

            // Check membership before the typed codec, command handler or associated sync channel runs.
            int hostCommandTotal = 0, decoded = 0, pingActor = 0;
            var addScoreCmd = Multiplayer.RegisterHostCommand<int>(
                "add-score", "mod.pragmatic", (w, delta) => w.Write(delta),
                r => { decoded++; return r.ReadInt32(); },
                (delta, actor) => hostCommandTotal += delta + actor, channel);
            var ping = Multiplayer.RegisterHostCommand("ping", "mod.other", actor => pingActor = actor, channel);

            True(addScoreCmd.Invoke(100), "client invokes HostCommand via relay");
            True(ping.Invoke(), "client invokes parameterless command");
            Equal(2, transport.HostRelays.Count, "one relay per command");
            void RelayBoth(MultiplayerPacketContext context)
            {
                foreach (var relay in transport.HostRelays)
                    True(Multiplayer.DispatchHostRelay(relay.Id, relay.Payload, context), "host found command");
            }

            var host = new MultiplayerSessionState(true, true, false, 1, [1, 2]);
            Multiplayer.NotifySessionChanged(host with { PlayerIds = null! });
            RelayBoth(remote);
            Multiplayer.NotifySessionChanged(host);
            RelayBoth(new(3, false));
            RelayBoth(new(1, false));
            RelayBoth(new(2, true));
            RelayBoth(new(2, false, true));
            Multiplayer.NotifySessionChanged(host with { PlayerIds = [] });
            RelayBoth(new(0, false));
            RelayBoth(new(1, false));
            RelayBoth(new(2, true));
            RelayBoth(new(2, false, true));
            Equal((0, 0, 0, false), (decoded, hostCommandTotal, pingActor, channel.IsDirty), "invalid client has no command side effects");
            RelayBoth(remote);
            Equal((0, 0, 0, false), (decoded, hostCommandTotal, pingActor, channel.IsDirty), "empty roster fails before command decoding");
            stream.Clear();
            int beforeUnverified = result;
            False(stream.Dispatch(request, remote, 42, Receive), "empty roster rejects stream writes");
            Equal(beforeUnverified, result, "unverified stream body was not applied");
            Multiplayer.NotifySessionChanged(host with { PlayerIds = null! });
            False(stream.Dispatch(request, remote, 43, Receive), "unavailable roster rejects stream writes");
            Multiplayer.NotifySessionChanged(host);
            stream.Clear();
            bool replay = true;
            True(stream.Dispatch(request, remote, 42, (_, _) => replay = stream.Dispatch(request, remote, 42, Receive)), "membership restored");
            False(replay, "reentrant replay rejected before invoking the callback");
            hostCommandTotal = pingActor = 0;
            RelayBoth(remote);
            Equal(2, pingActor, "host received parameterless command from member");
            Equal(102, hostCommandTotal, "host command received arg=100 and actor=2");
            True(channel.IsDirty, "HostCommand automatically marked associated AutoSyncChannel dirty");
            Multiplayer.RegisterAutoSync("score", "mod.pragmatic", _ => { }, _ => { });
            False(channel.IsDirty || channel.FlushNow() || channel.SyncToPlayer(2), "old channel cannot send under the replacement ID");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerPragmaticRuntime.ResetForTests();
        }
    }

    private static void AutoSyncFailuresAndReentry(StateChangeTransport transport)
    {
        var host = Multiplayer.Session;
        void RestartHost()
        {
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.NotifySessionChanged(host);
        }

        int reports = DspCore.Errors.Reports.Count, exports = 0;
        bool fail = true;
        var broken = Multiplayer.RegisterAutoSync("broken", "mod.other", w =>
        {
            exports++;
            if (fail) throw new InvalidDataException("snapshot");
            w.Write(1);
        }, _ => { }, 0);
        broken.MarkDirty();
        MultiplayerPragmaticRuntime.Update();
        broken.TryFlushIfDue(long.MaxValue);
        Equal((1, false, reports + 1), (exports, broken.IsDirty, DspCore.Errors.Reports.Count), "failed export is reported once without retry");
        False(broken.SyncToPlayer(2), "targeted export failure isolated");
        fail = false;
        transport.ThrowOnTarget = true;
        False(broken.SyncToPlayer(2), "targeted transport failure isolated");
        Equal(reports + 3, DspCore.Errors.Reports.Count, "each targeted failure reported once");
        transport.ThrowOnTarget = false;
        broken.MarkDirty();
        True(broken.SyncToPlayer(2) && broken.IsDirty, "targeted recovery does not consume pending broadcast");
        True(broken.FlushNow(), "explicit retry after exporter recovers");

        int calls = 0, sent = transport.PacketSends.Count;
        bool nested = false;
        AutoSyncChannel? reentrant = null;
        reentrant = Multiplayer.RegisterAutoSync("nested", "mod.pragmatic", w =>
        {
            w.Write(++calls);
            if (calls != 1) return;
            reentrant!.MarkDirty();
            nested = reentrant.FlushNow();
        }, _ => { });
        True(reentrant.FlushNow(), "outer send accepted");
        Equal((false, 1, true, sent + 1), (nested, calls, reentrant.IsDirty, transport.PacketSends.Count), "nested flush cannot consume a new dirty mark");
        False(reentrant.TryFlushIfDue(long.MaxValue), "deferred mark sent once");
        Equal(2, BitConverter.ToInt32(transport.PacketSends.Last().Payload), "next broadcast contains latest snapshot");

        var switching = Multiplayer.RegisterAutoSync("restart", "mod.pragmatic", _ => RestartHost(), _ => { });
        False(switching.FlushNow() || switching.SyncToPlayer(2), "do not send old snapshot into restarted host session");
        transport.BeforeReject = RestartHost;
        transport.RejectPackets = true;
        False(broken.FlushNow() || broken.IsDirty, "old send rejection cannot requeue in a new host session");
        transport.RejectPackets = false;
        transport.BeforeReject = null;

        Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
        Multiplayer.NotifySessionChanged(host with { LocalPlayerId = 0 });
        broken.MarkDirty();
        Multiplayer.NotifySessionChanged(host);
        Multiplayer.NotifySessionChanged(host with { PlayerIds = [1, 2, 3] });
        True(broken.IsDirty, "assigning initial identity and roster refresh preserve pending work");
        Multiplayer.NotifySessionChanged(host with { LocalPlayerId = 3 });
        bool staleIdentity = broken.IsDirty;
        broken.MarkDirty();
        var replacement = new StateChangeTransport();
        Multiplayer.RegisterTransport(replacement);
        bool staleTransport = broken.IsDirty;
        Multiplayer.RegisterTransport(transport);
        Multiplayer.NotifySessionChanged(host);
        Equal((false, false), (staleIdentity, staleTransport), "changed host identity or transport clears pending work");

        foreach (float interval in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue })
            Reject<ArgumentOutOfRangeException>(() => Multiplayer.RegisterAutoSync("broken", "mod.other", _ => { }, _ => { }, interval));
        Reject<ArgumentOutOfRangeException>(() => Multiplayer.SyncValue("invalid", "mod.other", 0, float.NaN));
        True(broken.FlushNow(), "invalid interval cannot retire the existing channel");
        Reject<ArgumentException>(() => Multiplayer.SyncValue(null!, "a", 0));
        var preserved = Multiplayer.RegisterAutoSync("b.c", "a", w => w.Write(17), _ => { });
        Reject<InvalidOperationException>(() => Multiplayer.RegisterAutoSync("c", "a.b", _ => { }, _ => { }));
        True(preserved.FlushNow(), "owner collision keeps old channel");
        var reserved = Multiplayer.RegisterAutoSync("val.value", "a", w => w.Write(18), _ => { });
        Reject<InvalidOperationException>(() => Multiplayer.SyncValue("value", "a", 0));
        True(reserved.FlushNow(), "sync value cannot retire a regular channel");
        var codec = MultiplayerPragmaticRuntime.ResolveCodec<string>();
        using var text = new System.IO.MemoryStream(Multiplayer.Write(w => { codec.Write(w, null!); codec.Write(w, ""); }));
        using var reader = new BinaryReader(text);
        True(codec.Read(reader) == null && codec.Read(reader) == "", "null is distinct from empty on the wire");
    }

    private static void VeinsPlanetThemesAndTechHooks()
    {
        DspCore.Veins.ResetForTests();
        VeinRuntime.ResetForTests();
        DspCore.PlanetThemes.ResetForTests();
        TechPageRuntime.ResetForTests();

        // 1. Custom Veins contiguous IDs & LDB.veins expansion
        LDB.veins.dataArray = Enumerable.Range(1, 14).Select(id => new VeinProto { ID = id, Name = "V" + id }).ToArray();
        var veins = DspCore.Bind("mod.vein", ModKind.Standard);
        int aluminumId = veins.CreateVein("aluminum", 1101, VeinCategory.Normal, new Color32(140, 155, 170, 255)).Name("Aluminum").Description("Al").Register();
        int sulfurId = veins.CreateVein("sulfur", 1102, VeinCategory.Rare, new Color32(240, 220, 60, 255)).Name("Sulfur").Description("S").Register();
        Equal(15, aluminumId, "first custom vein follows vanilla");
        Equal(16, sulfurId, "next vein auto-assigned contiguous ID 16");
        Equal(17, ProtoIds.GetVeinTypeCount(), "vein type count expanded to 17");

        VeinRuntime.Apply();
        Equal(16, LDB.veins.dataArray.Length, "LDB.veins expanded to 16 entries");
        Equal(1101, LDB.veins.Select(15)!.MiningItem, "vein 15 mining item written");
        Equal((byte)140, VeinRuntime.ShaderColor(15)!.Value.r, "vein ID selects custom shader color");

        // 2. PlanetThemes distribution auto-resizing & rare veins
        var theme1 = new ThemeProto { ID = 1, Name = "Mediterranean", VeinSpot = new int[14], VeinCount = new float[14], VeinOpacity = new float[14] };
        LDB.themes.dataArray = new[] { theme1 };
        veins.ModifyPlanetTheme(1, t =>
        {
            t.SetVeinDistribution(aluminumId, spotCount: 3, veinCount: 1.2f, opacity: 0.9f)
             .SetRareVein(sulfurId, spawnChance: 0.5f, minSpots: 1f, maxSpots: 2f, countMultiplier: 1.5f)
             .SetGasGiantResources(new[] { 1120 }, new[] { 0.8f });
        });
        PlanetThemeRuntime.Apply();
        Equal(16, theme1.VeinSpot.Length, "final projection expands VeinSpot for rare vein ID 16");
        Equal(3, theme1.VeinSpot[14], "vein 15 spot count written at index 14");
        Equal(1, theme1.RareVeins.Length, "rare vein added");
        Equal(sulfurId, theme1.RareVeins[0], "rare vein ID matches");
        Equal(4, theme1.RareSettings.Length, "rare settings 4-tuple created");
        Equal(1.5f, theme1.RareSettings[3], "rare count multiplier written");

        theme1.RemoveRareVein(sulfurId);
        Equal(0, theme1.RareVeins.Length, "RemoveRareVein removes entry");
        Equal(0, theme1.RareSettings.Length, "RemoveRareVein removes 4-tuple");

        // 3. TechTree prerequisite override & node refresh hook
        var customTech = new TechProto { ID = 1990, Name = "CustomTech" };
        GameMain.history = new GameHistoryData();
        bool allowUnlock = false;
        customTech.PrerequisiteWhen(_ => allowUnlock);
        True(TechPageRuntime.TryGetPrerequisiteSuffice(customTech, out var suf1), "prerequisite override resolves");
        False(suf1, "prerequisite returns false when predicate is false");
        allowUnlock = true;
        True(TechPageRuntime.TryGetPrerequisiteSuffice(customTech, out var suf2) && suf2, "prerequisite returns true when predicate flips");

        int refreshHits = 0;
        using var localRefresh = customTech.OnNodeRefresh(_ => refreshHits++);
        using var globalRefresh = veins.OnTechNodeRefresh(_ => refreshHits += 10);
        TechPageRuntime.NotifyNodeRefresh(new UITechNode { techProto = customTech });
        Equal(11, refreshHits, "both per-tech and global OnNodeRefresh callbacks fired");
        localRefresh.Dispose();
        TechPageRuntime.NotifyNodeRefresh(new UITechNode { techProto = customTech });
        Equal(21, refreshHits, "disposing one node callback preserves the global observer");
    }

    private sealed class StateChangeTransport : IMultiplayerSessionTransport, IMultiplayerPlayerStateProvider
    {
        public string? DeliveryUser;
        public bool TryGetPlayerState(ushort playerId, out MultiplayerPlayerState state)
        {
            state = new(playerId, 0, 0, 0, 0, 0, 0, 0, 0, DeliveryUser ?? "");
            return DeliveryUser != null;
        }
        public bool RejectPackets;
        public Action? BeforeReject;
        public bool ThrowOnTarget;
        public readonly List<(string Id, byte[] Payload)> PacketSends = new();
        public readonly List<(string Id, byte[] Payload)> HostRelays = new();
        public readonly List<(ushort PlayerId, string Id, byte[] Payload)> TargetedSends = new();
        public readonly List<(ushort Excluded, string Id, byte[] Payload)> OthersSends = new();

        public MultiplayerSessionState Session => Multiplayer.Session;
        public bool IsHandlingRemoteRequest { get; set; }
        public ushort RemoteRequestAuthor => 0;

        public bool SendPacket(string packetId, byte[] payload, MultiplayerSendTarget target, int targetId)
        {
            if (RejectPackets)
            {
                BeforeReject?.Invoke();
                return false;
            }
            PacketSends.Add((packetId, payload));
            return true;
        }

        public bool SendHostRelay(string packetId, byte[] payload)
        {
            HostRelays.Add((packetId, payload));
            return true;
        }

        public bool RequestPlanetData(string requestId, int planetId) => true;
        public bool SendPacketToPlayer(string packetId, byte[] payload, ushort playerId)
        {
            if (ThrowOnTarget) throw new IOException("targeted send");
            TargetedSends.Add((playerId, packetId, payload));
            return true;
        }

        public bool SendPacketToOthers(string packetId, byte[] payload, ushort excludedPlayerId)
        {
            OthersSends.Add((excludedPlayerId, packetId, payload));
            return true;
        }
    }
}
