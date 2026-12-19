using System;
using UnityEngine;

namespace DSPCore.LogicTests
{
    internal static partial class Program
    {
        private static void WindowLifecycleTests()
        {
            EscapeWindowLifecycleIsolation();
            EscapeTopWindowSelection();
            DialogCancelLifecycle();
            GroupedRouteLookupIsAtomic();
        }

        private static void EscapeWindowLifecycleIsolation()
        {
            var wasRunning = GameMain.isRunning;
            var wasPaused = GameMain.isPaused;
            try
            {
                UiWindowManager.FreeAllWindows();
                GameMain.isRunning = true;
                GameMain.isPaused = true;

                var badInit = UiWindowManager.CreateWindow<ThrowingInitWindow>("bad-init");
                var goodInit = UiWindowManager.CreateWindow<CountingWindow>("good-init");
                var badUpdate = UiWindowManager.CreateWindow<ThrowingUpdateWindow>("bad-update");
                var goodUpdate = UiWindowManager.CreateWindow<CountingWindow>("good-update");
                var badFunctional = UiWindowManager.CreateWindow<ThrowingFunctionalWindow>("bad-functional");
                var badClose = UiWindowManager.CreateWindow<ThrowingCloseWindow>("bad-close");
                var goodClose = UiWindowManager.CreateWindow<CountingWindow>("good-close");
                True(badFunctional != null, "functional-check failure keeps the window registered");
                goodClose.Open();

                UiWindowManager.InitAllWindows();
                True(UiWindowManager.Initialized, "window manager initializes");
                True(badInit != null, "initialization failure keeps the failed window registered");
                Equal(1, goodInit.Inits, "later windows initialize after an earlier failure");

                UiWindowManager.UpdateAllWindows();
                Equal(1, badUpdate.Updates, "failing window update is attempted");
                Equal(1, goodUpdate.Updates, "paused game still updates windows after an earlier failure");

                UiWindowManager.CloseFunctionalWindows();
                Equal(1, badClose.CloseCalls, "functional close is attempted before its failure");
                Equal(1, goodClose.Closes, "later functional window closes after failures");

                var badFree = UiWindowManager.CreateWindow<ThrowingFreeWindow>("bad-free");
                var badDestroy = UiWindowManager.CreateWindow<ThrowingDestroyWindow>("bad-destroy");
                var goodDestroy = UiWindowManager.CreateWindow<CountingWindow>("good-destroy");
                UiWindowManager.FreeAllWindows();
                Equal(1, badFree.FreeCalls, "failing free is attempted");
                Equal(1, badDestroy.DestroyCalls, "failing destroy is attempted");
                Equal(1, goodDestroy.Frees, "later window frees after failures");
                Equal(1, goodDestroy.Destroys, "later window destroys after failures");
                False(UiWindowManager.Initialized, "free clears initialized state");
            }
            finally
            {
                UiWindowManager.FreeAllWindows();
                GameMain.isRunning = wasRunning;
                GameMain.isPaused = wasPaused;
            }
        }

        private static void EscapeTopWindowSelection()
        {
            var wasRunning = GameMain.isRunning;
            var wasPaused = GameMain.isPaused;
            try
            {
                UiWindowManager.FreeAllWindows();
                GameMain.isRunning = true;
                GameMain.isPaused = true;

                False(UiWindowRules.ShouldConsumeWindowEscape(false, false, true, false), "escape key must be pressed");
                False(UiWindowRules.ShouldConsumeWindowEscape(true, true, true, false), "delayed escape stays vanilla");
                False(UiWindowRules.ShouldConsumeWindowEscape(true, false, false, false), "stopped game stays vanilla");
                False(UiWindowRules.ShouldConsumeWindowEscape(true, false, true, true), "vanilla window keeps priority");
                True(UiWindowRules.ShouldConsumeWindowEscape(true, false, true, false), "plain escape can consume a DSPCore window");
                True(UiWindowRules.HasVanillaEscapePriority(true, false, false), "vanilla function window has priority");
                True(UiWindowRules.HasVanillaEscapePriority(false, true, false), "escape menu has priority");
                True(UiWindowRules.HasVanillaEscapePriority(false, false, true), "fullscreen UI has priority");

                var lower = UiWindowManager.CreateWindow<TopWindow>("lower");
                lower.Open();
                lower.transform.siblingIndex = 1;
                var inactiveTop = UiWindowManager.CreateWindow<TopWindow>("inactive-top");
                inactiveTop.transform.siblingIndex = 9;
                var nonFunctional = UiWindowManager.CreateWindow<TopWindow>("non-functional");
                nonFunctional.Functional = false;
                nonFunctional.Open();
                nonFunctional.transform.siblingIndex = 8;
                var top = UiWindowManager.CreateWindow<TopWindow>("top");
                top.Open();
                top.transform.siblingIndex = 5;

                True(UiWindowManager.TryCloseTopWindowForEscape(), "active functional top window consumes escape");
                Equal(1, top.CloseCalls, "topmost active functional window closes");
                Equal(0, lower.CloseCalls, "lower window stays open");
                Equal(0, nonFunctional.CloseCalls, "non-functional window is skipped");
                Equal(0, inactiveTop.CloseCalls, "inactive window is skipped");

                lower.Close();
                nonFunctional.Close();
                False(UiWindowManager.TryCloseTopWindowForEscape(), "no active functional window leaves escape to vanilla");

                var throwLower = UiWindowManager.CreateWindow<TopWindow>("throw-lower");
                throwLower.Open();
                throwLower.transform.siblingIndex = 2;
                var throwTop = UiWindowManager.CreateWindow<ThrowingCloseWindow>("throw-top");
                throwTop.Open();
                throwTop.transform.siblingIndex = 6;
                True(UiWindowManager.TryCloseTopWindowForEscape(), "throwing top window still consumes escape");
                Equal(1, throwTop.CloseCalls, "throwing top window close attempted once");
                Equal(0, throwLower.CloseCalls, "lower window is not closed when top close throws");
                True(throwLower.active, "lower active window remains active after top close throws");
            }
            finally
            {
                UiWindowManager.FreeAllWindows();
                GameMain.isRunning = wasRunning;
                GameMain.isPaused = wasPaused;
            }
        }

        private static void DialogCancelLifecycle()
        {
            try
            {
                UiWindowManager.FreeAllWindows();
                int confirm = 0;
                int cancel = 0;
                var dialog = UiDialogWindow.ShowConfirm("title", "message", () => confirm++, () => cancel++, "OK", "Cancel");
                True(dialog != null, "dialog is created");
                True(dialog!.active, "dialog opens");
                dialog.Close();
                Equal(0, confirm, "direct close does not confirm");
                Equal(1, cancel, "direct close invokes cancel once");
                False(dialog.active, "dialog closes after cancel");
                dialog.Close();
                Equal(1, cancel, "repeated close does not invoke cancel again");

                int confirmB = 0;
                int cancelA = 0;
                int cancelB = 0;
                UiDialogWindow.ShowConfirm("A", "message", () => confirmB++, () => cancelA++, "OK", "Cancel");
                var second = UiDialogWindow.ShowConfirm("B", "message", () => confirmB++, () => cancelB++, "OK", "Cancel");
                Equal(1, cancelA, "replacement dialog cancels the previous dialog");
                True(second.active, "replacement dialog opens");
                second.RecordedActions["dialog-confirm"].Invoke();
                Equal(1, confirmB, "confirm button invokes confirm");
                Equal(0, cancelB, "confirm button does not invoke cancel");
                False(second.active, "dialog closes after confirmation");

                int confirmC = 0;
                int cancelC = 0;
                var cancelled = UiDialogWindow.ShowConfirm("C", "message", () => confirmC++, () => cancelC++, "OK", "Cancel");
                cancelled.RecordedActions["dialog-cancel"].Invoke();
                Equal(0, confirmC, "cancel button does not confirm");
                Equal(1, cancelC, "cancel button invokes cancel once");
                False(cancelled.active, "cancel button closes the dialog");
                cancelled.Close();
                Equal(1, cancelC, "repeated close after cancel button keeps cancel once");

                int nested = 0;
                var first = UiDialogWindow.ShowConfirm("first", "", () => { }, () =>
                    UiDialogWindow.ShowConfirm("nested", "", () => nested++));
                var oldConfirm = first.RecordedActions["dialog-confirm"];
                UiDialogWindow.ShowConfirm("outer", "", () => nested += 100);
                oldConfirm.Invoke();
                Equal(0, nested, "a stale button cannot confirm a replacement dialog");
                first.RecordedActions["dialog-confirm"].Invoke();
                Equal(1, nested, "a nested dialog opened from cancellation takes precedence");
            }
            finally
            {
                UiWindowManager.FreeAllWindows();
            }
        }

        private static void GroupedRouteLookupIsAtomic()
        {
            string[] groups = { "group-a", "group-b" };
            int[] starts = { 0, 2 };
            int[] counts = { 2, 1 };
            string[] pages = { "a1", "a2", "b1" };

            True(UiWindowRules.TryFindGroupSubpage(
                    2,
                    i => groups[i],
                    i => starts[i],
                    i => counts[i],
                    (g, p) => pages[starts[g] + p],
                    "group-b",
                    "b1",
                    out int groupIndex,
                    out int pageIndex),
                "existing group and subpage resolve");
            Equal(1, groupIndex, "resolved group index");
            Equal(2, pageIndex, "resolved flat page index");

            int missingGroup = 0;
            int missingPage = 0;
            False(UiWindowRules.TryFindGroupSubpage(
                    2,
                    i => groups[i],
                    i => starts[i],
                    i => counts[i],
                    (g, p) => pages[starts[g] + p],
                    "group-a",
                    "missing",
                    out missingGroup,
                    out missingPage),
                "missing subpage inside an existing group fails");
            Equal(-1, missingGroup, "failed lookup clears group output");
            Equal(-1, missingPage, "failed lookup clears page output");

            False(UiWindowRules.TryFindGroupSubpage(
                    2,
                    i => groups[i],
                    i => starts[i],
                    i => counts[i],
                    (g, p) => pages[starts[g] + p],
                    "missing-group",
                    "a1",
                    out missingGroup,
                    out missingPage),
                "missing group fails");
            Equal(-1, missingGroup, "missing group keeps group output cleared");
            Equal(-1, missingPage, "missing group keeps page output cleared");

            False(UiWindowRules.TryFindGroupSubpage(
                    2,
                    i => groups[i],
                    _ => -1,
                    i => counts[i],
                    (g, p) => pages[starts[g] + p],
                    "group-a",
                    "a1",
                    out missingGroup,
                    out missingPage),
                "invalid group start fails");
            False(UiWindowRules.TryFindGroupSubpage(
                    2,
                    i => groups[i],
                    i => starts[i],
                    i => i == 1 ? 0 : counts[i],
                    (g, p) => pages[starts[g] + p],
                    "group-b",
                    "b1",
                    out missingGroup,
                    out missingPage),
                "zero page count fails");
            False(UiWindowRules.TryFindGroupSubpage(
                    2,
                    null!,
                    i => starts[i],
                    i => counts[i],
                    (g, p) => pages[starts[g] + p],
                    "group-a",
                    "a1",
                    out missingGroup,
                    out missingPage),
                "null group selector fails");
        }

        private sealed class CountingWindow : UiWindow
        {
            public int Inits;
            public int Updates;
            public int Closes;
            public int Frees;
            public int Destroys;

            protected override void _OnInit() => Inits++;
            protected override void _OnUpdate() => Updates++;
            protected override void _OnClose()
            {
                Closes++;
                base._OnClose();
            }

            protected override void _OnFree()
            {
                Frees++;
                base._OnFree();
            }

            protected override void _OnDestroy()
            {
                Destroys++;
                base._OnDestroy();
            }
        }

        private sealed class ThrowingInitWindow : UiWindow
        {
            protected override void _OnInit() => throw new InvalidOperationException("init failure");
        }

        private sealed class ThrowingUpdateWindow : UiWindow
        {
            public int Updates;

            protected override void _OnUpdate()
            {
                Updates++;
                throw new InvalidOperationException("update failure");
            }
        }

        private sealed class ThrowingFunctionalWindow : UiWindow
        {
            public override bool IsWindowFunctional() => throw new InvalidOperationException("functional check failure");
        }

        private sealed class ThrowingCloseWindow : UiWindow
        {
            public int CloseCalls;

            public override void TryClose()
            {
                CloseCalls++;
                throw new InvalidOperationException("close failure");
            }
        }

        private sealed class ThrowingFreeWindow : UiWindow
        {
            public int FreeCalls;

            protected override void _OnFree()
            {
                FreeCalls++;
                throw new InvalidOperationException("free failure");
            }
        }

        private sealed class ThrowingDestroyWindow : UiWindow
        {
            public int DestroyCalls;

            protected override void _OnDestroy()
            {
                DestroyCalls++;
                throw new InvalidOperationException("destroy failure");
            }
        }

        private sealed class TopWindow : UiWindow
        {
            public int CloseCalls;
            public bool Functional = true;

            public override bool IsWindowFunctional() => Functional;

            public override void TryClose()
            {
                CloseCalls++;
                base.TryClose();
            }
        }
    }
}
