using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using BepInEx;
using UnityEngine;

namespace DSPCore.SmokeMod;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class SmokePlugin : BaseUnityPlugin
{
    public const string PluginGuid = "org.dspmodding.dspcore.smoke";
    public const string PluginName = "DSPCore Smoke Mod";
    public const string PluginVersion = "0.1.0";

    private const string PageId = "dspcore.smoke";
    private const string Section = "DSPCore.Smoke";
    private const string PacketId = "packet";
    private const string HostRelayId = "host-relay";
    private const string PlanetDataId = "planet-data";
    private const string SmokeRecipeTypeId = "recipe-type";
    private const string SmokeRecipeStableKey = "smoke-recipe-type-projection-v2";
    private const int IronIngotItemId = 1101;
    private const int CopperIngotItemId = 1104;
    private const int SmokeRecipePreferredId = 11999;
    private static bool contentProjectionEnabled;
    private static AutoNebulaMode autoNebulaMode;
    private static string autoNebulaAddress = "127.0.0.1:8469";
    private static int autoNebulaActionDelaySeconds = 20;

    private ModContext mod = null!;
    private PacketSender packet = null!;
    private MultiplayerMessageSender relay = null!;
    private PlanetDataRequest planetData = null!;
    private static SmokeGlobalState GlobalState = null!;

    private bool openedFromKey;
    private int pendingContentSmokeChecks;
    private float autoNebulaMenuDeadline;
    private int autoNebulaReadyFrames;
    private float autoNebulaSendAt;
    private bool protosFinalized;
    private bool autoNebulaStarted;
    private bool autoNebulaEnteredGame;
    private bool autoNebulaActionsSent;

    private void Awake()
    {
        mod = DspCore.Bind(this);
        GlobalState = new SmokeGlobalState();
        mod.GlobalData.Load(GlobalState.Load);
        RegisterLocalization(mod);
        RegisterOptions(mod);
        RegisterBuildBarSmoke();
        mod.DataFinalFixes(_ => protosFinalized = true);
        if (contentProjectionEnabled)
        {
            RegisterContentSmoke(mod);
        }

        if (autoNebulaMode != AutoNebulaMode.Off)
        {
            var version = Type.GetType("NebulaModel.Config, NebulaModel")?.GetProperty("ModVersion")?.GetValue(null);
            Logger.LogInfo($"DSPCore smoke Nebula {autoNebulaMode} version {version}");
        }
        RegisterMultiplayerSmoke();
        RegisterKeyBinds();
        var hud = mod.AddHudEntry("settings", "DSPCore.Smoke.Page", Options.OpenWindow, o => o.IconPath = "Icons/ItemRecipe/iron-ore");
        Lifecycle.OnDestroyed(hud.Dispose);
        RegisterLifecycleLogs();

        Logger.LogInfo("DSPCore smoke declarations registered.");
    }

    private static void RegisterLocalization(ModContext mod)
    {
        mod.Localization.SetText("DSPCore.Smoke.Page", "zhCN", "DSPCore Smoke 验证");
        mod.Localization.SetText("DSPCore.Smoke.Page", "enUS", "DSPCore Smoke Checks");
        mod.Localization.SetText("DSPCore.Smoke.Enabled", "zhCN", "启用 Smoke 标记");
        mod.Localization.SetText("DSPCore.Smoke.Enabled", "enUS", "Enable smoke marker");
        mod.Localization.SetText("DSPCore.Smoke.Mode", "zhCN", "Smoke 模式");
        mod.Localization.SetText("DSPCore.Smoke.Mode", "enUS", "Smoke mode");
        mod.Localization.SetText("DSPCore.Smoke.Level", "zhCN", "Smoke 等级");
        mod.Localization.SetText("DSPCore.Smoke.Level", "enUS", "Smoke level");
        mod.Localization.SetText("DSPCore.Smoke.ContentProjection", "zhCN", "启用内容投射 Smoke");
        mod.Localization.SetText("DSPCore.Smoke.ContentProjection", "enUS", "Enable content projection smoke");
        mod.Localization.SetText("DSPCore.Smoke.AutoNebulaMode", "zhCN", "自动 Nebula Smoke 模式");
        mod.Localization.SetText("DSPCore.Smoke.AutoNebulaMode", "enUS", "Auto Nebula smoke mode");
        mod.Localization.SetText("DSPCore.Smoke.AutoNebulaAddress", "zhCN", "自动 Nebula 连接地址");
        mod.Localization.SetText("DSPCore.Smoke.AutoNebulaAddress", "enUS", "Auto Nebula join address");
        mod.Localization.SetText("DSPCore.Smoke.AutoNebulaDelay", "zhCN", "自动 Nebula 发送延迟");
        mod.Localization.SetText("DSPCore.Smoke.AutoNebulaDelay", "enUS", "Auto Nebula send delay");
        mod.Localization.SetText("DSPCore.Smoke.OpenGlobalSaves", "zhCN", "打开 DSPCore 全局数据");
        mod.Localization.SetText("DSPCore.Smoke.OpenGlobalSaves", "enUS", "Open DSPCore global data");
        mod.Localization.SetText("DSPCore.Smoke.OpenBuildBar", "zhCN", "打开 DSPCore 建造栏绑定");
        mod.Localization.SetText("DSPCore.Smoke.OpenBuildBar", "enUS", "Open DSPCore build bar bindings");
        mod.Localization.SetText("DSPCore.Smoke.OpenSettings", "zhCN", "打开 DSPCore Smoke 设置");
        mod.Localization.SetText("DSPCore.Smoke.OpenSettings", "enUS", "Open DSPCore smoke settings");
        mod.Localization.SetText("DSPCore.Smoke.ReportError", "zhCN", "生成 DSPCore Smoke 错误报告");
        mod.Localization.SetText("DSPCore.Smoke.ReportError", "enUS", "Create DSPCore smoke error report");
        mod.Localization.SetText("DSPCore.Smoke.SendPacket", "zhCN", "发送 DSPCore Smoke 联机包");
        mod.Localization.SetText("DSPCore.Smoke.SendPacket", "enUS", "Send DSPCore smoke packet");
        mod.Localization.SetText("DSPCore.Smoke.SendHostRelay", "zhCN", "发送 DSPCore Smoke 主机转发");
        mod.Localization.SetText("DSPCore.Smoke.SendHostRelay", "enUS", "Send DSPCore smoke host relay");
        mod.Localization.SetText("DSPCore.Smoke.RequestPlanetData", "zhCN", "请求 DSPCore Smoke 星球数据");
        mod.Localization.SetText("DSPCore.Smoke.RequestPlanetData", "enUS", "Request DSPCore smoke planet data");
    }

    private static void RegisterOptions(ModContext mod)
    {
        var options = mod.OptionsSection(Section, "DSPCore.Smoke.Page", -900, PageId);
        options.BindBool(
            "Enabled",
            true,
            "Smoke bool option; verify checkbox and reset.")
            .DisplayName("DSPCore.Smoke.Enabled").Order(10).CanReset(true).ShowInSettings();
        options.BindEnum(
            "Mode",
            SmokeMode.Basic,
            "Smoke enum option; verify combo box.")
            .DisplayName("DSPCore.Smoke.Mode").Order(20).CanReset(true).ShowInSettings();
        options.BindIntRange(
            "Level",
            3,
            (0, 10),
            "Smoke range option; verify slider and reset.")
            .DisplayName("DSPCore.Smoke.Level").Order(30).CanReset(true).ShowInSettings();
        contentProjectionEnabled = options.BindBool(
            "EnableContentProjection",
            false,
            "Registers a smoke recipe and icon binding; enable only in dedicated smoke profiles.")
            .DisplayName("DSPCore.Smoke.ContentProjection").Order(40).CanReset(true).ShowInSettings();
        autoNebulaMode = options.BindEnum(
            "AutoNebulaMode",
            AutoNebulaMode.Off,
            "Optional smoke automation for Nebula room verification; Off by default.")
            .DisplayName("DSPCore.Smoke.AutoNebulaMode").Order(50).CanReset(true).ShowInSettings();
        autoNebulaAddress = options.BindString(
            "AutoNebulaAddress",
            "127.0.0.1:8469",
            "Address used by AutoNebulaMode=Client.")
            .DisplayName("DSPCore.Smoke.AutoNebulaAddress").Order(60).CanReset(true).ShowInSettings();
        autoNebulaActionDelaySeconds = options.BindIntRange(
            "AutoNebulaActionDelaySeconds",
            20,
            (5, 120),
            "Delay after load before the client sends packet, host relay, and planet data smoke requests.")
            .DisplayName("DSPCore.Smoke.AutoNebulaDelay").Order(70).CanReset(true).ShowInSettings();
    }

    private void RegisterBuildBarSmoke()
    {
        mod.BindBuildBar(new BuildBarSlot(3, 1, 11),
            itemId: IronIngotItemId,
            conflictPolicy: BuildBarConflictPolicy.KeepExisting);
        mod.BindBuildBar(new BuildBarSlot(3, 2, 11),
            itemId: CopperIngotItemId,
            conflictPolicy: BuildBarConflictPolicy.KeepExisting);
    }

    private static void RegisterContentSmoke(ModContext mod)
    {
        // Exercise plugin-defined JSON types in Unity, without creating a window during Awake.
        mod.RegisterPanel("""
            {"format":"dspcore-ui-v1","panels":[{"id":"smoke","nodes":[
              {"id":"$","kind":"window","fields":["rect"],"x":0,"y":0,"w":480,"h":190,
               "left":0,"bottom":1,"right":0,"top":1,"pivotX":0,"pivotY":1}]}]}
            """);
        var iconPath = EnsureSmokeIconFile();
        mod.Resources.MountIconDirectory(Path.GetDirectoryName(iconPath)!, "Assets/DSPCoreSmoke/");
        mod.DataUpdates(data =>
        {
            var iron = data.GetItem(IronIngotItemId) ?? throw new InvalidOperationException("Missing iron ingot");
            iron.IconPath = "Assets/DSPCoreSmoke/smoke-icon";
            var recipe = new RecipeProto
            {
                ID = SmokeRecipePreferredId,
                Name = "DSPCoreSmokeRecipe",
                Type = ERecipeType.Assemble,
                Items = new[] { IronIngotItemId },
                ItemCounts = new[] { 1 },
                Results = new[] { CopperIngotItemId },
                ResultCounts = new[] { 1 },
                TimeSpend = 60,
                GridIndex = TabSlot.Vanilla(1).GridIndex(8, 17),
                IconTag = "smkrcp",
                NonProductive = true
            };
            data.RegisterRecipe(
                new ProtoStableId(SmokeRecipeStableKey, SmokeRecipePreferredId),
                recipe,
                "Declare DSPCore smoke recipe type projection target");
            GlobalState.SmokeRecipeId = recipe.ID;
            mod.RegisterRecipeType(
                SmokeRecipeTypeId,
                "DSPCore Smoke Recipe Type",
                o => { o.RecipeIds = new[] { recipe.ID }; o.AssemblerItemIds = new[] { CopperIngotItemId }; });
        });
    }

    private void RegisterMultiplayerSmoke()
    {
        packet = mod.RegisterPacket(PacketId, payload =>
        {
            GlobalState.PacketReceiveCount++;
            GlobalState.LastMultiplayerUtc = DateTime.UtcNow.ToString("O");
            Logger.LogInfo("DSPCore smoke received packet: " + DecodePayload(payload));
            mod.GlobalData.Save(GlobalState.Save);
        });
        relay = mod.RegisterHostRelay(HostRelayId, payload =>
        {
            GlobalState.HostRelayReceiveCount++;
            GlobalState.LastMultiplayerUtc = DateTime.UtcNow.ToString("O");
            Logger.LogInfo("DSPCore smoke host handled relay: " + DecodePayload(payload));
            mod.GlobalData.Save(GlobalState.Save);
        });
        planetData = mod.RegisterPlanetData(
            PlanetDataId,
            planetId =>
            {
                GlobalState.PlanetDataExportCount++;
                GlobalState.LastMultiplayerUtc = DateTime.UtcNow.ToString("O");
                Logger.LogInfo("DSPCore smoke exported planet data for planet " + planetId);
                mod.GlobalData.Save(GlobalState.Save);
                return EncodePayload("planet=" + planetId + "; exported=" + GlobalState.PlanetDataExportCount);
            },
            (planetId, payload) =>
            {
                GlobalState.PlanetDataImportCount++;
                GlobalState.LastMultiplayerUtc = DateTime.UtcNow.ToString("O");
                Logger.LogInfo("DSPCore smoke imported planet data for planet " + planetId + ": " + DecodePayload(payload));
                mod.GlobalData.Save(GlobalState.Save);
            });
        mod.RegisterClientIntoOtherSave(() =>
        {
            GlobalState.ClientIntoOtherSaveCount++;
            GlobalState.LastMultiplayerUtc = DateTime.UtcNow.ToString("O");
            Logger.LogInfo("DSPCore smoke observed multiplayer client missing-save initializer.");
            mod.GlobalData.Save(GlobalState.Save);
        });
    }

    private void RegisterKeyBinds()
    {
        mod.BindKey(
            id: "open-global-saves",
            displayName: "DSPCore.Smoke.OpenGlobalSaves",
            defaultKey: "Ctrl+F6",
            callback: OpenGlobalSaves,
            configure: o => o.ConflictGroup = 8801);
        mod.BindKey(
            id: "open-buildbar-editor",
            displayName: "DSPCore.Smoke.OpenBuildBar",
            defaultKey: "Ctrl+F7",
            callback: OpenBuildBarEditor,
            configure: o => o.ConflictGroup = 8801);
        mod.BindKey(
            id: "open-smoke-settings",
            displayName: "DSPCore.Smoke.OpenSettings",
            defaultKey: "Ctrl+F8",
            callback: OpenSmokeSettings,
            configure: o => o.ConflictGroup = 8801);
        mod.BindKey(
            id: "report-smoke-error",
            displayName: "DSPCore.Smoke.ReportError",
            defaultKey: "Ctrl+F9",
            callback: ReportSmokeError,
            configure: o => o.ConflictGroup = 8801);
        mod.BindKey(
            id: "send-smoke-packet",
            displayName: "DSPCore.Smoke.SendPacket",
            defaultKey: "Ctrl+F10",
            callback: SendSmokePacket,
            configure: o => o.ConflictGroup = 8802);
        mod.BindKey(
            id: "send-smoke-host-relay",
            displayName: "DSPCore.Smoke.SendHostRelay",
            defaultKey: "Ctrl+F11",
            callback: SendSmokeHostRelay,
            configure: o => o.ConflictGroup = 8802);
        mod.BindKey(
            id: "request-smoke-planet-data",
            displayName: "DSPCore.Smoke.RequestPlanetData",
            defaultKey: "Ctrl+F12",
            callback: RequestSmokePlanetData,
            configure: o => o.ConflictGroup = 8802);
    }

    private void RegisterLifecycleLogs()
    {
        Lifecycle.OnStarted(() => Logger.LogInfo("DSPCore smoke observed Lifecycle.OnStarted."));
        Lifecycle.OnNewGame(() =>
        {
            Logger.LogInfo("DSPCore smoke observed Lifecycle.OnNewGame.");
            ScheduleAutoNebulaClientSends();
        });
        Lifecycle.OnAfterLoad(() =>
        {
            Logger.LogInfo("DSPCore smoke observed Lifecycle.OnAfterLoad.");
            if (contentProjectionEnabled)
            {
                pendingContentSmokeChecks = 600;
                ProbeContentSmoke(forceLog: false);
            }

            ScheduleAutoNebulaClientSends();
        });
        Lifecycle.OnUpdate(() =>
        {
            ProbeContentSmoke(forceLog: false);
            ProbeAutoNebulaSmoke();
        });
        Lifecycle.OnBeforeSave(saveName => Logger.LogInfo("DSPCore smoke observed Lifecycle.OnBeforeSave: " + saveName));
        Lifecycle.OnDestroyed(() =>
        {
            GlobalState.LastDestroyedUtc = DateTime.UtcNow.ToString("O");
            mod.GlobalData.Save(GlobalState.Save);
        });
    }

    private void ScheduleAutoNebulaClientSends()
    {
        if (autoNebulaMode != AutoNebulaMode.Client || !autoNebulaStarted || DSPGame.IsMenuDemo || autoNebulaActionsSent)
        {
            return;
        }

        autoNebulaSendAt = Time.realtimeSinceStartup + autoNebulaActionDelaySeconds;
        Logger.LogInfo("DSPCore smoke scheduled auto Nebula client sends after load. delaySeconds=" + autoNebulaActionDelaySeconds);
    }

    private void OpenGlobalSaves()
    {
        GlobalState.OpenGlobalSavesCount++;
        GlobalState.LastOpenUtc = DateTime.UtcNow.ToString("O");
        mod.GlobalData.Save(GlobalState.Save);
        Logger.LogInfo("DSPCore smoke flushed global saves from key bind. Count=" + GlobalState.OpenGlobalSavesCount);
    }

    private void OpenBuildBarEditor()
    {
        GlobalState.OpenBuildBarEditorCount++;
        GlobalState.LastOpenUtc = DateTime.UtcNow.ToString("O");
        mod.GlobalData.Save(GlobalState.Save);
        Logger.LogInfo("DSPCore smoke build bar binding uses vanilla build bar hotkeys. Count=" + GlobalState.OpenBuildBarEditorCount);
    }

    private void OpenSmokeSettings()
    {
        openedFromKey = true;
        GlobalState.OpenWindowCount++;
        GlobalState.LastOpenUtc = DateTime.UtcNow.ToString("O");
        Options.OpenWindow();
        mod.GlobalData.Save(GlobalState.Save);
        Logger.LogInfo("DSPCore smoke opened settings from key bind. Count=" + GlobalState.OpenWindowCount);
        LogWindowState("settings", "dspcore-option-page");
    }

    private void LogWindowState(string label, string objectName)
    {
        GameObject? found = null;
        foreach (var candidate in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if (candidate.name == objectName)
            {
                found = candidate;
                break;
            }
        }

        Logger.LogInfo(
            "DSPCore smoke window state " + label +
            ": exists=" + (found != null) +
            ", activeSelf=" + (found != null && found.activeSelf) +
            ", activeInHierarchy=" + (found != null && found.activeInHierarchy));
    }

    private void ReportSmokeError()
    {
        GlobalState.ErrorReportCount++;
        GlobalState.LastErrorUtc = DateTime.UtcNow.ToString("O");
        var context = new ErrorDiagnosticContext(
            PlanetId: GameMain.localPlanet?.id,
            EntityId: null,
            Note: "DSPCore smoke error report triggered by key bind. openedFromKey=" + openedFromKey);
        mod.ReportError(
            "SmokeManualReport",
            "Manual DSPCore smoke report.",
            Environment.StackTrace,
            context);
        mod.GlobalData.Save(GlobalState.Save);
        Logger.LogWarning("DSPCore smoke reported a manual diagnostic entry. Count=" + GlobalState.ErrorReportCount);
    }

    private void SendSmokePacket()
    {
        GlobalState.PacketSendCount++;
        GlobalState.LastMultiplayerUtc = DateTime.UtcNow.ToString("O");
        var accepted = packet.Send(EncodePayload("packet-send=" + GlobalState.PacketSendCount));
        mod.GlobalData.Save(GlobalState.Save);
        Logger.LogInfo("DSPCore smoke packet send accepted=" + accepted + ", hasTransport=" + Multiplayer.HasTransport + ", count=" + GlobalState.PacketSendCount);
    }

    private void SendSmokeHostRelay()
    {
        GlobalState.HostRelaySendCount++;
        GlobalState.LastMultiplayerUtc = DateTime.UtcNow.ToString("O");
        var accepted = relay.Send(EncodePayload("host-relay-send=" + GlobalState.HostRelaySendCount));
        mod.GlobalData.Save(GlobalState.Save);
        Logger.LogInfo("DSPCore smoke host relay send accepted=" + accepted + ", hasTransport=" + Multiplayer.HasTransport + ", count=" + GlobalState.HostRelaySendCount);
    }

    private void RequestSmokePlanetData()
    {
        var planetId = GameMain.localPlanet?.id ?? 1;
        GlobalState.PlanetDataRequestCount++;
        GlobalState.LastMultiplayerUtc = DateTime.UtcNow.ToString("O");
        var accepted = planetData.Request(planetId);
        mod.GlobalData.Save(GlobalState.Save);
        Logger.LogInfo("DSPCore smoke planet data request accepted=" + accepted + ", hasTransport=" + Multiplayer.HasTransport + ", planet=" + planetId + ", count=" + GlobalState.PlanetDataRequestCount);
    }

    private void ProbeAutoNebulaSmoke()
    {
        if (autoNebulaMode == AutoNebulaMode.Off)
        {
            return;
        }

        if (!autoNebulaStarted)
        {
            TryStartAutoNebula();
        }

        if (autoNebulaMode == AutoNebulaMode.Client && autoNebulaStarted && !autoNebulaEnteredGame)
        {
            TryEnterAutoNebulaLobby();
        }

        if (autoNebulaMode != AutoNebulaMode.Client || autoNebulaActionsSent || autoNebulaSendAt <= 0 || Time.realtimeSinceStartup < autoNebulaSendAt)
        {
            return;
        }

        SendSmokePacket();
        SendSmokeHostRelay();
        RequestSmokePlanetData();
        autoNebulaActionsSent = true;
        Logger.LogInfo("DSPCore smoke auto Nebula client sends completed.");
    }

    private void TryStartAutoNebula()
    {
        // Dedicated servers never open the multiplayer main menu.
        if (autoNebulaMode == AutoNebulaMode.Host)
        {
            if (protosFinalized && Multiplayer.IsHost)
            {
                StartAutoNebulaHost();
                autoNebulaStarted = true;
            }
            return;
        }

        if (!protosFinalized) return;
        if (autoNebulaMenuDeadline == 0) autoNebulaMenuDeadline = Time.realtimeSinceStartup + 120f;
        if (!IsNebulaMenuReady())
        {
            autoNebulaReadyFrames = 0;
            if (Time.realtimeSinceStartup >= autoNebulaMenuDeadline)
            {
                Logger.LogWarning("DSPCore smoke auto Nebula did not start: main menu was not ready after 120 seconds.");
                autoNebulaMode = AutoNebulaMode.Off;
            }
            return;
        }

        if (autoNebulaReadyFrames < 30)
        {
            autoNebulaReadyFrames++;
            return;
        }

        try
        {
            StartAutoNebulaClient();

            autoNebulaStarted = true;
        }
        catch (Exception ex)
        {
            Logger.LogError("DSPCore smoke auto Nebula start failed: " + ex);
            autoNebulaMode = AutoNebulaMode.Off;
        }
    }

    private static bool IsNebulaMenuReady()
    {
        if (!GameMain.isRunning || GameMain.data?.factories == null || LDB.items?.dataArray == null || LDB.items.dataArray.Length == 0)
        {
            return false;
        }

        var menuType = Type.GetType("NebulaPatcher.Patches.Dynamic.UIMainMenu_Patch, NebulaPatcher");
        var field = menuType?.GetField("mainMenuButtonGroup", BindingFlags.NonPublic | BindingFlags.Static);
        return field?.GetValue(null) != null;
    }

    private void StartAutoNebulaHost()
    {
        Logger.LogInfo("DSPCore smoke auto Nebula host mode is ready. Start the host with Nebula dedicated arguments.");
    }

    private void StartAutoNebulaClient()
    {
        var endpoint = ParseAutoNebulaEndpoint(autoNebulaAddress);
        var clientType = Type.GetType("NebulaNetwork.Client, NebulaNetwork")
            ?? throw new InvalidOperationException("NebulaNetwork.Client type is not available.");
        var multiplayerType = Type.GetType("NebulaWorld.Multiplayer, NebulaWorld")
            ?? throw new InvalidOperationException("NebulaWorld.Multiplayer type is not available.");
        var clientCtor = clientType.GetConstructor(new[] { typeof(IPEndPoint), typeof(string), typeof(string) })
            ?? throw new MissingMethodException("NebulaNetwork.Client..ctor(IPEndPoint, string, string)");
        var joinMethod = multiplayerType.GetMethod(
            "JoinGame",
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types: new[] { clientType.GetInterface("NebulaModel.Networking.IClient") ?? clientType },
            modifiers: null)
            ?? multiplayerType.GetMethod("JoinGame", BindingFlags.Public | BindingFlags.Static)
            ?? throw new MissingMethodException("NebulaWorld.Multiplayer.JoinGame");
        var inMenuProp = multiplayerType.GetProperty("IsInMultiplayerMenu", BindingFlags.Public | BindingFlags.Static);
        inMenuProp?.SetValue(null, true);
        var client = clientCtor.Invoke(new object[] { endpoint, "ws", Environment.GetEnvironmentVariable("DSPCORE_SMOKE_ROOM_PASSWORD") ?? string.Empty });
        Logger.LogInfo("DSPCore smoke auto Nebula client joining " + autoNebulaAddress + ".");
        joinMethod.Invoke(null, new[] { client });
    }

    private void TryEnterAutoNebulaLobby()
    {
        var galaxySelect = UIRoot.instance?.galaxySelect;
        if (galaxySelect == null || !galaxySelect.active)
        {
            return;
        }

        var gameDescField = typeof(UIGalaxySelect).GetField("gameDesc", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (gameDescField?.GetValue(galaxySelect) == null)
        {
            return;
        }

        autoNebulaEnteredGame = true;
        Logger.LogInfo("DSPCore smoke auto Nebula client entering lobby game.");
        var applyMethod = typeof(UIGalaxySelect).GetMethod("ApplySetting", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        applyMethod?.Invoke(galaxySelect, null);
    }

    private static IPEndPoint ParseAutoNebulaEndpoint(string address)
    {
        var host = address;
        var port = 8469;
        var split = address.LastIndexOf(':');
        if (split > 0 && split < address.Length - 1)
        {
            host = address.Substring(0, split);
            if (!int.TryParse(address.Substring(split + 1), out port))
            {
                port = 8469;
            }
        }

        if (!IPAddress.TryParse(host, out var ipAddress))
        {
            ipAddress = Dns.GetHostEntry(host).AddressList[0];
        }

        return new IPEndPoint(ipAddress, port);
    }

    private void ProbeContentSmoke(bool forceLog)
    {
        if (pendingContentSmokeChecks <= 0 && !forceLog)
        {
            return;
        }

        if (LogContentSmokeState(forceLog))
        {
            pendingContentSmokeChecks = 0;
            return;
        }

        if (pendingContentSmokeChecks > 0)
        {
            pendingContentSmokeChecks--;
            if (pendingContentSmokeChecks == 0)
            {
                LogContentSmokeState(forceLog: true);
            }
        }
    }

    private bool LogContentSmokeState(bool forceLog)
    {
        var item = LDB.items.Select(IronIngotItemId);
        var recipe = LDB.recipes.Select(GlobalState.SmokeRecipeId);
        var iconApplied = item?.iconSprite?.texture is { width: 1, height: 1 } icon && icon.GetPixel(0, 0) == Color.red;
        var recipeId = recipe == null ? 0 : recipe.ID;
        var recipeTypeId = string.Empty;
        var recipeMapped = false;
        if (recipeId > 0 && GameEnums.TryGetRecipeTypeForRecipe(recipeId, out var recipeType))
        {
            recipeMapped = true;
            recipeTypeId = recipeType.Id;
        }

        var recipeTypeValue = recipe == null ? 0 : (int)recipe.Type;
        var succeeded = iconApplied &&
            recipeMapped &&
            recipeTypeId == SmokeRecipeTypeId &&
            recipeTypeValue == GameEnums.CustomRecipeTypeValue;
        if (!succeeded && !forceLog)
        {
            return false;
        }

        Logger.LogInfo(
            "DSPCore smoke content state: iconApplied=" + iconApplied +
            ", recipeMapped=" + recipeMapped +
            ", recipeId=" + recipeId +
            ", recipeType=" + recipeTypeId +
            ", recipeTypeValue=" + recipeTypeValue);
        return succeeded;
    }

    private static string EnsureSmokeIconFile()
    {
        var directory = Path.Combine(Paths.ConfigPath, "DSPCore", "SmokeAssets");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "smoke-icon.png");
        if (!File.Exists(path))
        {
            File.WriteAllBytes(path, SmokeIconPng);
        }

        return path;
    }

    private static byte[] EncodePayload(string text)
    {
        return Encoding.UTF8.GetBytes(text + "; utc=" + DateTime.UtcNow.ToString("O"));
    }

    private static string DecodePayload(byte[] payload)
    {
        return payload == null || payload.Length == 0 ? string.Empty : Encoding.UTF8.GetString(payload);
    }

    private static readonly byte[] SmokeIconPng =
    {
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0xF8, 0xCF, 0xC0, 0xF0,
        0x1F, 0x00, 0x05, 0x00, 0x01, 0xFF, 0x89, 0x99,
        0x3D, 0x1D, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45,
        0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82
    };

    private enum SmokeMode
    {
        Basic,
        Extended,
        Stress
    }

    private enum AutoNebulaMode
    {
        Off,
        Host,
        Client
    }

    private sealed class SmokeGlobalState
    {
        public void Load(BinaryReader? reader)
        {
            if (reader == null) return;
            if (reader.ReadInt32() != 1) throw new InvalidDataException("Unsupported smoke data version.");
            var status = reader.ReadBlocks(
                SaveField.Read("open_window_count", r => OpenWindowCount = r.ReadInt32()),
                SaveField.Read("open_global_saves_count", r => OpenGlobalSavesCount = r.ReadInt32()),
                SaveField.Read("open_buildbar_editor_count", r => OpenBuildBarEditorCount = r.ReadInt32()),
                SaveField.Read("error_report_count", r => ErrorReportCount = r.ReadInt32()),
                SaveField.Read("last_open_utc", r => LastOpenUtc = r.ReadString()),
                SaveField.Read("last_error_utc", r => LastErrorUtc = r.ReadString()),
                SaveField.Read("last_destroyed_utc", r => LastDestroyedUtc = r.ReadString()),
                SaveField.Read("packet_send_count", r => PacketSendCount = r.ReadInt32()),
                SaveField.Read("packet_receive_count", r => PacketReceiveCount = r.ReadInt32()),
                SaveField.Read("host_relay_send_count", r => HostRelaySendCount = r.ReadInt32()),
                SaveField.Read("host_relay_receive_count", r => HostRelayReceiveCount = r.ReadInt32()),
                SaveField.Read("planet_data_request_count", r => PlanetDataRequestCount = r.ReadInt32()),
                SaveField.Read("planet_data_export_count", r => PlanetDataExportCount = r.ReadInt32()),
                SaveField.Read("planet_data_import_count", r => PlanetDataImportCount = r.ReadInt32()),
                SaveField.Read("client_into_other_save_count", r => ClientIntoOtherSaveCount = r.ReadInt32()),
                SaveField.Read("last_multiplayer_utc", r => LastMultiplayerUtc = r.ReadString()),
                SaveField.Read("smoke_recipe_id", r => SmokeRecipeId = r.ReadInt32()));
            if (status == SaveRecoveryStatus.Failed) throw new InvalidDataException("Invalid smoke data.");
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(1);
            writer.WriteBlocks(
                ("open_window_count", w => w.Write(OpenWindowCount)),
                ("open_global_saves_count", w => w.Write(OpenGlobalSavesCount)),
                ("open_buildbar_editor_count", w => w.Write(OpenBuildBarEditorCount)),
                ("error_report_count", w => w.Write(ErrorReportCount)),
                ("last_open_utc", w => w.Write(LastOpenUtc)),
                ("last_error_utc", w => w.Write(LastErrorUtc)),
                ("last_destroyed_utc", w => w.Write(LastDestroyedUtc)),
                ("packet_send_count", w => w.Write(PacketSendCount)),
                ("packet_receive_count", w => w.Write(PacketReceiveCount)),
                ("host_relay_send_count", w => w.Write(HostRelaySendCount)),
                ("host_relay_receive_count", w => w.Write(HostRelayReceiveCount)),
                ("planet_data_request_count", w => w.Write(PlanetDataRequestCount)),
                ("planet_data_export_count", w => w.Write(PlanetDataExportCount)),
                ("planet_data_import_count", w => w.Write(PlanetDataImportCount)),
                ("client_into_other_save_count", w => w.Write(ClientIntoOtherSaveCount)),
                ("last_multiplayer_utc", w => w.Write(LastMultiplayerUtc)),
                ("smoke_recipe_id", w => w.Write(SmokeRecipeId)));
        }

        public int OpenWindowCount { get; set; }

        public int OpenGlobalSavesCount { get; set; }

        public int OpenBuildBarEditorCount { get; set; }

        public int ErrorReportCount { get; set; }

        public string LastOpenUtc { get; set; } = string.Empty;

        public string LastErrorUtc { get; set; } = string.Empty;

        public string LastDestroyedUtc { get; set; } = string.Empty;

        public int PacketSendCount { get; set; }

        public int PacketReceiveCount { get; set; }

        public int HostRelaySendCount { get; set; }

        public int HostRelayReceiveCount { get; set; }

        public int PlanetDataRequestCount { get; set; }

        public int PlanetDataExportCount { get; set; }

        public int PlanetDataImportCount { get; set; }

        public int ClientIntoOtherSaveCount { get; set; }

        public string LastMultiplayerUtc { get; set; } = string.Empty;

        public int SmokeRecipeId { get; set; }
    }
}
