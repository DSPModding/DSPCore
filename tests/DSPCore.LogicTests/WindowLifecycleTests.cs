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
                UiWindowManager.FreeAllWindows();
                var reopened = UiWindowManager.CreateWindow<CountingWindow>("good-destroy");
                Equal(0, reopened.Inits, "replacement waits for the new UI root");
                UiWindowManager.InitAllWindows();
                UiWindowManager.InitAllWindows();
                UiWindowManager.UpdateAllWindows();
                Equal(1, reopened.Inits, "duplicate root initialization initializes replacement once");
                Equal(1, reopened.Updates, "new instance runs after restart");
                Equal(0, goodDestroy.Updates, "old registration stays retired");
                Equal(1, goodDestroy.Frees, "repeated teardown does not free twice");
                Equal(1, badDestroy.DestroyCalls, "failed destruction cannot leave a live registration");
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

                True(UiWindowManager.TryCloseTopWindowForEscape(), "next escape targets the next eligible window");
                Equal(1, lower.CloseCalls, "lower window receives exactly the second escape");
                Equal(1, top.CloseCalls, "closed top window cannot intercept a second escape");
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

                string accepted = string.Empty;
                var prompt = UiDialogs.Input("title", "message", "initial", value => accepted = value);
                var field = prompt.transform.Find("dialog-body")!.Find("dialog-input")!.GetComponent<UnityEngine.UI.InputField>()!;
                Equal("initial", field.text, "prompt starts with the supplied text");
                Equal(432f, ((RectTransform)field.transform).sizeDelta.x, "prompt fills the dialog body");
                field.text = "live edit";
                prompt.RecordedActions["dialog-confirm"].Invoke();
                Equal("live edit", accepted, "confirm consumes a live edit before focus changes");

                int confirmA = 0;
                int confirmB = 0;
                int cancelA = 0;
                int cancelB = 0;
                var original = UiDialogWindow.ShowConfirm("A", "message", () => confirmA++, () => cancelA++, "OK", "Cancel");
                var staleCancel = original.RecordedActions["dialog-cancel"];
                var second = UiDialogWindow.ShowConfirm("B", "message", () => confirmB++, () => cancelB++, "OK", "Cancel");
                Equal(1, cancelA, "replacement dialog cancels the previous dialog");
                staleCancel();
                Equal(1, cancelA, "queued click cannot cancel A twice");
                True(second.active, "replacement dialog opens");
                second.RecordedActions["dialog-confirm"].Invoke();
                Equal(1, confirmB, "confirm button invokes confirm");
                Equal(0, confirmA, "confirming B cannot submit A");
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
            string[] groups = { "factory", "planet" };
            string[][] pages = { new[] { "overview", "power" }, new[] { "overview", "mining" } };
            void Resolve(string group, string page, int expectedGroup, int expectedPage,
                int start = 2, int count = 2, bool missingSelector = false)
            {
                bool found = UiWindowRules.TryFindGroupSubpage(2, missingSelector ? null! : i => groups[i],
                    i => i == 0 ? 0 : start, i => i == 0 ? 2 : count, (g, p) => pages[g][p],
                    group, page, out int actualGroup, out int actualPage);
                Equal(expectedGroup >= 0, found, $"route {group}/{page}");
                Equal(expectedGroup, actualGroup, "group commits only with a valid page");
                Equal(expectedPage, actualPage, "page is a flat index or the failure sentinel");
            }

            Resolve("planet", "overview", 1, 2);
            Resolve("planet", "mining", 1, 3);
            Resolve("factory", "mining", -1, -1);
            Resolve("missing", "overview", -1, -1);
            Resolve("planet", "overview", -1, -1, start: -1);
            Resolve("planet", "overview", -1, -1, count: 0);
            Resolve("factory", "overview", -1, -1, missingSelector: true);
            Resolve("factory", "overview", 0, 0);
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
