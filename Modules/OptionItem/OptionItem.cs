using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

// https://github.com/tukasa0001/TownOfHost/blob/main/Modules/OptionItems/OptionItem.cs
namespace HoryTweaks
{
    public abstract class OptionItem
    {
        public static IReadOnlyList<OptionItem> AllOptions => _allOptions;
        private static readonly List<OptionItem> _allOptions = new(256);
        private static readonly Dictionary<TabGroup, List<OptionItem>> ByTab = new();
        internal static IReadOnlyList<OptionItem> ForTab(TabGroup tab) =>
            ByTab.TryGetValue(tab, out var options) ? options : Array.Empty<OptionItem>();
        private static readonly string[] Sections = ["Preset1", "Preset2", "Preset3", "Preset4", "Preset5"];
        public static int CurrentPreset { get; private set; }

        public int Id { get; }
        private readonly string nameKey;
        public string Name => Translator.OptionLabel(nameKey);
        public int DefaultValue { get; }
        public TabGroup Tab { get; }
        public bool IsSingleValue { get; }

        public Color NameColor { get; protected set; }
        public OptionFormat ValueFormat { get; protected set; }
        public bool IsHeader { get; protected set; }
        internal bool IsVisible => Parent == null || Parent.GetBool();
        public int CurrentValue
        {
            get => GetValue();
            set => SetValue(value);
        }

        public OptionItem Parent { get; private set; }
        public bool HasChildren { get; private set; }

        public ConfigEntry<int> CurrentEntry =>
            IsSingleValue ? singleEntry : AllConfigEntries[CurrentPreset];
        private readonly ConfigEntry<int>[] AllConfigEntries;
        private readonly ConfigEntry<int> singleEntry;

        public OptionItem(int id, string name, int defaultValue, TabGroup tab, bool isSingleValue)
        {
            Id = id;
            nameKey = name;
            DefaultValue = defaultValue;
            Tab = tab;
            IsSingleValue = isSingleValue;

            NameColor = Color.white;
            var config = Main.Instance.Config;
            string key = id.ToString();
            if (isSingleValue)
            {
                singleEntry = config.Bind(id == 0 ? "Current Preset" : "SingleEntryOptions", key, defaultValue);
                if (id == 0)
                {
                    CurrentPreset = Math.Clamp(singleEntry.Value, 0, Sections.Length - 1);
                    singleEntry.Value = CurrentPreset;
                    singleEntry.SettingChanged += (_, _) => CurrentPreset = Math.Clamp(singleEntry.Value, 0, Sections.Length - 1);
                }
            }
            else
            {
                AllConfigEntries = new ConfigEntry<int>[Sections.Length];
                for (int i = 0; i < Sections.Length; i++)
                    AllConfigEntries[i] = config.Bind(Sections[i], key, defaultValue);
            }

            _allOptions.Add(this);
            if (!ByTab.TryGetValue(tab, out var options)) ByTab[tab] = options = new();
            options.Add(this);
        }

        public OptionItem SetColor(Color value)
        {
            NameColor = value;
            return this;
        }

        public OptionItem SetValueFormat(OptionFormat value)
        {
            ValueFormat = value;
            return this;
        }

        public OptionItem SetHeader(bool value)
        {
            IsHeader = value;
            return this;
        }

        public OptionItem SetParent(OptionItem parent)
        {
            Parent = parent;
            if (parent != null) parent.HasChildren = true;
            return this;
        }

        public virtual string GetName(bool disableColor = false) => disableColor ? Name : Utils.ColorString(NameColor, Name);
        public virtual bool GetBool() => CurrentValue != 0 && IsVisible;
        public virtual int GetInt() => CurrentValue;
        public virtual float GetFloat() => CurrentValue;
        public virtual string GetString() => ApplyFormat(CurrentValue.ToString());
        public virtual int GetValue() => CurrentEntry.Value;

        public string ApplyFormat(string value)
        {
            if (ValueFormat == OptionFormat.Players) return value + " players";
            if (ValueFormat == OptionFormat.Seconds) return value + "s";
            if (ValueFormat == OptionFormat.Percent) return value + "%";
            if (ValueFormat == OptionFormat.Multiplier) return value + "x";
            return value;
        }

        public virtual void SetValue(int value)
        {
            var entry = CurrentEntry;
            if (entry.Value != value) entry.Value = value;
        }
    }

    public abstract class IndexedOption<T>(int id, string name, T initial, TabGroup tab, bool single, ValueRule<T> rule)
        : OptionItem(id, name, rule.GetNearestIndex(initial), tab, single)
    {
        public ValueRule<T> Rule { get; } = rule;
        protected T Selected => Rule.GetValueByIndex(GetValue());
        public override int GetValue()
        {
            int index = CurrentEntry.Value;
            return Rule.ContainsIndex(index) ? index : DefaultValue;
        }
        public override void SetValue(int value) => base.SetValue(Rule.RepeatIndex(value));
        public override string GetString() => ApplyFormat(Selected.ToString());
    }

    public enum TabGroup
    {
        SystemSettings,
        ModerationSettings,
        //CustomRoleSettings,
        ModSettings,
        GamemodeSettings,

    }
    
    public enum OptionFormat
    {
        None,
        Players,
        Seconds,
        Percent,
        Multiplier,
        Level,
        Times,
    }
}