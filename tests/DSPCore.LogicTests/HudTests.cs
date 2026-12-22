using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityEngine.EventSystems
{
    public interface IPointerDownHandler { void OnPointerDown(PointerEventData data); }
    public interface IPointerClickHandler { void OnPointerClick(PointerEventData data); }
    public interface IDragHandler { void OnDrag(PointerEventData data); }
}

namespace DSPCore
{
    // The logic harness has no procedural texture renderer.
    internal static class UiRoundedSpriteFactory
    {
        internal static Sprite GetFillSprite() => null!;
    }
}

namespace DSPCore.LogicTests
{
    internal static partial class Program
    {
        private static void HudTests()
        {
            var language = Localization.CurrentLanguageLCID;
            var info = Localization.CurrentLanguage;
            var mouse = Input.mousePosition;
            var typing = VFInput.inputing;
            var events = EventSystem.current;
            var host = (RectTransform)new GameObject("HUD").transform;
            host.sizeDelta = new Vector2(800, 600);
            HudClick[] Targets() => host.gameObject.GetComponentsInChildren<HudClick>();
            static void Click(HudClick target)
            {
                var pointer = new PointerEventData();
                target.OnPointerDown(pointer);
                target.OnPointerClick(pointer);
            }
            ResetKeyBindTestState();
            var a = DspCore.Bind("hud.a", ModKind.Standard);
            var b = DspCore.Bind("hud.b", ModKind.Standard);
            IDisposable? replacement = null;
            try
            {
                EventSystem.current = null;
                VFInput.inputing = false;
                Localization.CurrentLanguage = null;
                Localization.CurrentLanguageLCID = Localization.LCID_ENUS;
                a.Resources.Text("hud.tools", "en-US", "Tools");
                a.Resources.Text("hud.tools", "zh-CN", "工具");
                Reject<ArgumentException>(() => a.AddHudEntry(" ", "hud.tools", () => { }));
                Reject<ArgumentException>(() => a.AddHudEntry("tools", " ", () => { }));
                Reject<ArgumentException>(() => a.AddHudEntry("tools", "hud.tools", () => { }, o => o.IconPath = "  "));
                Reject<ArgumentNullException>(() => a.AddHudEntry("tools", "hud.tools", null!));
                Reject<InvalidOperationException>(() => a.AddHudEntry("tools", "hud.tools", () => { },
                    _ => throw new InvalidOperationException("bad configuration")));
                HudRuntime.Tick(host);
                Equal(0, host.childCount, "no registrations leave the game HUD untouched");

                int firstCalls = 0, secondCalls = 0, replacementCalls = 0;
                IDisposable? first = null;
                HudClick? stale = null;
                using var original = a.AddHudEntry("tools", "hud.tools", () =>
                {
                    firstCalls++;
                    if (firstCalls == 1) Click(stale!);
                    first!.Dispose();
                    replacement = a.AddHudEntry("tools", "Replacement", () => replacementCalls++, o => o.Order = 1);
                    throw new InvalidOperationException("broken HUD callback");
                }, o => o.IconPath = "missing.png");
                first = original;
                Reject<InvalidOperationException>(() => a.AddHudEntry(" tools ", "Duplicate", () => { }));
                using var other = b.AddHudEntry("tools", "Map", () => secondCalls++);
                b.BindKey("tools", "Map", "K", () => secondCalls++);
                HudRuntime.Tick(host);
                HudRuntime.Tick(host);
                Equal(1, Targets().Length, "two mods share one collapsed ball");
                var ball = (HudBall)Targets()[0];
                var drag = new PointerEventData();
                Input.mousePosition = new Vector3(20, 400, 0);
                ball.OnPointerDown(drag);
                Input.mousePosition = new Vector3(790, 10, 0);
                ball.OnDrag(drag);
                ball.OnPointerClick(drag);
                True(drag.used && ball.GetComponent<Image>()!.raycastTarget, "drag is handled by the button hit area");
                var pos = ((RectTransform)ball.transform).anchoredPosition;
                True(pos.x > 700 && pos.x < 800 && pos.y < -500 && pos.y > -600, "drag stays inside the HUD");
                Equal(1, Targets().Length, "a drag never opens the menu");
                VFInput.inputing = true;
                Click(ball);
                VFInput.inputing = false;
                Equal(1, Targets().Length, "text input keeps focus");
                var right = new PointerEventData { button = PointerEventData.InputButton.Right };
                ball.OnPointerDown(right);
                ball.OnPointerClick(right);
                Equal(1, Targets().Length, "right clicks cannot open the menu");
                Click(ball);
                Click(ball);
                Equal(1, Targets().Length, "clicking the ball again collapses the list");
                Click(ball);
                Equal(3, Targets().Length, "one action per owner, including missing icons");
                stale = Targets()[1];
                var title = stale.gameObject.GetComponentInChildren<Text>()!;
                Equal("Tools", title.text, "registered title displayed");
                Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
                UpdateLocalizationWatcher(title.GetComponent<UiLocalizationWatcher>()!);
                Equal("工具", title.text, "an open menu follows language changes");
                Click(stale);
                Equal(1, firstCalls, "reentrant click dispatches once");
                Equal("hud.a", DspCore.Errors.GetReports()[0].OwnerModGuid, "HUD failure attributed to the owner");
                Equal(1, Targets().Length, "failure leaves the menu collapsed");
                original.Dispose();
                Click(ball);
                Click(stale);
                Equal(1, firstCalls, "stale control cannot invoke the disposed registration");
                Equal(0, replacementCalls, "stale control cannot invoke a replacement");
                Click(Targets()[1]);
                Equal(1, secondCalls, "the other owner remains usable");
                Click(ball);
                var oldAction = Targets()[2];
                HudRuntime.Reset();
                HudRuntime.Tick(host);
                Click(Targets()[0]);
                Click(oldAction);
                Equal(0, replacementCalls, "destroyed menu cannot dispatch into a later session");
                Click(Targets()[2]);
                Equal(1, replacementCalls, "recreated UI dispatches its live registration once");
                var visibility = HudRuntime.ShowHud!;
                True(Options.TryGetOption(visibility.OwnerModGuid, visibility.Section, visibility.Key, out var descriptor) &&
                    descriptor.ShowInSettings && descriptor.ApplyImmediately && descriptor.DisplayName == "DSPCore.Hud.ShowModMenu",
                    "the player toggle keeps its localized label and applies immediately");
                visibility.Value = false;
                HudRuntime.Tick(host);
                Equal(0, Targets().Length, "the player can remove the entire hit area");
                Input.Press(KeyCode.K);
                KeyBindRuntime.Update();
                Equal(2, secondCalls, "the hidden HUD leaves the mod's own shortcut registered");
                visibility.Value = true;
                HudRuntime.Tick(host);
                Equal(1, Targets().Length, "showing restores a single collapsed ball");
                other.Dispose();
                replacement!.Dispose();
                HudRuntime.Tick(host);
                Equal(0, Targets().Length, "last release removes all hit targets");

                bool visible = false, broken = true;
                int checks = 0, actions = 0;
                using var conditional = b.AddHudEntry("a", "Map", () => actions++, o => o.VisibleWhen = () =>
                {
                    checks++;
                    return visible;
                });
                using var faulty = a.AddHudEntry("z", "Recovered", () => actions++, o => o.VisibleWhen = () =>
                    broken ? throw new InvalidOperationException("HUD visibility error") : true);
                int reports = DspCore.Errors.GetReports().Count;
                HudRuntime.Tick(host);
                HudRuntime.Tick(host);
                Equal(0, Targets().Length, "no ball or hit area when every entry is hidden or failed");
                Equal(reports + 1, DspCore.Errors.GetReports().Count, "a persistent predicate failure reports once");
                Equal("hud.a", DspCore.Errors.GetReports()[reports].OwnerModGuid, "visibility failure belongs to its owner");
                visible = true;
                HudRuntime.Tick(host);
                Click(Targets()[0]);
                Equal(2, Targets().Length, "a failed predicate leaves the other owner's row usable");
                var previousRow = Targets()[1];
                broken = false;
                HudRuntime.Tick(host);
                Equal(3, Targets().Length, "a recovered entry joins the open menu");
                Click(previousRow);
                Equal(0, actions, "a replaced row cannot fire into the rebuilt menu");
                int before = checks;
                long allocated = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++) HudRuntime.Tick(host);
                Equal(0L, GC.GetAllocatedBytesForCurrentThread() - allocated, "steady visible predicates allocate nothing");
                Equal(before + 100, checks, "steady ticks still evaluate the condition once each");
                using var last = a.AddHudEntry("last", "Last", () => { }, o => o.Order = int.MaxValue);
                using var early = b.AddHudEntry("first", "First", () => { }, o => o.Order = int.MinValue);
                using var local = a.AddHudEntry("a", "Local", () => { });
                Click(Targets()[0]);
                var sorted = Targets();
                string Title(int i) => sorted[i].gameObject.GetComponentInChildren<Text>()!.text;
                Equal("First,Local,Recovered,Map,Last", string.Join(",", Title(1), Title(2), Title(3), Title(4), Title(5)),
                    "order wins before owner GUID, then local ID regardless of registration sequence");
                visible = false;
                Click(sorted[4]);
                Equal(0, actions, "a row hidden between frames cannot dispatch");
                last.Dispose();
                early.Dispose();
                local.Dispose();
                faulty.Dispose();
                HudRuntime.Tick(host);
                Equal(0, Targets().Length, "the last visible action disappearing removes the ball");
                visible = true;
                HudRuntime.Tick(host);
                Click(Targets()[0]);
                Click(Targets()[1]);
                Equal(1, actions, "the remaining registration works when it becomes visible again");
                conditional.Dispose();

                IDisposable? current = null;
                using var replacing = a.AddHudEntry("swap", "Old", () => actions++, o => o.VisibleWhen = () =>
                {
                    HudRuntime.Tick(host);
                    current!.Dispose();
                    replacement = a.AddHudEntry("swap", "New", () => replacementCalls++);
                    return true;
                });
                current = replacing;
                HudRuntime.Tick(host);
                HudRuntime.Tick(host);
                Click(Targets()[0]);
                Equal(2, Targets().Length, "self-replacement during visibility leaves one live row");
                Click(Targets()[1]);
                Equal(2, replacementCalls, "only the new callback survives predicate reentry");
                Equal(1, actions, "the disposed predicate's action stays detached");
            }
            finally
            {
                replacement?.Dispose();
                HudRuntime.Reset();
                ResetKeyBindTestState();
                Localization.CurrentLanguageLCID = language;
                Localization.CurrentLanguage = info;
                Input.mousePosition = mouse;
                VFInput.inputing = typing;
                EventSystem.current = events;
            }
        }
    }
}
