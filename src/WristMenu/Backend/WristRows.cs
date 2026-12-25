// One settings row on the wrist menu, built from the wrist's own fields: the game's few-option field for a toggle or a
// labeled choice, its free slider in whole steps for a slider or a long choice, its label for a label row, and a copy of
// one of the game's wrist buttons for a button row. The fields take their data through TubeKitWristLink, TubeKit's own
// IMenuLinkableObject: the field calls OnDataUpdated when the player moves it, and the link writes the config entry
// through the Settings module (SettingsHub.PlayerSet), so the VendO's ConfiguR app and the Mods page show the same value.
// The link never touches the game's linked item, so the LinkedObject page keeps working.
//
// A field is bound to its data the first time it is switched on (its own Awake subscribes it to its slider then), and
// shown again at every refresh with TubeKit's Refreshing flag up, so a refresh is never taken for the player's change.
//
// Game members used (v200596): IMenuLinkableObject (ObjectLabel, DataCount, OnBeforeReadData, GetData, OnDataUpdated) and
// its FloatData and IntArrayData, LinkedObjectMenuField_FloatInt and _FloatIntArray (SetData, private _valueLabel and
// _slider), LinkedObjectMenu_FreeSlider (SetValue, Index), LinkedObjectMenu_FixedSlider (SetIndex, Index),
// SharedUI.ReactiveButton (OnClick).
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.SharedUI;
using TMPro;
using UnityEngine;

namespace TubeKit.Backend
{
    /// <summary>TubeKit's data source for one wrist field: one value, the row's</summary>
    internal sealed class TubeKitWristLink : IMenuLinkableObject
    {
        internal TubeKitWristRow Owner;
        internal IMenuLinkableObject.Data Data;

        public string ObjectLabel => Owner != null && Owner.Row != null ? Owner.Row.Page.Title : "";

        public int DataCount => 1;

        public void OnBeforeReadData() { }

        public IMenuLinkableObject.Data GetData(int index) => Data;

        public void OnDataUpdated(int index)
        {
            if (Owner != null) Owner.FromField();
        }
    }

    /// <summary>on each row's field: binds it, shows the row's value and state, and takes the player's changes</summary>
    internal sealed class TubeKitWristRow : MonoBehaviour
    {
        internal static FieldInfo FloatIntValue, FloatIntSlider, ArrayValue, ArraySlider;

        internal SettingsRow Row;
        internal WristField Kind;
        internal Component Field;          // the game's field component, or the button's ReactiveButton, or the label's text
        internal TMP_Text ValueText;       // the field's value read-out
        internal TMP_Text Text;            // a button's or a label's text
        internal TubeKitWristLink Link;
        internal bool ShownNow = true;     // what SettingsRow.ShownWhen said at the last layout of its page
        bool bound;
        int lastIndex = int.MinValue;
        string want;

        /// <summary>the reflection the rows need: null when it is all there, else what is missing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            const BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance;
            FloatIntValue = typeof(LinkedObjectMenuField_FloatInt).GetField("_valueLabel", f);
            FloatIntSlider = typeof(LinkedObjectMenuField_FloatInt).GetField("_slider", f);
            ArrayValue = typeof(LinkedObjectMenuField_FloatIntArray).GetField("_valueLabel", f);
            ArraySlider = typeof(LinkedObjectMenuField_FloatIntArray).GetField("_slider", f);
            if (FloatIntValue == null) return "LinkedObjectMenuField_FloatInt._valueLabel";
            if (FloatIntSlider == null) return "LinkedObjectMenuField_FloatInt._slider";
            if (ArrayValue == null) return "LinkedObjectMenuField_FloatIntArray._valueLabel";
            if (ArraySlider == null) return "LinkedObjectMenuField_FloatIntArray._slider";
            if (typeof(LinkedObjectMenu_FreeSlider).GetMethod("SetValue") == null) return "LinkedObjectMenu_FreeSlider.SetValue";
            if (typeof(LinkedObjectMenu_FixedSlider).GetMethod("SetIndex") == null) return "LinkedObjectMenu_FixedSlider.SetIndex";
            _ = typeof(IMenuLinkableObject.FloatData);
            _ = typeof(IMenuLinkableObject.IntArrayData);
            _ = new TubeKitWristLink();
            return null;
        }

        /// <summary>the row's index as the Settings module reads it from its entry</summary>
        int Current => SettingsHub.SafeIndex(Row);

        bool Locked => Row != null && Row.IsLockedHere();

        void OnEnable() => BindNow();

        /// <summary>binds the field now (it is shown, or was added to a page that is shown). A failure is one line</summary>
        internal void BindNow()
        {
            try { Bind(); }
            catch (Exception e) { Report(e); }
        }

        void Report(Exception e)
        {
            var log = Row?.Page.Mod.Log;
            if (log == null) return;
            log.WarningOnce("tubekit-wrist-row:" + Row.Page.Key + ":" + Row.Label,
                $"The settings row \"{Row.Label}\" could not be shown on the wrist menu ({e.GetType().Name}: {e.Message}). Its setting is on the VendO and the Mods page.");
            log.Debug(e.ToString());
        }

        /// <summary>gives the field its data, once, when it is first switched on</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Bind()
        {
            if (bound || Row == null) return;
            bound = true;
            bool was = SettingsHub.Refreshing;
            SettingsHub.Refreshing = true;
            try
            {
                switch (Kind)
                {
                    case WristField.Options:
                    {
                        var data = new IMenuLinkableObject.IntArrayData { Name = Row.Label };
                        string[] labels = Row.Look == RowLook.Toggle ? new[] { Row.OffText, Row.OnText } : (Row.Labels ?? new[] { "" });
                        data.Values = new int[labels.Length];
                        for (int i = 0; i < labels.Length; i++) data.Values[i] = i;
                        data.ValueLabels = labels;
                        data.Index = WristMenuRules.ClampIndex(Current, labels.Length - 1);
                        Link.Data = data;
                        ((LinkedObjectMenuField_FloatIntArray)Field).SetData(Link, 0, data);
                        break;
                    }
                    case WristField.Steps:
                    {
                        // whole steps: a value of 1 a step, so the field's index is the row's index
                        var data = new IMenuLinkableObject.FloatData { Name = Row.Label, Increment = 1f, FormatString = "F0", LimitRange = true,
                                                                       Range = new Vector2(0f, System.Math.Max(0, Row.Count)) };
                        data.Value = WristMenuRules.ClampIndex(Current, Row.Count);
                        Link.Data = data;
                        ((LinkedObjectMenuField_FloatInt)Field).SetData(Link, 0, data);
                        break;
                    }
                }
                lastIndex = int.MinValue;
                Show();
            }
            finally { SettingsHub.Refreshing = was; }
        }

        /// <summary>the field moved: the player's change, unless TubeKit itself set it</summary>
        internal void FromField()
        {
            if (SettingsHub.Refreshing || Row == null) return;
            int index = FieldIndex();
            Safe.Run(Row.Page.Mod.Log, $"the settings row \"{Row.Label}\" on the wrist menu", () =>
            {
                int clamped = WristMenuRules.ClampIndex(index, Kind == WristField.Options ? OptionCount() - 1 : Row.Count);
                // a dimmed or locked row ignores the pointer already. A change that still arrives (from code) is undone
                if (!Row.IsEnabledNow() || clamped != index)
                {
                    if (Row.IsEnabledNow() && clamped != index) SettingsHub.PlayerSet(Row, clamped);
                    Refresh();
                    return;
                }
                SettingsHub.PlayerSet(Row, index);
            });
        }

        int OptionCount() => Link?.Data is IMenuLinkableObject.IntArrayData a && a.Values != null ? a.Values.Length : 1;

        /// <summary>the index the field holds now</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal int FieldIndex()
        {
            switch (Link?.Data)
            {
                case IMenuLinkableObject.IntArrayData a: return a.Index;
                case IMenuLinkableObject.FloatData f: return Mathf.RoundToInt(f.Value);
            }
            return Current;
        }

        /// <summary>a button row was pressed</summary>
        internal void Pressed()
        {
            if (SettingsHub.Refreshing || Row == null || !Row.IsEnabledNow()) return;
            SettingsHub.PlayerPressed(Row);
        }

        /// <summary>shows the entry's value and the row's state again</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Refresh()
        {
            if (Row == null) return;
            bool was = SettingsHub.Refreshing;
            SettingsHub.Refreshing = true;
            try
            {
                if (bound)
                {
                    int index = Current;
                    switch (Link?.Data)
                    {
                        case IMenuLinkableObject.IntArrayData a:
                        {
                            int i = WristMenuRules.ClampIndex(index, OptionCount() - 1);
                            a.Index = i;
                            var slider = ArraySlider.GetValue(Field) as LinkedObjectMenu_FixedSlider;
                            if (slider != null && slider.Index != i) slider.SetIndex(i, true);
                            break;
                        }
                        case IMenuLinkableObject.FloatData f:
                        {
                            int i = WristMenuRules.ClampIndex(index, Row.Count);
                            f.Value = i;
                            var slider = FloatIntSlider.GetValue(Field) as LinkedObjectMenu_FreeSlider;
                            if (slider != null && Mathf.RoundToInt(slider.Index) != i) slider.SetValue(i);
                            break;
                        }
                    }
                    lastIndex = int.MinValue;
                }
                Show();
            }
            finally { SettingsHub.Refreshing = was; }
        }

        /// <summary>the look: dimmed when it does not apply, the reason on a locked row</summary>
        void Show()
        {
            ConfiguRMenus.Dim(this, Row.IsEnabledNow());
            if (Kind == WristField.Button && Text != null)
                Text.text = Locked ? Row.Label + "\n<size=70%>" + WristMenuRules.LockedText + "</size>" : Row.Label;
            LateUpdate();
        }

        /// <summary>what the row shows now, as the player reads it</summary>
        internal string Shown()
        {
            switch (Kind)
            {
                case WristField.Options:
                case WristField.Steps:
                    if (Locked) return WristMenuRules.LockedText;
                    return ValueText != null ? ValueText.text : null;
                default:
                    return Text != null ? Text.text : null;
            }
        }

        // the read-out: the row's own text for a step (the field writes the number), the reason for a locked row. The
        // field writes its read-out after each change, so it is checked after every frame's updates
        void LateUpdate()
        {
            if (Row == null || ValueText == null || !bound) return;
            if (Locked) want = WristMenuRules.LockedText;
            else if (Kind == WristField.Steps)
            {
                int i = FieldIndex();
                if (i != lastIndex || want == WristMenuRules.LockedText)
                {
                    lastIndex = i;
                    want = SettingsHub.SafeText(Row, WristMenuRules.ClampIndex(i, Row.Count));
                }
            }
            else if (Link?.Data is IMenuLinkableObject.IntArrayData a && a.ValueLabels != null && a.ValueLabels.Length > 0)
                want = a.ValueLabels[WristMenuRules.ClampIndex(a.Index, a.ValueLabels.Length - 1)];
            else return;
            if (!string.Equals(ValueText.text, want, StringComparison.Ordinal)) ValueText.text = want;
        }

        /// <summary>sets the field to an index as the player's drag or press does: its own change event writes the entry</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal string SetIndex(int index)
        {
            Bind();
            switch (Kind)
            {
                case WristField.Options:
                {
                    var slider = ArraySlider.GetValue(Field) as LinkedObjectMenu_FixedSlider;
                    if (slider == null) return "the field has no slider";
                    slider.SetIndex(index, false);
                    return null;
                }
                case WristField.Steps:
                {
                    var slider = FloatIntSlider.GetValue(Field) as LinkedObjectMenu_FreeSlider;
                    if (slider == null) return "the field has no slider";
                    slider.SetValue(index, true);
                    return null;
                }
                case WristField.Button:
                {
                    var b = Field as ReactiveButton;
                    if (b == null) return "the button has no ReactiveButton";
                    b.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                    return null;
                }
            }
            return "a label takes no value";
        }

        internal bool Bound => bound;
    }
}
