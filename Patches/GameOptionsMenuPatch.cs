using System;
using UnityEngine;

// https://github.com/Yumenopai/TownOfHost_Y/blob/main/Patches/GameOptionsPatch.cs
namespace HoryTweaks
{
    public static class ModGameOptionsMenu
    {
        public static int TabIndex;
        internal static readonly Dictionary<IntPtr, OptionItem> OptionList = new();
        internal static readonly Dictionary<OptionItem, (CategoryHeaderMasked Header, OptionBehaviour Control)> Rows = new();

        internal static void Reset()
        {
            TabIndex = 0;
            OptionList.Clear();
            Rows.Clear();
        }
    }

    [HarmonyPatch(typeof(GameOptionsMenu))]
    public static class GameOptionsMenuPatch
    {
        [HarmonyPatch(nameof(GameOptionsMenu.Initialize)), HarmonyPrefix]
        private static bool InitializePrefix(GameOptionsMenu __instance)
        {
            if (ModGameOptionsMenu.TabIndex < 3) return true;
            if (__instance.Children == null || __instance.Children.Count == 0)
            {
                __instance.MapPicker.gameObject.SetActive(false);
                __instance.Children = new Il2CppSystem.Collections.Generic.List<OptionBehaviour>();
                __instance.CreateSettings();
                __instance.cachedData = GameOptionsManager.Instance.CurrentGameOptions;
                __instance.InitializeControllerNavigation();
            }
            return false;
        }
        [HarmonyPatch(nameof(GameOptionsMenu.CreateSettings)), HarmonyPrefix]
        private static bool CreateSettingsPrefix(GameOptionsMenu __instance)
        {
            if (ModGameOptionsMenu.TabIndex < 3) return true;
            var modTab = (TabGroup)(ModGameOptionsMenu.TabIndex - 3);
            ReCreateSettings(__instance, modTab);
            return false;
        }
        internal static (float offset, float scale, Color color) GetStyle(OptionItem option) =>
            option.Parent switch
            {
                null => (0f, 0f, new Color(0.7f, 0.7f, 0.7f)),
                { Parent: null } => (0.1f, -0.05f, new Color(0.5f, 0.7f, 0.5f)),
                { Parent.Parent: null } => (0.2f, -0.12f, new Color(0.5f, 0.5f, 0.7f)),
                _ => (0.3f, -0.18f, new Color(0.7f, 0.5f, 0.5f))
            };

        private static void OptionBehaviourSetSizeAndPosition(OptionBehaviour optionBehaviour, OptionItem option, OptionTypes type)
        {
            var (offset, scale, color) = GetStyle(option);
            var shift = new Vector3(offset - 0.4f, 0f, 0f);
            var root = optionBehaviour.transform;
            var background = root.FindChild("LabelBackground");
            background.GetComponent<SpriteRenderer>().color = color;
            background.localScale += new Vector3(0.9f + scale, -0.2f, 0f);
            background.localPosition += shift;
            var title = root.FindChild("Title Text").GetComponent<TMPro.TextMeshPro>();
            title.transform.localPosition += shift;
            title.rectTransform.sizeDelta = new Vector2(5.7f - 2 * offset, 0.37f);
            title.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            title.fontStyle = TMPro.FontStyles.Bold;
            title.outlineWidth = 0.17f;
            if (type == OptionTypes.Checkbox)
            {
                root.FindChild("Toggle").localPosition = new Vector3(1.46f, -0.042f);
                return;
            }
            root.FindChild("PlusButton").localPosition += new Vector3(1.7f, 0f, 0f);
            root.FindChild("MinusButton").localPosition += new Vector3(0.9f, 0f, 0f);
            var value = root.FindChild(type == OptionTypes.String ? "Value_TMP (1)" : "Value_TMP");
            value.localPosition += new Vector3(1.3f, 0f, 0f);
            if (type == OptionTypes.String) value.GetComponent<RectTransform>().sizeDelta = new Vector2(2.3f, 0.4f);
            var box = root.FindChild("ValueBox");
            box.localScale += new Vector3(0.2f, 0f, 0f);
            box.localPosition += new Vector3(1.3f, 0f, 0f);
        }

        [HarmonyPatch(nameof(GameOptionsMenu.ValueChanged)), HarmonyPrefix]
        private static bool ValueChangedPrefix(GameOptionsMenu __instance, OptionBehaviour option)
        {
            if (ModGameOptionsMenu.TabIndex < 3) return true;
            if (ModGameOptionsMenu.OptionList.TryGetValue(option.Pointer, out var item))
            {
                Utils.ShowOptionChange(item);
                if (item is PresetOptionItem) GameSettingMenuPatch.RefreshPreset(__instance, item.Tab);
                else if (item.HasChildren) ReCreateSettings(__instance, item.Tab);
            }
            return false;
        }
        internal static void ReCreateSettings(GameOptionsMenu __instance, TabGroup modTab, bool refresh = false)
        {
            bool expanding = __instance.Children.Count > 0;
            float y = 2f;
            Transform previous = null;
            Il2CppSystem.Action<OptionBehaviour> changed = null;
            foreach (var option in OptionItem.ForTab(modTab))
            {
                bool visible = option.IsVisible;
                bool create = !ModGameOptionsMenu.Rows.TryGetValue(option, out var row);
                if (create)
                {
                    if (!visible) continue;
                    var parent = __instance.settingsContainer;
                    if (option.IsHeader || option is TextOptionItem)
                    {
                        var header = row.Header = Object.Instantiate(__instance.categoryHeaderOrigin, Vector3.zero, Quaternion.identity, parent);
                        header.SetHeader(StringNames.RolesCategory, 20);
                        header.transform.localScale = Vector3.one * 0.63f;
                        var title = header.Title;
                        title.text = option.GetName();
                        title.fontStyle = TMPro.FontStyles.Bold;
                        title.outlineWidth = 0.17f;
                    }
                    if (GetSetting(option) is { } setting)
                    {
                        OptionBehaviour origin = setting.Type switch
                        {
                            OptionTypes.Checkbox => __instance.checkboxOrigin,
                            OptionTypes.String => __instance.stringOptionOrigin,
                            _ => __instance.numberOptionOrigin
                        };
                        var control = row.Control = Object.Instantiate(origin, Vector3.zero, Quaternion.identity, parent);
                        ModGameOptionsMenu.OptionList[control.Pointer] = option;
                        OptionBehaviourSetSizeAndPosition(control, option, setting.Type);
                        control.SetClickMask(__instance.ButtonClickMask);
                        control.SetUpFromData(setting, 20);
                        changed ??= new Action<OptionBehaviour>(__instance.ValueChanged);
                        control.OnValueChanged = changed;
                        __instance.Children.Add(control);
                        if (expanding) RefreshValue(control, option, true);
                    }
                    ModGameOptionsMenu.Rows.Add(option, row);
                }
                else if (visible && row.Control && (refresh || !row.Control.gameObject.activeSelf))
                    RefreshValue(row.Control, option);

                if (row.Header) Place(row.Header, -0.903f, 0.63f, visible, create);
                if (row.Control) Place(row.Control, 0.952f, 0.45f, visible, create);
            }

            void Place(Component component, float x, float height, bool visible, bool create)
            {
                var obj = component.gameObject;
                if (obj.activeSelf != visible) obj.SetActive(visible);
                var transform = component.transform;
                if (expanding && create) transform.SetSiblingIndex(previous ? previous.GetSiblingIndex() + 1 : 0);
                previous = transform;
                if (!visible) return;
                transform.localPosition = new Vector3(x, y, -2f);
                y -= height;
            }

            var selectable = __instance.ControllerSelectable;
            var scroll = __instance.scrollBar;
            selectable.Clear();
            foreach (var x in scroll.GetComponentsInChildren<UiElement>()) selectable.Add(x);
            scroll.SetYBoundsMax(Math.Max(0f, -y - 1.65f));
        }

        internal static bool EnableWrap(GameOptionButton minus, GameOptionButton plus)
        {
            if (minus) minus.SetInteractable(true);
            if (plus) plus.SetInteractable(true);
            return false;
        }

        internal static bool InitializeRow(OptionBehaviour control)
        {
            if (!ModGameOptionsMenu.OptionList.TryGetValue(control.Pointer, out var item)) return true;
            RefreshValue(control, item, true);
            return false;
        }

        internal static void RefreshValue(OptionBehaviour control, OptionItem item, bool initialize = false)
        {
            if (item is BooleanOptionItem)
            {
                var toggle = control.Cast<ToggleOption>();
                if (initialize) toggle.TitleText.text = item.GetName();
                toggle.CheckMark.enabled = item.CurrentValue != 0;
            }
            else if (item is IntegerOptionItem or FloatOptionItem)
            {
                var number = control.Cast<NumberOption>();
                if (initialize) number.TitleText.text = item.GetName();
                number.oldValue = number.Value = item.GetFloat();
                number.ValueText.text = item.GetString();
            }
            else
            {
                var choice = control.Cast<StringOption>();
                if (initialize) choice.TitleText.text = item.GetName();
                choice.oldValue = choice.Value = item.GetInt();
                choice.ValueText.text = item.GetString();
            }
        }

        public static BaseGameSetting GetSetting(OptionItem item)
        {
            BaseGameSetting setting = item switch
            {
                BooleanOptionItem => new CheckboxGameSetting { Type = OptionTypes.Checkbox },
                IntegerOptionItem i => new IntGameSetting
                {
                    Type = OptionTypes.Int, Value = i.GetInt(), Increment = i.Rule.Step,
                    ValidRange = new IntRange(i.Rule.MinValue, i.Rule.MaxValue),
                    ZeroIsInfinity = false, SuffixType = NumberSuffixes.Multiplier, FormatString = string.Empty
                },
                FloatOptionItem f => new FloatGameSetting
                {
                    Type = OptionTypes.Float, Value = f.GetFloat(), Increment = f.Rule.Step,
                    ValidRange = new FloatRange(f.Rule.MinValue, f.Rule.MaxValue),
                    ZeroIsInfinity = false, SuffixType = NumberSuffixes.Multiplier, FormatString = string.Empty
                },
                StringOptionItem or PresetOptionItem => new StringGameSetting
                {
                    Type = OptionTypes.String, Index = item.GetInt(),
                    Values = new StringNames[item is StringOptionItem choice ? choice.Selections.Length : 5]
                },
                _ => null
            };
            if (setting != null) setting.Title = StringNames.Accept;
            return setting;
        }
    }

    [HarmonyPatch(typeof(ToggleOption))]
    public static class ToggleOptionPatch
    {
        [HarmonyPatch(nameof(ToggleOption.Initialize)), HarmonyPrefix]
        private static bool InitializePrefix(ToggleOption __instance) => GameOptionsMenuPatch.InitializeRow(__instance);

        [HarmonyPatch(nameof(ToggleOption.Toggle)), HarmonyPrefix]
        private static bool TogglePrefix(ToggleOption __instance)
        {
            if (ModGameOptionsMenu.OptionList.TryGetValue(__instance.Pointer, out var item))
            {
                __instance.CheckMark.enabled = !__instance.CheckMark.enabled;
                item.SetValue(__instance.GetBool() ? 1 : 0);
                __instance.OnValueChanged.Invoke(__instance);
                return false;
            }
            return true;
        }
    }
    [HarmonyPatch(typeof(NumberOption))]
    public static class NumberOptionPatch
    {
        [HarmonyPatch(nameof(NumberOption.Initialize)), HarmonyPrefix]
        private static bool InitializePrefix(NumberOption __instance) => GameOptionsMenuPatch.InitializeRow(__instance);

        [HarmonyPatch(nameof(NumberOption.UpdateValue)), HarmonyPrefix]
        private static bool UpdateValuePrefix(NumberOption __instance)
        {
            if (!ModGameOptionsMenu.OptionList.TryGetValue(__instance.Pointer, out var item)) return true;
            if (item is IntegerOptionItem integer) integer.SetValue(integer.Rule.GetNearestIndex(__instance.GetInt()));
            else if (item is FloatOptionItem number) number.SetValue(number.Rule.GetNearestIndex(__instance.GetFloat()));
            GameOptionsMenuPatch.RefreshValue(__instance, item);
            return false;
        }

        [HarmonyPatch(nameof(NumberOption.FixedUpdate)), HarmonyPrefix]
        private static bool FixedUpdatePrefix(NumberOption __instance) =>
            !ModGameOptionsMenu.OptionList.ContainsKey(__instance.Pointer);

        [HarmonyPatch(nameof(NumberOption.AdjustButtonsActiveState)), HarmonyPrefix]
        public static bool AdjustButtonsActiveStatePrefix(NumberOption __instance) =>
            GameOptionsMenuPatch.EnableWrap(__instance.MinusBtn, __instance.PlusBtn);
    }
    [HarmonyPatch(typeof(StringOption))]
    public static class StringOptionPatch
    {
        [HarmonyPatch(nameof(StringOption.Initialize)), HarmonyPrefix]
        private static bool InitializePrefix(StringOption __instance) => GameOptionsMenuPatch.InitializeRow(__instance);

        [HarmonyPatch(nameof(StringOption.UpdateValue)), HarmonyPrefix]
        private static bool UpdateValuePrefix(StringOption __instance)
        {
            if (!ModGameOptionsMenu.OptionList.TryGetValue(__instance.Pointer, out var item)) return true;
            item.SetValue(__instance.GetInt());
            GameOptionsMenuPatch.RefreshValue(__instance, item);
            return false;
        }

        [HarmonyPatch(nameof(StringOption.FixedUpdate)), HarmonyPrefix]
        private static bool FixedUpdatePrefix(StringOption __instance) =>
            !ModGameOptionsMenu.OptionList.ContainsKey(__instance.Pointer);

        [HarmonyPatch(nameof(StringOption.Increase)), HarmonyPrefix]
        public static bool IncreasePrefix(StringOption __instance) => Wrap(__instance, true);

        [HarmonyPatch(nameof(StringOption.Decrease)), HarmonyPrefix]
        public static bool DecreasePrefix(StringOption __instance) => Wrap(__instance, false);

        private static bool Wrap(StringOption option, bool forward)
        {
            int value = option.Value;
            int? next = OptionSteps.Wrap(value, option.Values?.Length ?? 0, forward);
            if (next == null) return true;
            if (next == value) return false;
            option.Value = next.Value;
            option.UpdateValue();
            option.OnValueChanged.Invoke(option);
            return false;
        }

        [HarmonyPatch(nameof(StringOption.AdjustButtonsActiveState)), HarmonyPrefix]
        public static bool AdjustButtonsActiveStatePrefix(StringOption __instance) =>
            GameOptionsMenuPatch.EnableWrap(__instance.MinusBtn, __instance.PlusBtn);
    }
    [HarmonyPatch(typeof(PlayerOption))]
    public static class PlayerOptionPatch
    {
        [HarmonyPatch(nameof(PlayerOption.Increase)), HarmonyPrefix]
        public static bool IncreasePrefix(PlayerOption __instance) => Wrap(__instance, true);

        [HarmonyPatch(nameof(PlayerOption.Decrease)), HarmonyPrefix]
        public static bool DecreasePrefix(PlayerOption __instance) => Wrap(__instance, false);

        private static bool Wrap(PlayerOption option, bool forward)
        {
            int value = option.Value;
            int? next = OptionSteps.Wrap(value, option.Values?.Count ?? 0, forward, -1);
            if (next == null) return true;
            if (next == value) return false;
            option.Value = next.Value;
            option.UpdateValue();
            option.OnValueChanged.Invoke(option);
            return false;
        }

        [HarmonyPatch(nameof(PlayerOption.AdjustButtonsActiveState)), HarmonyPrefix]
        public static bool AdjustButtonsActiveStatePrefix(PlayerOption __instance) =>
            GameOptionsMenuPatch.EnableWrap(__instance.MinusBtn, __instance.PlusBtn);
    }
}
