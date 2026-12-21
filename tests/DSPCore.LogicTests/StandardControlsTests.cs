using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void StandardControlsTests()
    {
        var language = Localization.CurrentLanguageLCID;
        var languageInfo = Localization.CurrentLanguage;
        var events = EventSystem.current;
        bool inputing = VFInput.inputing;
        var popup = UIRealtimeTip.Message;
        Input.Reset();
        try
        {
            Localization.CurrentLanguage = null;
            Localization.CurrentLanguageLCID = Localization.LCID_ENUS;
            const string key = "standard.controls.label";
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, "en-US", "Confirm order", "mod.controls"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, "zh-CN", "确认订单", "mod.controls"));
            var parent = (RectTransform)new GameObject("controls").transform;
            var check = new UiCheckBox { LabelText = new Text(), Checked = true };
            var toggle = new UiCheckButton { LabelText = new Text(), UiButton = new UIButton() };
            var flat = new UiFlatButton { LabelText = new Text(), UiButton = new UIButton() };
            check.WithLabelText(key);
            toggle.WithLabelText(key).WithTip(key);
            flat.WithLabelText("old").WithLabelText(key).WithTip(key);
            var combo = UiComboBox.CreateComboBox(parent, 0, 0);
            var corner = UiCornerComboBox.CreateComboBox(parent, 0, 0);
            var keys = new[] { "first", key };
            int selections = 0;
            combo.WithItems(keys).WithIndex(1);
            corner.WithItems(keys).WithIndex(1);
            combo.OnSelChanged += _ => selections++;
            corner.OnSelChanged += _ => selections++;
            keys[1] = "changed externally";
            Equal("Confirm order", combo.Items[1], "combo translates on assignment");
            int rebuilds = 0;
            foreach (var raw in new[] { ReadRawCombo(combo), ReadRawCornerCombo(corner) })
                raw.OnUpdateItems = () =>
                {
                    rebuilds++;
                    raw.itemIndex = 0;
                    raw.onItemIndexChange.Invoke();
                };
            var item = new ItemProto { ID = 1001 };
            var sprite = Sprite.Create(new Texture2D(1, 1, TextureFormat.ARGB32, true), default, default, 100);
            HarmonyLib.AccessTools.Field(typeof(ItemProto), "_iconSprite")!.SetValue(item, sprite);
            var slot = Ui.ItemSlot(parent, 0, 0, item, 12, 24);
            True(slot.Icon.enabled && ReferenceEquals(sprite, slot.Icon.sprite), "item sprite displayed");
            Equal(UIButton.ItemTipType.Item, slot.Button.tips.type, "vanilla item tip");
            Equal(12, slot.Button.tips.itemCount, "item count reaches vanilla tip");
            Equal(24, slot.Button.tips.itemInc, "total spray points reach vanilla tip");
            Equal("12", slot.CountText.text, "display count");
            Equal("+24", slot.IncText.text, "spray badge");
            InterfaceExpectThrows<ArgumentOutOfRangeException>(() => slot.SetStack(item, 0, 1), "empty stack cannot carry spray");
            Equal(12, slot.Button.tips.itemCount, "rejected stack retains old binding");
            Equal(24, slot.Button.tips.itemInc, "failed edit preserves spray points in the tooltip");
            Equal("+24", slot.IncText.text, "failed edit keeps the spray badge");
            Equal("12", slot.CountText.text, "failed edit keeps the item count");
            var clicks = new List<(string Button, UiClickModifiers Modifiers)>();
            slot.OnClick += modifiers => clicks.Add(("left", modifiers));
            slot.OnRightClick += modifiers => clicks.Add(("right", modifiers));
            Input.Hold(KeyCode.RightControl);
            Input.Hold(KeyCode.LeftShift);
            slot.Button.OnPointerClick(new PointerEventData { button = PointerEventData.InputButton.Left });
            Input.Reset();
            Input.Hold(KeyCode.RightAlt);
            slot.Button.OnPointerClick(new PointerEventData { button = PointerEventData.InputButton.Right });
            Input.Reset();
            SequenceEqual(new[] { ("left", UiClickModifiers.Control | UiClickModifiers.Shift), ("right", UiClickModifiers.Alt) },
                clicks, "each click goes to exactly one channel with the modifiers held at that instant");
            slot.SetStack(item, 0);
            Equal("0", slot.CountText.text, "explicit zero remains visible");
            False(slot.IncText.gameObject.activeSelf, "old spray badge hidden");
            var icon = Ui.IconSlot(parent, 50, 0, new RecipeProto { ID = 61 }, 3);
            Equal(UIButton.ItemTipType.Recipe, icon.Button.tips.type, "vanilla recipe tip");
            Equal(-61, icon.Button.tips.itemId, "recipe tip uses negative id");
            var signal = new SignalProto { ID = 7, Name = key };
            HarmonyLib.AccessTools.Field(typeof(SignalProto), "_iconSprite")!.SetValue(signal, sprite);
            icon.Bind(signal);
            True(icon.Icon.enabled && ReferenceEquals(sprite, icon.Icon.sprite), "signal sprite displayed");
            Equal(0, icon.Button.tips.itemId, "standalone signal clears previous recipe id");
            Equal("Confirm order", icon.Button.tips.tipTitle, "signal title translated");
            False(icon.CountText.gameObject.activeSelf, "omitted count clears previous badge");

            var field = Ui.InputField(parent, 0, 50, 180, "draft", key);
            var commits = 0;
            field.OnEndEdit += _ => commits++;
            field.Field.text = "unfinished";
            var number = Ui.NumberField(parent, 0, 90, 180, 2.5, 0, 10);
            var saved = new List<double>();
            number.OnEndEdit += _ =>
            {
                saved.Add(number.Number!.Value);
                number.SetNumber(4);
            };
            void Submit(string text, bool cancelled = false)
            {
                number.Field.wasCanceled = cancelled;
                number.Field.text = text;
                number.Field.onEndEdit.Invoke(text);
            }
            foreach (var bad in new[] { "", "NaN", "Infinity", "1,5", "11", "-1" })
            {
                Submit(bad);
                Equal("2.5", number.Field.text, "invalid edit rolls back");
                Equal(2.5d, number.Number!.Value, "invalid edit leaves the numeric model untouched");
            }
            Submit("9", cancelled: true);
            Equal("2.5", number.Field.text, "cancel restores committed number");
            Equal(0, saved.Count, "invalid and cancelled edits publish nothing");
            Submit("3.25");
            Equal("4", number.Field.text, "reentrant update wins");
            InterfaceExpectThrows<ArgumentOutOfRangeException>(() => number.SetNumber(double.NaN), "reject nonfinite assignment");
            Submit("12");
            Equal("4", number.Field.text, "invalid follow-up restores the callback's committed value");
            Equal(4d, number.Number!.Value, "rollback keeps the numeric model in sync");
            Submit("0");
            Submit("10");
            SequenceEqual(new[] { 3.25d, 0d, 10d }, saved, "decimal and both endpoints commit once before callback edits");

            var pager = Ui.Pager(parent, 0, 140, 300, 1);
            pager.SetCount(4);
            pager.AttachWheel(parent);
            var wheel = parent.GetComponent<UiPagingWheel>()!;
            PointerEventData WheelAt(GameObject hit) => new()
            {
                pointerCurrentRaycast = new RaycastResult { gameObject = hit }, scrollDelta = new Vector2(0, -1)
            };
            var scroll = Ui.ScrollView(parent, 0, 180, 200, 100, 250);
            scroll.Content.anchoredPosition = new Vector2(0, 130);
            scroll.SetContentHeight(120);
            Equal(20f, scroll.Content.anchoredPosition.y, "shrinking content clamps scroll offset");
            scroll.SetContentHeight(0);
            Equal(100f, scroll.Content.sizeDelta.y, "empty contents fill viewport");
            Equal(0f, scroll.Content.anchoredPosition.y, "short content resets offset");
            InterfaceExpectThrows<ArgumentOutOfRangeException>(() => scroll.SetContentHeight(float.NaN), "invalid height");
            EventSystem.current = new EventSystem { currentSelectedGameObject = field.Field.gameObject };
            VFInput.inputing = false;
            field.Field.isFocused = true;
            wheel.OnScroll(WheelAt(parent.gameObject));
            field.Field.isFocused = false;
            VFInput.inputing = true;
            wheel.OnScroll(WheelAt(parent.gameObject));
            VFInput.inputing = false;
            wheel.OnScroll(WheelAt(new GameObject("overlay")));
            wheel.OnScroll(WheelAt(scroll.Content.gameObject));
            Equal(0, pager.PageIndex, "typing, occlusion and nested scroll views suppress paging");
            var turn = WheelAt(parent.gameObject);
            wheel.OnScroll(turn);
            wheel.OnScroll(turn);
            Equal(1, pager.PageIndex, "wheel consumed once");
            True(turn.used, "the game cannot reuse a handled page turn");
            var binding = pager.Root.GetComponent<UiPagerWheelBinding>()!;
            UnityEngine.Object.InvokeLifecycle(binding, "OnDisable");
            wheel.OnScroll(WheelAt(parent.gameObject));
            Equal(1, pager.PageIndex, "hidden pager releases its external wheel");
            UnityEngine.Object.InvokeLifecycle(binding, "OnEnable");
            wheel.OnScroll(WheelAt(parent.gameObject));
            Equal(2, pager.PageIndex, "reopened pager reuses one wheel");
            pager.DetachWheel();
            wheel.OnScroll(WheelAt(parent.gameObject));
            Equal(2, pager.PageIndex, "detached wheel cannot turn a page");

            int confirmed = 0, canceled = 0;
            var dialog = UiDialogs.Confirm(key, key, () => confirmed++, () => canceled++);
            var confirm = dialog.RecordedActions["dialog-confirm"];
            var browser = Ui.CardBrowser<string>(parent, 0, 0, 600, 300, x => x,
                (_, _, _) => { }, (_, detail) => detail.SetTitle(ModResources.Translate(key, fallback: key)),
                o => { o.ObjectName = "browser"; o.EmptyText = key; });
            browser.VersionSelector = _ => 1;
            Equal("Confirm order", browser.Detail.Body.text, "translated empty browser");
            browser.Refresh(new[] { "row" });
            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
            foreach (var root in new[] { field.Root, icon.Root, browser.List.Root, (RectTransform)dialog.transform })
                UpdateLocalizationWatcher(root.GetComponent<UiLocalizationWatcher>()!);
            foreach (Component target in new Component[] { check.LabelText, toggle.LabelText, flat.LabelText,
                         toggle.UiButton, flat.UiButton, combo, corner })
                UpdateLocalizationWatcher(target.GetComponent<UiLocalizationWatcher>()!);
            Equal("确认订单", check.LabelText.text, "checkbox label refreshed");
            Equal(check.LabelText.preferredWidth, check.LabelText.rectTransform.sizeDelta.x, "checkbox label remeasured");
            True(check.Checked, "language refresh preserves checked state");
            Equal("确认订单", toggle.LabelText.text, "check button label refreshed");
            Equal("确认订单", flat.LabelText.text, "latest button label wins");
            Equal("确认订单", toggle.UiButton.tips.tipTitle, "check button tip refreshed");
            Equal("确认订单", flat.UiButton.tips.tipTitle, "flat button tip refreshed");
            Equal("确认订单", combo.Items[1], "dropdown retains original key snapshot");
            Equal("确认订单", corner.Items[1], "corner dropdown retains original key snapshot");
            Equal(1, ReadRawCombo(combo).itemIndex, "dropdown selection preserved");
            Equal(1, ReadRawCornerCombo(corner).itemIndex, "corner selection preserved");
            Equal(2, rebuilds, "each dropdown rebuilt once");
            Equal(0, selections, "language refresh raises no selection events");
            Equal("确认订单", icon.Button.tips.tipTitle, "live signal translation");
            Equal("确认订单", ((Text)field.Field.placeholder).text, "placeholder refreshed");
            Equal("unfinished", field.Field.text, "language refresh preserves live edit");
            Equal(0, commits, "language refresh does not submit");
            field.Field.onEndEdit.Invoke("unfinished");
            Equal(1, commits, "text submitted once");
            Equal("确认订单", browser.Detail.Title.text, "same version detail rebinds on language change");
            Equal("确认订单", dialog.transform.Find("dialog-body")!.GetComponentInChildren<Text>()!.text, "dialog body refreshed");
            var body = dialog.transform.Find("dialog-body")!;
            Equal("确定", body.Find("dialog-confirm")!.GetComponentInChildren<Text>()!.text, "default confirmation relocalized");
            Equal("取消", body.Find("dialog-cancel")!.GetComponentInChildren<Text>()!.text, "default cancellation relocalized");
            confirm();
            confirm();
            Equal(1, confirmed, "language switch retains one confirm session");
            Equal(0, canceled, "language switch never cancels");
            string? submitted = null;
            var prompt = UiDialogs.Input(key, key, "initial", value => submitted = value, () => canceled++);
            var input = prompt.transform.Find("dialog-body")!.Find("dialog-input")!.GetComponent<InputField>()!;
            Equal("initial", input.text, "input dialog receives the initial text");
            input.text = "edited";
            confirm();
            True(submitted == null, "previous confirm cannot submit the new prompt");
            prompt.RecordedActions["dialog-confirm"]();
            Equal("edited", submitted, "input dialog submits the current text");
            Equal(0, canceled, "submitting input does not cancel");
            UiTips.Popup(key);
            Equal("确认订单", UIRealtimeTip.Message, "popup resolves current locale");
            icon.Bind(null);
            True(!icon.Icon.enabled && icon.Icon.sprite == null, "clear removes signal sprite");
            Equal(UIButton.ItemTipType.None, icon.Button.tips.type, "clear restores no tip");
            True(icon.Button.tips.tipTitle == null, "clear removes stale translated title");
        }
        finally
        {
            UiWindowManager.FreeAllWindows();
            VFInput.inputing = inputing;
            EventSystem.current = events;
            Input.Reset();
            Localization.CurrentLanguageLCID = language;
            Localization.CurrentLanguage = languageInfo;
            UIRealtimeTip.Message = popup;
        }
    }
}
