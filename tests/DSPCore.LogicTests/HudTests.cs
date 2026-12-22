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
                Reject<ArgumentException>(() => a.AddHudEntry(" ", "hud.tools", "a.png", () => { }));
                Reject<ArgumentException>(() => a.AddHudEntry("tools", " ", "a.png", () => { }));
                Reject<ArgumentException>(() => a.AddHudEntry("tools", "hud.tools", "  ", () => { }));
                Reject<ArgumentNullException>(() => a.AddHudEntry("tools", "hud.tools", "a.png", null!));
                HudRuntime.Tick(host);
                Equal(0, host.childCount, "no registrations leave the game HUD untouched");

                int firstCalls = 0, secondCalls = 0, replacementCalls = 0;
                IDisposable? first = null;
                HudClick? stale = null;
                using var original = a.AddHudEntry("tools", "hud.tools", "missing.png", () =>
                {
                    firstCalls++;
                    if (firstCalls == 1) Click(stale!);
                    first!.Dispose();
                    replacement = a.AddHudEntry("tools", "Replacement", "new.png", () => replacementCalls++);
                    throw new InvalidOperationException("broken HUD callback");
                });
                first = original;
                Reject<InvalidOperationException>(() => a.AddHudEntry(" tools ", "Duplicate", "a.png", () => { }));
                using var other = b.AddHudEntry("tools", "Map", "b.png", () => secondCalls++);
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
