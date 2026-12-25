using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MenuWindowUpdateAndDialogEscape()
    {
        bool running = GameMain.isRunning;
        bool escape = VFInput.escape, delayed = VFInput.delayedEscape;
        UiWindowManager.FreeAllWindows();
        try
        {
            GameMain.isRunning = false;
            UiWindowManager.InitAllWindows();
            var panel = UiWindowManager.CreateWindow<CountingWindow>("menu-options");
            panel.Open();
            UiWindowManager.UpdateAllWindows();
            Equal(1, panel.Updates, "an open panel receives updates before a game starts");
            int cancels = 0;
            foreach (bool inGame in new[] { false, true })
            {
                GameMain.isRunning = inGame;
                var dialog = UiDialogWindow.ShowConfirm("confirm", "message", () => { }, () => cancels++);
                VFInput.escape = false;
                UiWindowManager.ConsumeDialogEscape();
                True(dialog.active, "native modal already consumed this key");
                VFInput.escape = VFInput.delayedEscape = true;
                UiWindowManager.ConsumeDialogEscape();
                True(dialog.active, "deferred key must not dismiss the dialog");
                VFInput.delayedEscape = false;
                UiWindowManager.ConsumeDialogEscape();
                False(VFInput.escape, "background settings must not receive the key");
                True(panel.active && !dialog.active, "only the dialog closes");
            }
            Equal(2, cancels, "one cancel per dialog");
            False(UiWindowManager.TryCloseTopDialogForEscape(), "menu escape does not close a regular mod panel");
        }
        finally
        {
            UiWindowManager.FreeAllWindows();
            GameMain.isRunning = running;
            VFInput.escape = escape;
            VFInput.delayedEscape = delayed;
        }
    }

    private static void OptionPreviewAndSliderPositions()
    {
        var a = DspCore.Bind("preview.a", ModKind.Standard).OptionsSection("Display");
        var b = DspCore.Bind("preview.b", ModKind.Standard).OptionsSection("Display");
        var first = a.BindBool("Enabled", false);
        var other = b.BindBool("Enabled", false);
        int calls = 0;
        using var changed = first.OnChanged(_ => calls++);
        var amount = a.BindDoubleRange("Amount", 1000000000.125, (1000000000.125, 1000000000.625), step: 0.125)
            .VisibleWhen(() => first.Value).EnabledWhen(() => !other.Value).ReadOnlyWhen(() => other.Value);
        True(DspCore.Options.TryGetDescriptor(amount.OwnerModGuid, amount.Section, amount.Key, out var option), "amount registered");
        var pending = new Dictionary<(string, string, string), string> { [(first.OwnerModGuid, first.Section, first.Key)] = "true" };
        Equal((true, true), OptionRuntime.PreviewState(option, pending), "a draft enables its dependent row without changing a peer");
        False(first.Value || other.Value || OptionRuntime.IsVisible(option), "outside the predicate both settings remain committed");
        Equal(0, calls, "preview dispatches no changes");
        pending[(other.OwnerModGuid, other.Section, other.Key)] = "true";
        Equal((true, false), OptionRuntime.PreviewState(option, pending), "a second draft can make the row read-only");
        Equal(1000000000.375, OptionRuntime.RangeValue(option, 0.5f), "halfway through a sub-float interval");
        Equal(0.75f, OptionRuntime.RangePosition(option, 1000000000.5), "third of four exact increments");
        var wide = option with { Minimum = -double.MaxValue, Maximum = double.MaxValue, Step = 0d };
        Equal(0d, OptionRuntime.RangeValue(wide, 0.5f), "opposite finite limits have a finite midpoint");
        Equal(0.5f, OptionRuntime.RangePosition(wide, 0d), "overflow-safe inverse mapping");
    }

    private static void GridFormFieldGeometry()
    {
        var parent = (RectTransform)new GameObject("panel", typeof(RectTransform)).transform;
        parent.sizeDelta = new Vector2(320f, 42f);
        UiInputField? number = null;
        var form = GridDsl.Grid(children: [GridDsl.NumberFieldNode(2.5, 0, 3)
            .Margin(8f, 0f).OnBuilt(field => number = field).At(0, 0)]);
        GridDsl.BuildLayout(new UiWindow(), parent, form);
        True(number != null, "form creates an editable number field");
        Equal(304f, number!.Root.sizeDelta.x, "field spans the cell inside its two margins");
        Equal(-6f, number.Root.anchoredPosition3D.y, "a 30px field sits in the middle of a 42px row");
        number.Field.onEndEdit.Invoke("4");
        Equal(2.5d, number.Number!.Value, "out-of-range input stays at the last valid number");
        number.Field.onEndEdit.Invoke("1.25");
        Equal(1.25d, number.Number!.Value, "the grid node forwards valid edits");
    }

    private static void ReleaseOnlyOwnedInputFocus()
    {
        var previous = EventSystem.current;
        try
        {
            var system = EventSystem.current = new EventSystem();
            var a = new GameObject("a", typeof(RectTransform));
            var b = new GameObject("b", typeof(RectTransform));
            var field = Ui.InputField((RectTransform)a.transform, 0, 0, 160, "initial");
            system.currentSelectedGameObject = field.Field.gameObject;
            UiInputField.ReleaseFocus(b.transform);
            True(ReferenceEquals(field.Field.gameObject, system.currentSelectedGameObject), "closing another window keeps the edit");
            field.Field.onEndEdit.Invoke("accepted");
            True(system.currentSelectedGameObject == null, "submit releases only this input");
            system.currentSelectedGameObject = field.Field.gameObject;
            field.Field.wasCanceled = true;
            field.Field.onEndEdit.Invoke("discard me");
            Equal("accepted", field.Field.text, "escape restores the last submitted value");
            True(system.currentSelectedGameObject == null, "cancellation releases focus");
        }
        finally { EventSystem.current = previous; }
    }
}
