#nullable disable
using System;
using UnityEngine;

namespace DSPCore;

internal sealed class OptionBindingCleanup : MonoBehaviour
{
    private UiWindow window;
    private Action cleanup;

    internal static UiWindow FindWindow(RectTransform parent)
    {
        if (parent == null) throw new ArgumentNullException(nameof(parent));
        for (Transform node = parent; node != null; node = node.parent)
        {
            var window = node.GetComponent<UiWindow>();
            if (window != null) return window;
        }
        return null;
    }

    internal static void AttachCleanup(GameObject target, UiWindow window, Action cleanup)
    {
        var binding = target.AddComponent<OptionBindingCleanup>();
        binding.window = window;
        binding.cleanup = cleanup;
        if (window != null) window.OnFree += binding.Dispose;
    }

    private void Dispose()
    {
        if (window != null) window.OnFree -= Dispose;
        window = null;
        var release = cleanup;
        cleanup = null;
        release?.Invoke();
    }

    private void OnDestroy() => Dispose();

    internal static OptionDescriptor ResolveOptionDescriptor<T>(OptionEntry<T> option)
    {
        if (option == null) return null;
        return DspCore.Options.TryGetDescriptor(option.OwnerModGuid, option.Section, option.Key, out var descriptor) ? descriptor : null;
    }

    internal static bool HasConditions(OptionDescriptor option) =>
        option != null && (option.EnabledWhen != null || option.VisibleWhen != null || option.ReadOnlyWhen != null);

    internal static bool MatchesOption<T>(OptionEntry<T> option, string owner, string section, string key)
    {
        return string.Equals(owner, option.OwnerModGuid, StringComparison.Ordinal) &&
               string.Equals(section, option.Section, StringComparison.Ordinal) &&
               string.Equals(key, option.Key, StringComparison.Ordinal);
    }

    internal static void ApplyOptionState(OptionDescriptor descriptor, GameObject target, Action<bool> setEnable)
    {
        if (descriptor == null || target == null) return;
        if (!OptionRuntime.IsVisible(descriptor))
        {
            target.SetActive(false);
            return;
        }

        if (!target.activeSelf) target.SetActive(true);
        setEnable?.Invoke(OptionRuntime.IsEditable(descriptor));
    }
}
