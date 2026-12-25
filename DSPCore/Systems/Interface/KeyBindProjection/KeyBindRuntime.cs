using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

internal static class KeyBindRuntime
{
    private const int VanillaKeyLimit = 256;
    private const int OverrideKeyCapacity = 512;
    private const int ShiftModifier = 1;
    private const int ControlModifier = 2;
    private const int AltModifier = 4;
    private const string SaveDirectoryName = "DSPCore";
    private const string SaveFileName = "keybinds.dat";
    private static readonly System.Reflection.FieldInfo? KeyEntriesField = AccessTools.Field(typeof(UIOptionWindow), "keyEntries");
    private static readonly Dictionary<string, BuiltinKey> RegisteredKeys = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, CachedKeyEntry> EntriesById = new(StringComparer.Ordinal);
    private static readonly Dictionary<(string Owner, string Id), CachedKeyEntry> ScopedEntries = new();
    private static readonly Dictionary<string, KeyBindDescriptor> RegisteredDescriptors = new(StringComparer.Ordinal);
    // External bindings share the options and input arrays but keep their own persistence and label keys.
    private static readonly Dictionary<string, BuiltinKey> ExternalKeys = new(StringComparer.Ordinal);
    private static int labelRevision = -1;
    private static readonly HashSet<string> InvalidKeyWarnings = new(StringComparer.Ordinal);
    private static CachedKeyEntry[] callbackEntries = Array.Empty<CachedKeyEntry>();
    private static int syncedVanillaVersion = -1;
    private static int cachedEntriesVersion = -1;
    private static bool vanillaKeysExpanded;
    private static bool runtimeArraysReady;
    private static bool customKeysLoaded;
    private static bool customKeysReadFailed;
    private static int keyCaptureFrame = -1;
    private static readonly Dictionary<string, (int Id, CombineKey Key)> PendingKeys = new(StringComparer.Ordinal);

    internal static bool TryAdopt(KeyBindDescriptor descriptor, BuiltinKey key)
    {
        if (key.id < VanillaKeyLimit || key.id > KeyBindCapacity.Current || string.IsNullOrWhiteSpace(key.name) ||
            key.name != descriptor.Id || key.name != key.name.Trim() || DSPGame.key?.builtinKeys is not { } keys) return false;
        var id = DescriptorKey(descriptor);
        bool existing = ExternalKeys.TryGetValue(id, out var previous);
        if (existing ? !previous.Equals(key) : DspCore.KeyBinds.GetSnapshot().Any(d => DescriptorKey(d) == id))
            return false;
        bool present = false;
        foreach (var row in keys)
        {
            if (row.id != key.id && row.name != key.name) continue;
            if (present || !row.Equals(key)) return false;
            present = true;
        }
        KeyBindCapacity.Current = Math.Max(KeyBindCapacity.Current, key.id + 1);
        EnsureRuntimeArraysCore();
        if (!present)
        {
            Array.Resize(ref keys, keys.Length + 1);
            keys[keys.Length - 1] = key;
            DSPGame.key.builtinKeys = keys;
        }
        if (!existing)
        {
            ExternalKeys.Add(id, key);
            DspCore.KeyBinds.Register(descriptor);
        }
        return true;
    }

    public static void Update()
    {
        var currentVersion = DspCore.KeyBinds.Version;
        if (!vanillaKeysExpanded || syncedVanillaVersion != currentVersion || !runtimeArraysReady || !customKeysLoaded)
        {
            EnsureRegisteredToVanilla();
            EnsureRuntimeArrays();
        }

        if (cachedEntriesVersion != currentVersion)
        {
            RebuildCachedEntries(currentVersion);
        }

        if (RegisteredKeys.Count != 0 && labelRevision != DspCore.Resources.LocalizationRevision)
        {
            RefreshLabels();
        }

        // 主菜单、演示和过场不是玩法输入；选项窗口的按键注册与数组扩容仍需继续。
        // The main menu, demos and cutscenes are not gameplay input; key registration and array growth for the option window still continue.
        if (!IsGameplayInputAllowed())
        {
            return;
        }

        var entries = callbackEntries;
        for (var i = 0; i < entries.Length; i++)
        {
            ref readonly var entry = ref entries[i];
            if (!TryResolveCachedKey(in entry, out var key))
            {
                continue;
            }

            if (!IsTriggered(in key, entry.Action))
            {
                continue;
            }

            // An earlier callback may have started text input or a key capture in this frame.
            if (!IsGameplayInputAllowed()) return;

            try
            {
                entry.Callback!();
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(entry.OwnerModGuid, ex);
                DspCore.Logger?.LogError($"Key binding {entry.Id} from {entry.OwnerModGuid} failed: {ex}");
            }
        }
    }

    public static void EnsureRegisteredToVanilla()
    {
        var currentVersion = DspCore.KeyBinds.Version;
        if (vanillaKeysExpanded && syncedVanillaVersion == currentVersion)
        {
            return;
        }

        if (DSPGame.key?.builtinKeys == null)
        {
            return;
        }

        var descriptors = DspCore.KeyBinds.GetSnapshot();
        var keys = DSPGame.key.builtinKeys.ToList();
        var externalMaxId = LegacyCoexistenceRuntime.GetMaxExternalKeyBindId();
        var maxExistingId = Math.Max(
            externalMaxId,
            keys.Select(item => item.id).DefaultIfEmpty(VanillaKeyLimit - 1).Max());
        var nextId = Math.Max(VanillaKeyLimit, maxExistingId + 1);
        for (var i = 0; i < descriptors.Length; i++)
        {
            var descriptor = descriptors[i];
            var descriptorKey = DescriptorKey(descriptor);
            if (ExternalKeys.ContainsKey(descriptorKey)) continue;
            if (!descriptor.CanOverride)
            {
                RegisteredDescriptors.Remove(descriptorKey);
                continue;
            }

            var keyName = BuildKeyName(descriptor);
            if (RegisteredDescriptors.TryGetValue(descriptorKey, out var previous) && ReferenceEquals(previous, descriptor))
            {
                continue;
            }

            if (!TryParseCombineKey(descriptor.DefaultKey, descriptor.Action, out var defaultKey))
            {
                RegisteredDescriptors.Remove(descriptorKey);
                RegisteredKeys.Remove(descriptorKey);
                WarnInvalidKeyOnce(descriptor, descriptor.DefaultKey);
                continue;
            }

            var existingIndex = keys.FindIndex(item => string.Equals(item.name, keyName, StringComparison.Ordinal));
            var builtInKey = new BuiltinKey(
                keyName,
                existingIndex >= 0 ? keys[existingIndex].id : nextId++,
                defaultKey.keyCode,
                defaultKey.modifier,
                defaultKey.action,
                defaultKey.noneKey,
                true,
                descriptor.ConflictGroup);
            if (existingIndex < 0) keys.Add(builtInKey);
            else keys[existingIndex] = builtInKey;
            RegisteredKeys[descriptorKey] = builtInKey;
            RegisteredDescriptors[descriptorKey] = descriptor;
        }

        if (nextId > maxExistingId + 1) LegacyCoexistenceRuntime.ReserveKeyIdsThrough(nextId - 1);
        KeyBindCapacity.Current = Math.Max(OverrideKeyCapacity, nextId);
        DSPGame.key.builtinKeys = keys.ToArray();
        vanillaKeysExpanded = true;
        syncedVanillaVersion = currentVersion;
        RebuildCachedEntries(currentVersion);
        runtimeArraysReady = false;
        EnsureRuntimeArraysCore();
        if (RegisteredKeys.Count != 0) RefreshLabels();
    }

    private static void RefreshLabels()
    {
        labelRevision = DspCore.Resources.LocalizationRevision;
        LocalizationRuntime.ReapplyAllLoadedLanguages();
    }

    public static void EnsureRuntimeArrays()
    {
        EnsureRegisteredToVanilla();
        EnsureRuntimeArraysCore();
    }

    private static void EnsureRuntimeArraysCore()
    {
        if (runtimeArraysReady &&
            customKeysLoaded &&
            VFInput.override_keys != null && VFInput.override_keys.Length >= KeyBindCapacity.Current &&
            DSPGame.globalOption.overrideKeys != null && DSPGame.globalOption.overrideKeys.Length >= KeyBindCapacity.Current &&
            DSPGame.globalOption.overrideKeysChanged != null && DSPGame.globalOption.overrideKeysChanged.Length >= KeyBindCapacity.Current)
        {
            return;
        }

        VFInput.override_keys = EnsureCapacity(VFInput.override_keys);
        DSPGame.globalOption.overrideKeys = EnsureCapacity(DSPGame.globalOption.overrideKeys);
        DSPGame.globalOption.overrideKeysChanged = EnsureCapacity(DSPGame.globalOption.overrideKeysChanged);
        runtimeArraysReady = true;

        LoadCustomKeysOnce();
        RestoreRegisteredKeys();
    }

    public static void SaveCustomKeys()
    {
        EnsureRuntimeArrays();
        if (customKeysReadFailed || DSPGame.globalOption.overrideKeys == null) return;
        try
        {
            var directory = Path.Combine(Paths.ConfigPath, SaveDirectoryName);
            Directory.CreateDirectory(directory);
            SaveRuntime.WriteAtomically(Path.Combine(directory, SaveFileName), WriteCustomKeys);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException("DSPCore.KeyBinds", ex);
            DspCore.Logger?.LogError($"Failed to save DSPCore key binds: {ex}");
        }
    }

    private static void WriteCustomKeys(FileStream stream)
    {
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(1);
        var keys = RegisteredKeys.Values.OrderBy(item => item.id).ToArray();
        writer.Write(keys.Length + PendingKeys.Count);
        foreach (var pending in PendingKeys)
        {
            writer.Write(pending.Key);
            writer.Write(pending.Value.Id);
            WriteCombineKey(writer, pending.Value.Key);
        }
        foreach (var key in keys)
        {
            writer.Write(key.name);
            writer.Write(key.id);
            WriteCombineKey(writer, DSPGame.globalOption.overrideKeys[key.id]);
        }
    }

    public static void EnsureOptionWindowKeyEntries(UIOptionWindow window)
    {
        EnsureRegisteredToVanilla();
        EnsureRuntimeArrays();
        if (!window || DSPGame.key?.builtinKeys == null || window.entryPrefab == null || KeyEntriesField == null)
        {
            return;
        }

        var builtinKeys = DSPGame.key.builtinKeys;
        var existingEntries = KeyEntriesField.GetValue(window) as UIKeyEntry[] ?? Array.Empty<UIKeyEntry>();
        if (existingEntries.Length >= builtinKeys.Length)
        {
            ResizeKeyScrollContent(window, existingEntries.Length);
            return;
        }

        var expandedEntries = new UIKeyEntry[builtinKeys.Length];
        Array.Copy(existingEntries, expandedEntries, existingEntries.Length);
        for (var i = existingEntries.Length; i < builtinKeys.Length; i++)
        {
            expandedEntries[i] = window.CreateKeyEntry(i, builtinKeys[i]);
        }

        KeyEntriesField.SetValue(window, expandedEntries);
        ResizeKeyScrollContent(window, expandedEntries.Length);
    }

    internal static bool TryNormalizeKeyText(string keyText, out string normalized)
    {
        if (!TryParseCombineKey(keyText, CoreKeyAction.Press, out var key))
        {
            normalized = string.Empty;
            return false;
        }

        normalized = key.ToTokenString(0);
        return true;
    }

    internal static CombineKey GetCurrentKey(string owner, string id)
    {
        var version = DspCore.KeyBinds.Version;
        if (syncedVanillaVersion != version) EnsureRegisteredToVanilla();
        if (cachedEntriesVersion != version) RebuildCachedEntries(version);
        return ScopedEntries.TryGetValue((owner, id), out var entry) && TryResolveCachedKey(in entry, out var key)
            ? key : default;
    }

    internal static bool Poll(string owner, string id, CoreKeyAction action)
    {
        if (!IsGameplayInputAllowed()) return false;
        var key = GetCurrentKey(owner, id);
        return IsTriggered(in key, action);
    }

    internal static bool AreBothHeld(string owner, string firstId, string secondId)
    {
        if (!IsGameplayInputAllowed()) return false;
        var first = GetCurrentKey(owner, firstId);
        var second = GetCurrentKey(owner, secondId);
        if (first.keyCode == second.keyCode && first.modifier == second.modifier) return false;
        // Match the combined gesture without weakening either individual binding.
        int allowed = first.modifier | second.modifier | ModifierBit((KeyCode)first.keyCode) | ModifierBit((KeyCode)second.keyCode);
        if ((first.modifierExact || second.modifierExact) && (CurrentModifiers() & ~allowed) != 0) return false;
        first.modifierExact = second.modifierExact = false;
        return IsTriggered(in first, CoreKeyAction.Hold) && IsTriggered(in second, CoreKeyAction.Hold);
    }

    internal static bool IsHeld(string id, KeyCode fallback)
    {
        if (!IsGameplayInputAllowed())
        {
            return false;
        }

        var currentVersion = DspCore.KeyBinds.Version;
        if (cachedEntriesVersion != currentVersion)
        {
            RebuildCachedEntries(currentVersion);
        }

        if (EntriesById.TryGetValue(id, out var entry) && TryResolveCachedKey(in entry, out var key))
        {
            return IsTriggered(in key, CoreKeyAction.Hold);
        }

        return Input.GetKey(fallback);
    }

    internal static void ResetForTests()
    {
        RegisteredKeys.Clear();
        ExternalKeys.Clear();
        EntriesById.Clear();
        ScopedEntries.Clear();
        RegisteredDescriptors.Clear();
        labelRevision = -1;
        InvalidKeyWarnings.Clear();
        PendingKeys.Clear();
        callbackEntries = Array.Empty<CachedKeyEntry>();
        syncedVanillaVersion = -1;
        cachedEntriesVersion = -1;
        vanillaKeysExpanded = false;
        runtimeArraysReady = false;
        customKeysLoaded = false;
        customKeysReadFailed = false;
        keyCaptureFrame = -1;
        KeyBindCapacity.Current = OverrideKeyCapacity;
    }

    // Vanilla can consume the new shortcut and switch its toggle off before gameplay Update runs.
    internal static void MarkKeyCapture() => keyCaptureFrame = Time.frameCount;

    internal static bool IsGameplayInputAllowed()
    {
        if (UiInputField.HasInputFocus() || DSPGame.IsMenuDemo || DSPGame.IsCombatCutscene || DSPGame.LoadDemoIndex != 0)
        {
            return false;
        }

        if (!GameMain.isRunning || GameMain.data == null || keyCaptureFrame == Time.frameCount) return false;
        var window = UIRoot.instance?.optionWindow;
        if (window != null && window.active && KeyEntriesField?.GetValue(window) is UIKeyEntry[] rows)
        {
            foreach (var row in rows)
                if (row?.setTheKeyToggle != null && row.setTheKeyToggle.isOn)
                {
                    MarkKeyCapture();
                    return false;
                }
        }
        return true;
    }

    private static bool IsTriggered(in CombineKey key, CoreKeyAction action)
    {
        if (key.keyCode == 0 && key.modifier == 0)
        {
            return false;
        }

        if (key.keyCode >= 1000)
        {
            return action switch
            {
                CoreKeyAction.Press => key.GetKeyDown(),
                CoreKeyAction.Hold => key.GetKey(),
                CoreKeyAction.Release => key.GetKeyUp(),
                _ => false
            };
        }

        var keyCode = (KeyCode)key.keyCode;
        var ownBit = ModifierBit(keyCode);
        var requiredModifiers = key.modifier | ownBit;
        var currentModifiers = CurrentModifiers();

        switch (action)
        {
            case CoreKeyAction.Press:
                if (key.keyCode == 0)
                {
                    var downModifiers = CurrentModifiersDown();
                    if (key.modifierExact)
                    {
                        return currentModifiers == key.modifier && (downModifiers & key.modifier) != 0;
                    }

                    return (currentModifiers & key.modifier) == key.modifier && (downModifiers & key.modifier) != 0;
                }

                if (!ModifierMatches(key.modifierExact, currentModifiers, requiredModifiers, key.modifier))
                {
                    return false;
                }

                return Input.GetKeyDown(keyCode);
            case CoreKeyAction.Hold:
                if (key.keyCode == 0)
                {
                    return key.modifierExact
                        ? currentModifiers == key.modifier
                        : (currentModifiers & key.modifier) == key.modifier;
                }

                if (!ModifierMatches(key.modifierExact, currentModifiers, requiredModifiers, key.modifier))
                {
                    return false;
                }

                return Input.GetKey(keyCode);
            case CoreKeyAction.Release:
                return IsReleaseTriggered(in key, keyCode, currentModifiers, ownBit);
            default:
                return false;
        }
    }

    private static bool IsReleaseTriggered(in CombineKey key, KeyCode keyCode, int currentModifiers, int ownBit)
    {
        // 精确匹配时额外修饰键必须为 0；主键本身是修饰键时允许其自身位。
        // Exact matching rejects extra modifiers; a primary modifier key is allowed its own bit.
        if (key.modifierExact && ((currentModifiers | ReleasedModifiers()) & ~(key.modifier | ownBit)) != 0)
        {
            return false;
        }

        var parts = 0;
        var released = 0;
        var held = 0;
        CountModifierPart(ShiftModifier, key.modifier, ref parts, ref released, ref held);
        CountModifierPart(ControlModifier, key.modifier, ref parts, ref released, ref held);
        CountModifierPart(AltModifier, key.modifier, ref parts, ref released, ref held);
        if (keyCode != KeyCode.None)
        {
            parts++;
            if (Input.GetKeyUp(keyCode)) released++;
            if (Input.GetKey(keyCode)) held++;
        }

        return released > 0 && held + released == parts;
    }

    private static void CountModifierPart(int modifier, int declaredModifiers, ref int parts, ref int released, ref int held)
    {
        if ((declaredModifiers & modifier) == 0)
        {
            return;
        }

        parts++;
        if (IsModifierHeld(modifier)) held++;
        else if (IsModifierReleased(modifier)) released++;
    }

    private static int ReleasedModifiers() =>
        (IsModifierReleased(ShiftModifier) ? ShiftModifier : 0) |
        (IsModifierReleased(ControlModifier) ? ControlModifier : 0) |
        (IsModifierReleased(AltModifier) ? AltModifier : 0);

    private static bool ModifierMatches(bool exact, int currentModifiers, int requiredModifiers, int declaredModifiers)
    {
        return exact
            ? currentModifiers == requiredModifiers
            : (currentModifiers & declaredModifiers) == declaredModifiers;
    }

    private static int CurrentModifiers()
    {
        var modifiers = 0;
        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) modifiers |= ShiftModifier;
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) modifiers |= ControlModifier;
        if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) modifiers |= AltModifier;
        return modifiers;
    }

    private static int CurrentModifiersDown()
    {
        var modifiers = 0;
        if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)) modifiers |= ShiftModifier;
        if (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl)) modifiers |= ControlModifier;
        if (Input.GetKeyDown(KeyCode.LeftAlt) || Input.GetKeyDown(KeyCode.RightAlt)) modifiers |= AltModifier;
        return modifiers;
    }

    private static int ModifierBit(KeyCode keyCode)
    {
        return keyCode switch
        {
            KeyCode.LeftShift or KeyCode.RightShift => ShiftModifier,
            KeyCode.LeftControl or KeyCode.RightControl => ControlModifier,
            KeyCode.LeftAlt or KeyCode.RightAlt => AltModifier,
            _ => 0
        };
    }

    private static bool IsModifierHeld(int modifier)
    {
        return modifier switch
        {
            ShiftModifier => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
            ControlModifier => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl),
            AltModifier => Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt),
            _ => false
        };
    }

    private static bool IsModifierReleased(int modifier)
    {
        return modifier switch
        {
            ShiftModifier => Input.GetKeyUp(KeyCode.LeftShift) || Input.GetKeyUp(KeyCode.RightShift),
            ControlModifier => Input.GetKeyUp(KeyCode.LeftControl) || Input.GetKeyUp(KeyCode.RightControl),
            AltModifier => Input.GetKeyUp(KeyCode.LeftAlt) || Input.GetKeyUp(KeyCode.RightAlt),
            _ => false
        };
    }

    private static void RebuildCachedEntries(int version)
    {
        EntriesById.Clear();
        ScopedEntries.Clear();
        var descriptors = DspCore.KeyBinds.GetSnapshot();
        var callbacks = new List<CachedKeyEntry>();

        for (var i = 0; i < descriptors.Length; i++)
        {
            var descriptor = descriptors[i];
            var builtinId = -1;
            var hasDefault = false;
            CombineKey defaultKey = default;
            var descriptorKey = DescriptorKey(descriptor);
            if (ExternalKeys.TryGetValue(descriptorKey, out var builtInKey) ||
                (descriptor.CanOverride && RegisteredKeys.TryGetValue(descriptorKey, out builtInKey)))
            {
                builtinId = builtInKey.id;
                defaultKey = builtInKey.key;
                hasDefault = true;
            }
            else if (TryParseCombineKey(descriptor.DefaultKey, descriptor.Action, out var parsed))
            {
                defaultKey = parsed;
                hasDefault = true;
            }

            var entry = new CachedKeyEntry(
                descriptor.Id,
                descriptor.OwnerModGuid,
                descriptor.Action,
                descriptor.Callback,
                builtinId,
                defaultKey,
                hasDefault);

            ScopedEntries[(descriptor.OwnerModGuid, descriptor.Id)] = entry;
            if (descriptor.OwnerModGuid == DSPCorePlugin.PluginGuid || !EntriesById.ContainsKey(descriptor.Id))
            {
                EntriesById[descriptor.Id] = entry;
            }

            if (descriptor.Callback != null && hasDefault)
            {
                callbacks.Add(entry);
            }
        }

        callbackEntries = callbacks.Count == 0 ? Array.Empty<CachedKeyEntry>() : callbacks.ToArray();
        cachedEntriesVersion = version;
    }

    private static bool TryResolveCachedKey(in CachedKeyEntry entry, out CombineKey key)
    {
        if (entry.BuiltinKeyId >= 0)
        {
            var overrides = VFInput.override_keys ?? DSPGame.globalOption.overrideKeys;
            if (overrides != null && entry.BuiltinKeyId < overrides.Length && !overrides[entry.BuiltinKeyId].IsNull())
            {
                key = overrides[entry.BuiltinKeyId];
                return true;
            }

            key = entry.DefaultKey;
            return true;
        }

        if (entry.HasDefaultKey)
        {
            key = entry.DefaultKey;
            return true;
        }

        key = default;
        return false;
    }

    private readonly struct CachedKeyEntry
    {
        public CachedKeyEntry(
            string id,
            string ownerModGuid,
            CoreKeyAction action,
            Action? callback,
            int builtinKeyId,
            CombineKey defaultKey,
            bool hasDefaultKey)
        {
            Id = id;
            OwnerModGuid = ownerModGuid;
            Action = action;
            Callback = callback;
            BuiltinKeyId = builtinKeyId;
            DefaultKey = defaultKey;
            HasDefaultKey = hasDefaultKey;
        }

        public string Id { get; }
        public string OwnerModGuid { get; }
        public CoreKeyAction Action { get; }
        public Action? Callback { get; }
        public int BuiltinKeyId { get; }
        public CombineKey DefaultKey { get; }
        public bool HasDefaultKey { get; }
    }

    private static void ResizeKeyScrollContent(UIOptionWindow window, int keyEntryCount)
    {
        if (window.keyScrollContentRect == null)
        {
            return;
        }

        window.keyScrollContentRect.sizeDelta = new Vector2(window.keyScrollContentRect.sizeDelta.x, 36 * keyEntryCount + 8);
    }

    private static void LoadCustomKeysOnce()
    {
        if (customKeysLoaded || DSPGame.globalOption.overrideKeys == null)
        {
            return;
        }

        customKeysLoaded = true;
        try
        {
            var path = Path.Combine(Paths.ConfigPath, SaveDirectoryName, SaveFileName);
            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != 1) throw new InvalidDataException("Unsupported key bind save version.");

            var count = reader.ReadInt32();
            // Each record has at least a one-byte name length, a 4-byte ID and an 11-byte CombineKey.
            if (count < 0 || count > (stream.Length - stream.Position) / 16)
                throw new InvalidDataException("Invalid key bind count.");
            for (var i = 0; i < count; i++)
            {
                var keyName = reader.ReadString();
                var savedId = reader.ReadInt32();
                var key = ReadCombineKey(reader);
                if (string.IsNullOrWhiteSpace(keyName) || PendingKeys.ContainsKey(keyName))
                    throw new InvalidDataException("Invalid or duplicate key bind name.");
                PendingKeys.Add(keyName, (savedId, key));
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Unexpected trailing key bind data.");
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
        catch (Exception ex)
        {
            PendingKeys.Clear();
            customKeysReadFailed = true;
            DspCore.Errors.ReportException("DSPCore.KeyBinds", ex);
            DspCore.Logger?.LogWarning($"Failed to load DSPCore key binds: {ex.Message}");
        }
    }

    // Plugins register one at a time, often after the first GameOption.Apply.
    private static void RestoreRegisteredKeys()
    {
        if (PendingKeys.Count == 0) return;
        foreach (var entry in RegisteredKeys.Values)
        {
            if (!PendingKeys.TryGetValue(entry.name, out var saved)) continue;
            DSPGame.globalOption.overrideKeys[entry.id] = saved.Key;
            VFInput.override_keys[entry.id] = saved.Key;
            PendingKeys.Remove(entry.name);
        }
    }

    internal static IEnumerable<(string Target, string Source)> GetLabelAliases()
    {
        foreach (var descriptor in DspCore.KeyBinds.GetSnapshot())
        {
            if (descriptor.CanOverride && !ExternalKeys.ContainsKey(DescriptorKey(descriptor)) && !string.IsNullOrWhiteSpace(descriptor.DisplayName))
                yield return ("KEY" + BuildKeyName(descriptor), descriptor.DisplayName);
        }
    }

    private static string BuildKeyName(KeyBindDescriptor descriptor)
    {
        return "DSPCore." + descriptor.OwnerModGuid + "." + descriptor.Id;
    }

    private static string DescriptorKey(KeyBindDescriptor descriptor)
    {
        return descriptor.OwnerModGuid + "\u001f" + descriptor.Id;
    }

    internal static bool TryParseCombineKey(string keyText, CoreKeyAction action, out CombineKey key)
    {
        key = default;
        if (string.IsNullOrWhiteSpace(keyText)) return false;
        var primary = KeyCode.None;
        byte modifiers = 0;
        foreach (var part in keyText.Split('+'))
        {
            var token = part.Trim();
            if (token.Length == 0) return false;
            if (token.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || token.Equals("Control", StringComparison.OrdinalIgnoreCase))
                modifiers |= ControlModifier;
            else if (token.Equals("Alt", StringComparison.OrdinalIgnoreCase)) modifiers |= AltModifier;
            else if (token.Equals("Shift", StringComparison.OrdinalIgnoreCase)) modifiers |= ShiftModifier;
            else
            {
                if (primary != KeyCode.None) return false;
                if (token.Length == 1 && token[0] is >= '0' and <= '9') token = "Alpha" + token;
                if (!char.IsLetter(token[0]) || token.IndexOf(',') >= 0 ||
                    !Enum.TryParse(token, true, out primary) || primary == KeyCode.None || !Enum.IsDefined(typeof(KeyCode), primary))
                    return false;
            }
        }

        key = new CombineKey((int)primary, modifiers, ToCombineAction(action), false) { modifierExact = true };
        return true;
    }

    private static ECombineKeyAction ToCombineAction(CoreKeyAction action)
    {
        return action == CoreKeyAction.Hold ? ECombineKeyAction.LongPress : ECombineKeyAction.OnceClick;
    }

    private static T[] EnsureCapacity<T>(T[]? keys)
    {
        if (keys == null) return new T[KeyBindCapacity.Current];
        if (keys.Length < KeyBindCapacity.Current) Array.Resize(ref keys, KeyBindCapacity.Current);
        return keys;
    }

    private static void ValidateSavedKey(int keyCode, byte modifier, ECombineKeyAction action)
    {
        if (keyCode == 0 && modifier == 0) return; // Vanilla reset and explicitly unbound slots.
        if (modifier > 7 || keyCode < 0 || (keyCode < 1000 && !Enum.IsDefined(typeof(KeyCode), keyCode)) ||
            !Enum.IsDefined(typeof(ECombineKeyAction), action))
            throw new InvalidDataException("Invalid saved key combination.");
    }

    private static void WriteCombineKey(BinaryWriter writer, CombineKey key)
    {
        ValidateSavedKey(key.keyCode, key.modifier, key.action);
        writer.Write(key.keyCode);
        writer.Write(key.modifier);
        writer.Write(key.modifierExact);
        writer.Write((int)key.action);
        writer.Write(key.noneKey);
    }

    private static CombineKey ReadCombineKey(BinaryReader reader)
    {
        var keyCode = reader.ReadInt32();
        var modifier = reader.ReadByte();
        var modifierExact = reader.ReadBoolean();
        var action = (ECombineKeyAction)reader.ReadInt32();
        var noneKey = reader.ReadBoolean();
        ValidateSavedKey(keyCode, modifier, action);
        var key = new CombineKey(keyCode, modifier, action, noneKey)
        {
            modifierExact = modifierExact
        };
        return key;
    }

    private static void WarnInvalidKeyOnce(KeyBindDescriptor descriptor, string keyText)
    {
        var warningKey = DescriptorKey(descriptor) + "\u001f" + keyText;
        if (!InvalidKeyWarnings.Add(warningKey))
        {
            return;
        }

        DspCore.Logger?.LogWarning($"Key binding {descriptor.Id} from {descriptor.OwnerModGuid} has invalid key text '{keyText}'.");
    }
}

[HarmonyAfter(LegacyPluginGuids.CommonApi)]
internal static class KeyBindRuntimePatches
{
    [HarmonyPrefix, HarmonyPatch(typeof(UIKeyEntry), "Update")]
    internal static void BeforeKeyEntryUpdate(UIKeyEntry __instance)
    {
        if (__instance.setTheKeyToggle != null && __instance.setTheKeyToggle.isOn) KeyBindRuntime.MarkKeyCapture();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIOptionWindow), "_OnOpen")]
    private static void BeforeOptionWindowOpen(UIOptionWindow __instance)
    {
        KeyBindRuntime.EnsureOptionWindowKeyEntries(__instance);
    }

    [HarmonyPrefix]
    [HarmonyAfter(LegacyPluginGuids.CommonApi)]
    [HarmonyPatch(typeof(GameOption), nameof(GameOption.ImportXML))]
    private static void OnImportXml()
    {
        KeyBindRuntime.EnsureRuntimeArrays();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameOption), nameof(GameOption.Apply))]
    private static void OnApply()
    {
        KeyBindRuntime.EnsureRuntimeArrays();
        KeyBindRuntime.SaveCustomKeys();
    }

    [HarmonyTranspiler]
    [HarmonyAfter(LegacyPluginGuids.CommonApi)]
    [HarmonyPatch(typeof(GameOption), nameof(GameOption.InitKeys))]
    private static IEnumerable<CodeInstruction> PatchInitKeys(IEnumerable<CodeInstruction> instructions)
    {
        return ReplaceKeyArrayCapacity(instructions, window: false);
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GameOption), nameof(GameOption.SetDefaultKeys))]
    private static IEnumerable<CodeInstruction> PatchSetDefaultKeys(IEnumerable<CodeInstruction> instructions) => ClearKeyArrays(instructions);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GameOption), nameof(GameOption.FreeKeys))]
    private static IEnumerable<CodeInstruction> PatchFreeKeys(IEnumerable<CodeInstruction> instructions) => ClearKeyArrays(instructions);

    private static IEnumerable<CodeInstruction> ClearKeyArrays(IEnumerable<CodeInstruction> instructions)
    {
        // 按键晚注册时，已存在的临时设置副本仍可能保留较短的数组。
        var clear = AccessTools.Method(typeof(Array), nameof(Array.Clear), new[] { typeof(Array), typeof(int), typeof(int) });
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(clear))
                instruction.operand = AccessTools.Method(typeof(KeyBindRuntimePatches), nameof(ClearKeys));
            yield return instruction;
        }
    }

    private static void ClearKeys(Array keys, int start, int length) => Array.Clear(keys, 0, keys.Length);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GameOption), nameof(GameOption.Apply))]
    private static IEnumerable<CodeInstruction> PatchApply(IEnumerable<CodeInstruction> instructions)
    {
        return KeyBindCapacity.ReplaceFirstI4(instructions, 256);
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GameOption), nameof(GameOption.ImportXML))]
    private static IEnumerable<CodeInstruction> PatchImportXml(IEnumerable<CodeInstruction> instructions)
    {
        return KeyBindCapacity.ReplaceFirstI4(instructions, 256);
    }

    [HarmonyTranspiler]
    [HarmonyAfter(LegacyPluginGuids.CommonApi)]
    [HarmonyPatch(typeof(UIOptionWindow), "_OnOpen")]
    private static IEnumerable<CodeInstruction> PatchOptionWindowOpen(IEnumerable<CodeInstruction> instructions)
    {
        return ReplaceKeyArrayCapacity(instructions, window: true);
    }

    // InitKeys writes this.overrideKeys. _OnOpen writes tempOption.overrideKeys through its address.
    internal static IEnumerable<CodeInstruction> ReplaceKeyArrayCapacity(IEnumerable<CodeInstruction> instructions, bool window)
    {
        var code = instructions.ToList();
        var overrides = AccessTools.Field(typeof(GameOption), nameof(GameOption.overrideKeys));
        int local = window ? 4 : 3;
        for (int i = 0; i + local + 2 < code.Count; i++)
        {
            var size = code[i];
            if ((!size.LoadsConstant(256) && !size.LoadsConstant(512)) || code[i + 1].opcode != OpCodes.Stloc_0 ||
                code[i + 2].opcode != OpCodes.Ldarg_0 || (window && code[i + 3].opcode != OpCodes.Ldflda) ||
                code[i + local].opcode != OpCodes.Ldloc_0 || code[i + local + 1].opcode != OpCodes.Newarr ||
                !Equals(code[i + local + 1].operand, typeof(CombineKey)) || code[i + local + 2].opcode != OpCodes.Stfld ||
                !Equals(code[i + local + 2].operand, overrides)) continue;
            size.opcode = OpCodes.Ldsfld;
            size.operand = AccessTools.Field(typeof(KeyBindCapacity), nameof(KeyBindCapacity.Current));
            break;
        }
        return code;
    }

    [HarmonyTranspiler]
    [HarmonyAfter(LegacyPluginGuids.CommonApi)]
    [HarmonyPatch(typeof(GameOption), nameof(GameOption.ExportXML))]
    private static IEnumerable<CodeInstruction> PatchExportXml(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var matcher = new CodeMatcher(instructions, generator)
            .MatchForward(true,
                new CodeMatch(OpCodes.Ldarg_0),
                new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(GameOption), nameof(GameOption.overrideKeys))),
                new CodeMatch(OpCodes.Ldlen),
                new CodeMatch(OpCodes.Conv_I4),
                new CodeMatch(ci => ci.IsStloc()));

        if (!matcher.IsInvalid)
        {
            matcher.InsertAndAdvance(
                new CodeInstruction(OpCodes.Ldc_I4, 256),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Math), nameof(Math.Min), new[] { typeof(int), typeof(int) })));
        }

        return matcher.InstructionEnumeration();
    }
}
