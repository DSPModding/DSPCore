using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal interface IOptionalSaveHandler : ICoreSaveHandler
{
    bool HasData { get; }
}

// World systems initialize only after mod save handlers have reset their previous state.
internal interface INewGameSystemHandler : ICoreSaveHandler
{
    void InitializeNewGame(GameData game);
}

internal static class SaveRuntime
{
    private const int SaveFileVersion = 1;
    private const string SaveExt = ".dspcore";
    private const string LegacySaveExt = ".moddsv";
    internal const int MaxModGuidBytes = 1024;
    private static readonly Encoding Utf8 = new UTF8Encoding();
    private static FileStream? currentLoadStream;
    private sealed class LoadAttempt(string slot)
    {
        internal readonly string Slot = slot;
    }

    private static LoadAttempt? activeLoad;
    private static readonly Dictionary<string, SaveEntry> SaveEntries = new(StringComparer.Ordinal);
    private static long headerEnd;
    private static readonly Dictionary<string, byte[]> PendingLegacyBlocks = new(StringComparer.Ordinal);

    public static void OnNewGame(GameData game)
    {
        CloseLoadStream();
        foreach (var registration in OrderedRegistrations().OrderBy(item => item.Handler is INewGameSystemHandler))
        {
            if (Multiplayer.IsClient && MultiplayerRuntime.ShouldSkipIntoOtherSaveOnClient(registration.ModGuid))
            {
                continue;
            }

            SafeIntoOtherSave(registration, game);
        }

        NewGameRuntime.OnNewGame(game);
        Lifecycle.RaiseNewGame();
        if (Multiplayer.IsClient)
        {
            // Apply the host's deferred snapshot after local new-game defaults.
            MultiplayerRuntime.FlushPendingJoinStates();
        }
        else
        {
            MultiplayerRuntime.ClearJoinStates();
        }

        RefreshSimulationModifiers();
    }

    internal static bool OnSave(string saveName, string? stagedGame = null)
    {
        try
        {
            var registrations = OrderedRegistrations().Where(r => r.Handler is not IOptionalSaveHandler optional || optional.HasData).ToArray();
            string game = GameSave.SavePath(saveName);
            string side = GetSavePath(saveName);
            string? previous = stagedGame == null ? null : stagedGame + ".previous";
            if (registrations.Length == 0)
            {
                if (previous == null) File.Delete(side);
                else if (File.Exists(side)) File.Move(side, previous);
            }
            else WriteAtomically(side, stream => WriteSidecar(stream, registrations), previous);

            if (stagedGame != null)
            {
                try
                {
                    if (File.Exists(game)) File.Replace(stagedGame, game, null);
                    else File.Move(stagedGame, game);
                }
                catch
                {
                    // The vanilla slot did not change. Restore its sidecar, including the absent case.
                    if (File.Exists(previous))
                    {
                        if (File.Exists(side)) File.Replace(previous, side, null);
                        else File.Move(previous, side);
                    }
                    else if (registrations.Length != 0) File.Delete(side);
                    throw;
                }
                DeleteTemporary(previous!);
            }
            return true;
        }
        catch (Exception ex)
        {
            ReportFileError($"save {saveName}", ex);
            NotifyFailure(saveName, ex, loading: false);
            return false;
        }
    }

    private static void NotifyFailure(string slot, Exception error, bool loading)
    {
        try
        {
            if (UIRoot.instance == null) return;
            string action = Localization.isZHCN
                ? (loading ? "已阻止读档" : "存档未完整保存")
                : (loading ? "Load blocked" : "Save incomplete");
            UIRealtimeTip.Popup($"{action} ({slot}) — {error.Message}", true, 0);
        }
        catch (Exception tipError) { DspCore.Logger?.LogWarning(tipError.Message); }
    }

    internal static void DeleteTemporary(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) { ReportFileError("temporary save cleanup", ex); }
    }

    internal static void WriteAtomically(string path, Action<FileStream> write, string? previous = null)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(true);
            }

            if (File.Exists(path)) File.Replace(temporary, path, previous);
            else File.Move(temporary, path);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static void WriteSidecar(FileStream stream, SaveRegistration[] registrations)
    {
        using var writer = new BinaryWriter(stream, Utf8, true);
        writer.Write('D');
        writer.Write('S');
        writer.Write('P');
        writer.Write('C');
        writer.Write(SaveFileVersion);
        writer.Write(registrations.Length);

        var headerPositions = new long[registrations.Length];
        for (var i = 0; i < registrations.Length; i++)
        {
            writer.Write(registrations[i].ModGuid);
            headerPositions[i] = stream.Position;
            writer.Write(0L);
            writer.Write(0L);
        }

        using var buffer = new MemoryStream(4096);
        for (var i = 0; i < registrations.Length; i++)
        {
            var registration = registrations[i];
            try
            {
                buffer.SetLength(0);
                buffer.Position = 0;
                using var blockWriter = new BinaryWriter(buffer, Utf8, true);
                registration.Handler.Export(blockWriter);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(registration.ModGuid, ex);
                DspCore.Logger?.LogError($"{registration.ModGuid} save export failed: {ex}");
                throw new InvalidDataException($"Save export failed for {registration.ModGuid}.", ex);
            }

            var begin = stream.Position;
            stream.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
            var end = stream.Position;
            stream.Position = headerPositions[i];
            writer.Write(begin);
            writer.Write(end);
            stream.Position = end;
        }
    }

    // A lifecycle block contains records from many mods. Discard only the failed record.
    internal static byte[]? CaptureLifecycleRecord(string id, Action<BinaryWriter> export)
    {
        try
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream)) export(writer);
            return stream.ToArray();
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(id, ex);
            DspCore.Logger?.LogError($"{id} save export failed: {ex}");
            return null;
        }
    }

    private static void ReportFileError(string operation, Exception ex)
    {
        DspCore.Errors.ReportException("DSPCore.SaveRuntime", ex);
        DspCore.Logger?.LogError($"DSPCore sidecar {operation} failed: {ex}");
    }

    // Vanilla calls SaveCurrentGame before rotating. Move both files together and leave no temporary slot for a second rotation.
    internal static bool RotateAutoSave(bool saved)
    {
        if (!saved) return false;
        string[] slots = { GameSave.AutoSaveTmp, GameSave.AutoSave0, GameSave.AutoSave1, GameSave.AutoSave2, GameSave.AutoSave3 };
        var moved = new Stack<(string From, string To)>();
        var discard = new List<string>();
        void Move(string from, string to)
        {
            File.Move(from, to);
            moved.Push((from, to));
        }
        void Retire(string path)
        {
            if (!File.Exists(path)) return;
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            Move(path, temp);
            discard.Add(temp);
        }
        try
        {
            if (!File.Exists(GameSave.SavePath(slots[0]))) throw new FileNotFoundException("Missing temporary autosave.");
            Retire(GameSave.SavePath(slots[4]));
            Retire(GetSavePath(slots[4]));
            for (int i = 3; i >= 0; i--)
            {
                string game = GameSave.SavePath(slots[i]);
                string side = GetSavePath(slots[i]);
                if (!File.Exists(game))
                {
                    Retire(side);
                    continue;
                }
                Move(game, GameSave.SavePath(slots[i + 1]));
                if (File.Exists(side)) Move(side, GetSavePath(slots[i + 1]));
            }
            foreach (string temp in discard) DeleteTemporary(temp);
            return true;
        }
        catch (Exception ex)
        {
            foreach (var item in moved)
            {
                try { File.Move(item.To, item.From); }
                catch (Exception error) { ReportFileError($"rollback {item.To} to {item.From}", error); }
            }
            ReportFileError("autosave rotation", ex);
            NotifyFailure(GameSave.AutoSave0, ex, loading: false);
            return false;
        }
    }

    public static bool OnPreLoad(string saveName) => OnPreLoad(saveName, out _);

    internal static bool OnPreLoad(string saveName, out object? attempt)
    {
        attempt = null;
        // A nested load cannot share the outer world's stream or remap context.
        if (activeLoad != null) return false;
        CloseLoadStream();
        try
        {
            try { currentLoadStream = File.OpenRead(GetSavePath(saveName)); }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            if (currentLoadStream != null) LoadHeader(currentLoadStream);
            var saved = ProtoIdSaveRuntime.ReadFooter(GameSave.SavePath(saveName));
            ProtoIdSaveRuntime.Validate(saved ?? ReadIdentityBlock());
            ProtoIdRemapPlanner.Start();
            attempt = activeLoad = new LoadAttempt(saveName);
            Lifecycle.RaiseBeforeLoad(saveName);
            if (activeLoad != attempt) return false;
            try { PrepareLegacyBlocks(saveName); }
            catch (Exception ex) when (SaveImportRejectedException.Find(ex) == null) { ReportFileError($"legacy preload {saveName}", ex); }
            if (activeLoad != attempt) return false;
            var finalMap = ProtoIdRemapPlanner.Finish(ProtoIdSaveRuntime.Pending);
            if (!ReferenceEquals(finalMap, ProtoIdSaveRuntime.Pending)) ProtoIdSaveRuntime.ValidateMap(finalMap);
            CallImports(CoreLoadOrder.Preload);
            return activeLoad == attempt;
        }
        catch (Exception ex)
        {
            if (activeLoad == attempt) CloseLoadStream();
            var rejection = SaveImportRejectedException.Find(ex);
            ReportFileError($"preload {saveName}", ex);
            NotifyFailure(saveName, rejection ?? ex, loading: true);
            string message = $"已阻止载入存档 {saveName}。{rejection?.Message ?? ex.Message}";
            DspCore.Logger?.LogError(message);
            DspCore.Diagnostics.Error("DSPCore", rejection == null ? "proto.stableId.loadBlocked" : "save.importRejected", message, saveName);
            return false;
        }
    }

    private static ProtoIdSnapshot? ReadIdentityBlock()
    {
        if (currentLoadStream == null || !SaveEntries.TryGetValue(ProtoIdSaveRuntime.BlockId, out var entry)) return null;
        if (entry.Begin < headerEnd || entry.End <= entry.Begin || entry.End > currentLoadStream.Length ||
            entry.End - entry.Begin > ProtoIdSnapshot.MaxBytes + sizeof(int)) throw new InvalidDataException("Invalid stable ID sidecar range.");
        currentLoadStream.Position = entry.Begin;
        var data = new byte[entry.End - entry.Begin];
        ReadExact(currentLoadStream, data, 0, data.Length);
        using var reader = new BinaryReader(new MemoryStream(data, false));
        return ProtoIdSaveRuntime.ReadSidecar(reader);
    }

    public static void OnPostLoad()
    {
        bool result = true;
        FinishLoad(activeLoad, ref result, null);
    }

    internal static void FinishLoad(object? attempt, ref bool result, Exception? exception)
    {
        if (attempt == null || activeLoad != attempt) return;
        bool success = result && exception == null;
        try
        {
            if (!success) return;
            CallImports(CoreLoadOrder.Postload);
            if (activeLoad != attempt) return;
            ProtoIdLoadContext.Notify();
            if (activeLoad != attempt) return;
            Lifecycle.RaiseAfterLoad();
            RefreshSimulationModifiers();
        }
        catch (Exception ex)
        {
            success = false;
            if (SaveImportRejectedException.Find(ex) is { } rejection)
            {
                result = false;
                NotifyFailure(((LoadAttempt)attempt).Slot, rejection, loading: true);
                DspCore.Diagnostics.Error("DSPCore", "save.importRejected", $"已阻止载入存档。{rejection.Message}");
            }
            else ReportFileError("postload", ex);
        }
        finally
        {
            if (activeLoad == attempt) CloseLoadStream(success);
        }
    }

    private static void RefreshSimulationModifiers()
    {
        Stacks.Refresh();
        Proliferators.Refresh();
    }

    public static void OnDeleteSave(string saveName)
    {
        try
        {
            File.Delete(GetSavePath(saveName));
            Lifecycle.RaiseSaveDeleted(saveName);
        }
        catch (Exception ex)
        {
            ReportFileError($"delete {saveName}", ex);
        }
    }

    private static IEnumerable<SaveRegistration> OrderedRegistrations()
    {
        return DspCore.Saves.GetAll().OrderBy(item => item.LoadOrder).ThenBy(item => item.ModGuid, StringComparer.Ordinal);
    }

    private static string GetSavePath(string saveName)
    {
        return Path.ChangeExtension(GameSave.SavePath(saveName), SaveExt);
    }

    private static string GetLegacySavePath(string saveName)
    {
        return Path.ChangeExtension(GameSave.SavePath(saveName), LegacySaveExt);
    }

    private static void LoadHeader(FileStream stream)
    {
        using var reader = new BinaryReader(stream, Utf8, true);
        if (reader.ReadChar() != 'D' || reader.ReadChar() != 'S' || reader.ReadChar() != 'P' || reader.ReadChar() != 'C')
        {
            throw new InvalidDataException("DSPCore sidecar save header is invalid.");
        }

        var version = reader.ReadInt32();
        if (version > SaveFileVersion)
        {
            DspCore.Logger?.LogWarning($"DSPCore sidecar save version {version} is newer than runtime version {SaveFileVersion}.");
        }

        var count = reader.ReadInt32();
        if (count < 0 || count > (stream.Length - stream.Position) / 17)
        {
            throw new InvalidDataException("Invalid sidecar directory size.");
        }

        for (var i = 0; i < count; i++)
        {
            var modGuid = LegacyModSaveReader.ReadBoundedString(reader, stream, stream.Length, MaxModGuidBytes);
            var begin = reader.ReadInt64();
            var end = reader.ReadInt64();
            SaveEntries.Add(modGuid, new SaveEntry(begin, end));
        }

        headerEnd = stream.Position;
        long last = headerEnd;
        foreach (var entry in SaveEntries.Values.OrderBy(e => e.Begin).ThenBy(e => e.End))
        {
            if (entry.Begin == 0 && entry.End == 0) continue; // Older writers used this for a missing block.
            if (entry.Begin < last || entry.End < entry.Begin || entry.End > stream.Length || entry.End - entry.Begin > int.MaxValue)
                throw new InvalidDataException($"Invalid sidecar range {entry.Begin}..{entry.End}.");
            last = entry.End;
        }
    }

    private static void CallImports(CoreLoadOrder loadOrder)
    {
        var attempt = activeLoad;
        foreach (var registration in OrderedRegistrations().Where(item => item.LoadOrder == loadOrder))
        {
            if (activeLoad != attempt) return;
            try
            {
                if (currentLoadStream == null || !SaveEntries.TryGetValue(registration.ModGuid, out var entry))
                {
                    // 原生 .dspcore 没有该模块时，才允许旧 DSPModSave 侧车兜底。
                    if (!TryImportLegacy(registration) && activeLoad == attempt) SafeIntoOtherSave(registration);
                    continue;
                }

                // 原生导出失败时保留目录占位，阻止更早的旧档覆盖本次状态。
                if (entry.Begin == 0 && entry.End == 0)
                {
                    if (registration.Handler is DelegateSaveHandler)
                        throw new InvalidDataException($"Incomplete save block for {registration.ModGuid}.");
                    SafeIntoOtherSave(registration);
                    continue;
                }

                if (entry.Begin < headerEnd || entry.End < entry.Begin || entry.End > currentLoadStream.Length
                    || entry.End - entry.Begin > int.MaxValue)
                {
                    throw new InvalidDataException($"Invalid sidecar range {entry.Begin}..{entry.End} for {registration.ModGuid}.");
                }

                currentLoadStream.Position = entry.Begin;
                var data = new byte[entry.End - entry.Begin];
                ReadExact(currentLoadStream, data, 0, data.Length);
                using var stream = new MemoryStream(data, false);
                using var reader = new BinaryReader(stream, Utf8);
                registration.Handler.Import(reader);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(registration.ModGuid, ex);
                DspCore.Logger?.LogError($"{registration.ModGuid} save import failed: {ex}");
                if (registration.Handler is DelegateSaveHandler)
                    throw SaveImportRejectedException.Find(ex) ?? new SaveImportRejectedException($"Failed to load {registration.ModGuid}.", ex);
                if (activeLoad == attempt) SafeIntoOtherSave(registration);
                if (SaveImportRejectedException.Find(ex) != null) throw;
            }
        }
    }

    private static void SafeIntoOtherSave(SaveRegistration registration, GameData? newGame = null)
    {
        try
        {
            if (newGame != null && registration.Handler is INewGameSystemHandler systems) systems.InitializeNewGame(newGame);
            else registration.Handler.IntoOtherSave();
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(registration.ModGuid, ex);
            DspCore.Logger?.LogError($"{registration.ModGuid} IntoOtherSave failed: {ex}");
        }
    }

    private static void ReadExact(Stream stream, byte[] buffer, int offset, int count)
    {
        var remaining = count;
        var cursor = offset;
        while (remaining > 0)
        {
            var read = stream.Read(buffer, cursor, remaining);
            if (read <= 0)
            {
                throw new EndOfStreamException($"Unexpected end of DSPCore sidecar save stream ({count - remaining}/{count} bytes read).");
            }

            cursor += read;
            remaining -= read;
        }
    }

    internal static void CloseLoadStream() => CloseLoadStream(false);

    private static void CloseLoadStream(bool success)
    {
        var notify = activeLoad != null;
        activeLoad = null;
        ProtoIdLoadContext.Clear();
        ProtoIdSaveRuntime.Pending = null;
        ProtoIdSaveRuntime.Overrides = null;
        var stream = currentLoadStream;
        currentLoadStream = null;
        SaveEntries.Clear();
        headerEnd = 0;
        PendingLegacyBlocks.Clear();
        try { stream?.Dispose(); }
        finally { if (notify) Lifecycle.RaiseLoadFinished(success); }
    }

    private static void PrepareLegacyBlocks(string saveName)
    {
        var missing = OrderedRegistrations().Where(item => item.LegacyDspModSaveImport != null
            && !SaveEntries.ContainsKey(item.ModGuid)).ToArray();
        if (missing.Length == 0) return;
        using var legacy = LegacyModSaveReader.TryOpen(GetLegacySavePath(saveName));
        if (legacy == null) return;

        var attempt = activeLoad;
        foreach (var registration in missing)
        {
            var options = registration.LegacyDspModSaveImport!;
            var key = string.IsNullOrWhiteSpace(options.FileKey) ? registration.ModGuid : options.FileKey!;
            if (!legacy.TryReadBlock(key, options.MaxBlockBytes, out var data)) continue;
            try
            {
                if (options.BeforeGameImport != null)
                {
                    using var stream = new MemoryStream(data, false);
                    using var reader = new BinaryReader(stream, Utf8);
                    ProtoIdRemapPlanner.Inspect(registration.ModGuid, options.BeforeGameImport, reader);
                }
                if (activeLoad != attempt) return;
                PendingLegacyBlocks[registration.ModGuid] = data;
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(registration.ModGuid, ex);
                DspCore.Logger?.LogError($"{registration.ModGuid} legacy save inspection failed: {ex}");
                if (SaveImportRejectedException.Find(ex) != null) throw;
                if (activeLoad != attempt) return;
            }
        }
    }

    private static bool TryImportLegacy(SaveRegistration registration)
    {
        var options = registration.LegacyDspModSaveImport;
        if (options == null || !PendingLegacyBlocks.TryGetValue(registration.ModGuid, out var data)) return false;
        PendingLegacyBlocks.Remove(registration.ModGuid);
        using var stream = new MemoryStream(data, false);
        using var reader = new BinaryReader(stream, Utf8);
        options.Import(reader);
        DspCore.Logger?.LogInfo($"{registration.ModGuid} imported its missing save block from the legacy DSPModSave file.");
        return true;
    }

    private readonly struct SaveEntry
    {
        public SaveEntry(long begin, long end)
        {
            Begin = begin;
            End = end;
        }

        public long Begin { get; }

        public long End { get; }
    }
}

internal static class SaveRuntimePatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameData), nameof(GameData.NewGame))]
    internal static bool AllowNewGame() => DSPGame.IsMenuDemo || ConflictAlertRuntime.CheckEntry();

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameData), nameof(GameData.NewGame))]
    internal static void GameDataNewGame(GameData __instance, bool __result)
    {
        if (__result) SaveRuntime.OnNewGame(__instance);
    }

    // StartGame clears IsMenuDemo before Unity delivers the old GameMain.OnDestroy.
    private static WeakReference<GameData>? endingDemo;

    [HarmonyPrefix]
    [HarmonyPatch(typeof(DSPGame), nameof(DSPGame.EndGame))]
    internal static void BeforeEndGame()
    {
        if (DSPGame.IsMenuDemo && GameMain.data is { } demo) endingDemo = new WeakReference<GameData>(demo);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameData), nameof(GameData.Destroy))]
    internal static void GameDataDestroy(GameData __instance)
    {
        if (!ReferenceEquals(__instance, GameMain.data)) return;
        bool wasDemo = endingDemo != null && endingDemo.TryGetTarget(out var demo) && ReferenceEquals(demo, __instance);
        if (wasDemo) endingDemo = null;
        bool preserveJoin = wasDemo || DSPGame.IsMenuDemo;
        MegaStructureSync.Teardown(preserveJoin);
        MultiplayerRuntime.ClearPlanetLoads();
        if (!preserveJoin) MultiplayerRuntime.ClearJoinStates();
        SaveRuntime.CloseLoadStream();
        EntityLifecycleRuntime.ClearAllState();
        PlanetLifecycleRuntime.ClearAllState();
        GalaxyLifecycleRuntime.ClearAllState();
        RecipeTypeRuntime.ClearCurrentAssembler();
    }

    [ThreadStatic] private static string? stagedGame;

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.SaveCurrentGame))]
    internal static void BeforeSaveCurrentGame(string saveName, out string? __state)
    {
        __state = stagedGame;
        stagedGame = null;
        if (GameMain.data != null) Lifecycle.RaiseBeforeSave(saveName);
    }

    // Keep the real save name visible to other patches. Redirect only the vanilla output stream.
    internal static FileStream OpenSave(string path, FileMode mode, FileAccess access, FileShare share)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var stream = new FileStream(temporary, FileMode.CreateNew, access, share);
        stagedGame = temporary;
        return stream;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.SaveCurrentGame))]
    internal static void SaveCurrentGame(ref bool __result, string saveName)
    {
        if (__result && stagedGame != null) __result = SaveRuntime.OnSave(saveName, stagedGame);
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.SaveCurrentGame))]
    internal static void EndSave(string? __state)
    {
        string? temporary = stagedGame;
        stagedGame = __state;
        if (temporary != null) SaveRuntime.DeleteTemporary(temporary);
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.AutoSave))]
    internal static IEnumerable<CodeInstruction> AutoSave(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var save = AccessTools.Method(typeof(GameSave), nameof(GameSave.SaveCurrentGame));
        var call = code.Single(i => i.opcode == OpCodes.Call && Equals(i.operand, save));
        code.Insert(code.IndexOf(call) + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SaveRuntime), nameof(SaveRuntime.RotateAutoSave))));
        return code;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.LoadCurrentGame))]
    internal static bool PreLoadCurrentGame(string saveName, ref bool __result, out object? __state)
    {
        __state = null;
        if ((DSPGame.IsMenuDemo || ConflictAlertRuntime.CheckEntry()) && SaveRuntime.OnPreLoad(saveName, out __state)) return true;
        __result = false;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.ReadHeaderAndDescAndProperty))]
    internal static void SuspendForHeader(out ProtoIdRemapTable? __state)
    {
        __state = ProtoIdLoadContext.Current;
        ProtoIdLoadContext.Current = null;
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.ReadHeaderAndDescAndProperty))]
    internal static void RestoreAfterHeader(ProtoIdRemapTable? __state) => ProtoIdLoadContext.Current = __state;

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.SaveCurrentGame))]
    internal static IEnumerable<CodeInstruction> WriteProtoIds(IEnumerable<CodeInstruction> instructions)
    {
        var code = ProtoIdSaveRuntime.InsertFooter(instructions).ToList();
        var ctor = typeof(FileStream).GetConstructor(new[] { typeof(string), typeof(FileMode), typeof(FileAccess), typeof(FileShare) });
        var open = code.Single(i => i.opcode == OpCodes.Newobj && Equals(i.operand, ctor));
        open.opcode = OpCodes.Call;
        open.operand = AccessTools.Method(typeof(SaveRuntimePatches), nameof(OpenSave));
        return code;
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.LoadCurrentGame))]
    internal static void FinalizeLoadCurrentGame(object? __state, ref bool __result, Exception? __exception)
    {
        SaveRuntime.FinishLoad(__state, ref __result, __exception);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIGameSaveEntry), "DeleteSaveFile")]
    internal static void PreDeleteSaveFile(UIGameSaveEntry __instance, out string __state)
    {
        // The original refreshes the list and may reuse this entry before the postfix runs.
        __state = __instance.saveName;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGameSaveEntry), "DeleteSaveFile")]
    internal static void PostDeleteSaveFile(string __state)
    {
        SaveRuntime.OnDeleteSave(__state);
    }
}

#pragma warning restore CS0618
