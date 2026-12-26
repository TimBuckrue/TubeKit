using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>What kind of row it is.</summary>
    public enum SettingsRowKind
    {
        /// <summary>Two buttons, off and on, for a bool entry. The game's own toggle row.</summary>
        Toggle,

        /// <summary>One of a list, for a string, enum, or index entry.</summary>
        Choice,

        /// <summary>A number between a minimum and a maximum, for a float or int entry.</summary>
        Slider,

        /// <summary>A button that runs an action. It stores nothing.</summary>
        Button,

        /// <summary>A line of text. It stores nothing.</summary>
        Label,
    }

    /// <summary>How a choice row shows its options.</summary>
    public enum ChoiceStyle
    {
        /// <summary><see cref="Labels"/> for up to 4 options, <see cref="Steps"/> for more.</summary>
        Auto,

        /// <summary>Every option's name under the slider, as the game's own few-option rows. Up to about 5 fit.</summary>
        Labels,

        /// <summary>A slider in steps, with the chosen option's name above it. For long lists.</summary>
        Steps,

        /// <summary>
        /// Exactly two options as the game's toggle row: the first option's text on the off button, the second's on the
        /// on button. Any other count falls back to <see cref="Auto"/>.
        /// </summary>
        Toggle,
    }

    /// <summary>Where a settings row can be changed. A row can name several places at once.</summary>
    /// <remarks>Join places with the or operator: <c>SettingsPlaces.Hub | SettingsPlaces.Sandbox</c>.</remarks>
    [Flags]
    public enum SettingsPlaces
    {
        /// <summary>The Hub.</summary>
        Hub = WristMenuRules.Hub,

        /// <summary>Sandbox levels, the mods' own levels among them, and challenge ranges.</summary>
        Sandbox = WristMenuRules.Sandbox,

        /// <summary>Facility runs, free play among them.</summary>
        Facility = WristMenuRules.Facility,

        /// <summary>Every place. The default.</summary>
        Everywhere = WristMenuRules.Everywhere,
    }

    /// <summary>Options for a slider row. All are optional.</summary>
    /// <example>
    /// A volume from 0 to 2 in steps of 0.05, shown as a percentage:
    /// <code>
    /// page.Slider(volume, "Volume", new SliderOptions { Min = 0, Max = 2, Step = 0.05f, Format = v => (v * 100).ToString("0") + " %" });
    /// </code>
    /// </example>
    public sealed class SliderOptions
    {
        /// <summary>The lowest value. Null means the entry's <c>AcceptableValueRange</c> minimum, else 0.</summary>
        public float? Min { get; set; }

        /// <summary>The highest value. Null means the entry's <c>AcceptableValueRange</c> maximum, else 1 for a float and 100 for an int.</summary>
        public float? Max { get; set; }

        /// <summary>
        /// The step between values. 0 means 1 for an int entry, and 1/100 of the range for a float entry. The value the
        /// row stores is always a whole number of steps above <see cref="Min"/>. When the range is not a whole number of
        /// steps, the last step is the highest one below <see cref="Max"/>.
        /// </summary>
        public float Step { get; set; }

        /// <summary>
        /// The text shown above the slider for a value. Null means the number with as many decimals as the step needs. An
        /// exception is logged once and the number is shown.
        /// </summary>
        public Func<float, string> Format { get; set; }
    }

    /// <summary>
    /// One page of a mod in ConfiguR. Make it with <see cref="ModSettings.AddPage"/>, then add rows in the order they
    /// should show.
    /// </summary>
    /// <remarks>
    /// Each row is bound to an entry of the mod's BepInEx config. The row writes <c>entry.Value</c>, and BepInEx then
    /// raises the entry's <c>SettingChanged</c> and saves the file. A change of the entry from anywhere else shows in the
    /// row at the next frame. Rows added after the page is shown appear at once.
    /// </remarks>
    /// <example>
    /// One row of every kind:
    /// <code>
    /// var page = mod.Settings.AddPage("My Mod");
    /// page.Toggle(Config.Bind("General", "Enabled", true, "The mod is on."), "Enabled");
    /// page.Choice(Config.Bind("General", "Quality", "Medium", new ConfigDescription("How it looks.",
    ///     new AcceptableValueList&lt;string&gt;("Low", "Medium", "High"))), "Quality");
    /// page.Choice(Config.Bind("General", "Mode", MyMode.Fast, "How it runs."), "Mode");   // an enum
    /// page.Slider(Config.Bind("General", "Volume", 0.7f, new ConfigDescription("How loud.",
    ///     new AcceptableValueRange&lt;float&gt;(0f, 1f))), "Volume");
    /// page.Button("Reset", () =&gt; Config.Reload());
    /// var shadows = page.Toggle(Config.Bind("Graphics", "Shadows", true, "Sun shadows."), "Shadows");
    /// shadows.EnabledWhen = () =&gt; myShaders.IsAvailable;   // dimmed while the shaders are missing
    /// page.Label("Changes apply at once.");
    /// </code>
    /// </example>
    public sealed class SettingsPage
    {
        readonly List<SettingsRow> rows = new List<SettingsRow>();

        internal SettingsPage(TubeMod mod, string requestedKey, string key, string title, int order, bool onWristMenu = true, bool onConfiguR = false)
        {
            Mod = mod;
            RequestedKey = requestedKey;
            Key = key;
            Title = title;
            Order = order;
            OnWristMenu = onWristMenu;
            OnConfiguR = onConfiguR;
            Seq = SettingsHub.NextSeq();
            var f = TubeFeatures.Settings;
            if (mod.Status.State == FeatureState.Off) Status = new Feature("settings page " + title, FeatureState.Off, mod.Status.Reason);
            else if (f.IsAvailable) Status = new Feature("settings page " + title, FeatureState.Available);
            else Status = new Feature("settings page " + title, FeatureState.Unavailable, f.Reason);
        }

        /// <summary>the key the mod asked for, before a clash with another mod's page changed it</summary>
        internal string RequestedKey { get; }

        /// <summary>the place among every mod's pages in the order they were added</summary>
        internal long Seq { get; }

        internal IList<SettingsRow> RowList
        {
            get { lock (rows) return rows.ToArray(); }
        }

        /// <summary>The mod the page belongs to.</summary>
        public TubeMod Mod { get; }

        /// <summary>The page's key in ConfiguR.</summary>
        public string Key { get; }

        /// <summary>The tab's text.</summary>
        public string Title { get; }

        /// <summary>The page's place among the mods' pages (<see cref="SettingsPageOptions.Order"/>).</summary>
        public int Order { get; }

        /// <summary>
        /// True when the page is also listed on the wrist menu's RETUBED tab (<see cref="SettingsPageOptions.OnWristMenu"/>).
        /// </summary>
        public bool OnWristMenu { get; }

        /// <summary>
        /// True when the page asked to be a tab in ConfiguR (<see cref="SettingsPageOptions.OnConfiguR"/>). A page that
        /// did not ask still shows there while the wrist cannot show it, and when a VendO button opens it.
        /// </summary>
        public bool OnConfiguR { get; }

        /// <summary>a VendO button opens the page (VendoButtonAction.OpenSettings): it is in ConfiguR whatever OnConfiguR says</summary>
        internal bool VendoOpens { get; private set; }

        /// <summary>a VendO button names the page: from then on it is in ConfiguR, in the apps open now too</summary>
        internal void OpenedByVendo()
        {
            if (VendoOpens) return;
            VendoOpens = true;
            SettingsHub.ConfiguRWantedChanged();
        }

        /// <summary>
        /// How many wrist menus show the page now (one per wrist menu that opened in this scene). Read it on the main
        /// thread. Elsewhere it is 0.
        /// </summary>
        public int ShownOnWrist => SettingsHub.ShownOnWrist(this);

        /// <summary>
        /// Available while the game can show the page. Unavailable, with the reason, when this RETUBED has no page hook or
        /// a row could not be built. Off when the mod was turned off.
        /// </summary>
        public Feature Status { get; }

        /// <summary>The rows, in the order they were added.</summary>
        public IReadOnlyList<SettingsRow> Rows
        {
            get { lock (rows) return rows.ToArray(); }
        }

        /// <summary>
        /// How many ConfiguR apps show the page now (one per VendO whose ConfiguR app was opened in this scene). Read it
        /// on the main thread. Elsewhere it is 0.
        /// </summary>
        public int ShownIn => SettingsHub.ShownIn(this);

        SettingsRow Add(SettingsRow r)
        {
            lock (rows) rows.Add(r);
            SettingsHub.RowAdded(r);
            return r;
        }

        static string LabelOf(ConfigEntryBase entry, string label) => label ?? entry?.Definition.Key ?? "";

        static void Need(ConfigEntryBase entry, string what)
        {
            if (entry == null) throw new ArgumentNullException("entry", what + " needs a config entry. Bind it first with Config.Bind.");
        }

        static string[] Shown(IList<string> options, IList<string> shownAs, Func<string, string> label = null)
        {
            var a = new string[options.Count];
            for (int i = 0; i < a.Length; i++)
                a[i] = shownAs != null && i < shownAs.Count && shownAs[i] != null ? shownAs[i] : (label != null ? label(options[i]) : options[i] ?? "");
            return a;
        }

        /// <summary>a choice row that reads and writes its entry through get and set, by the index of the option shown</summary>
        internal SettingsRow ChoiceRow(ConfigEntryBase entry, string label, string[] labels, ChoiceStyle style, Func<int> get, Func<int, bool> set)
        {
            var look = SettingsRules.ChoiceLook((int)style, labels.Length);
            var r = new SettingsRow(this, SettingsRowKind.Choice, label, entry)
            {
                Look = look,
                Labels = labels,
                Count = labels.Length - 1,
                GetIndex = get,
                SetIndex = set,
                Drag = look == RowLook.Steps,
            };
            if (look == RowLook.Toggle)
            {
                r.OffText = labels[0];
                r.OnText = labels[1];
            }
            r.TextOf = i => labels[Math.Max(0, Math.Min(labels.Length - 1, i))];
            return Add(r);
        }

        void NoOptions(string label)
        {
            Mod.Log.WarningOnce("tubekit-settings-nooptions:" + Key + ":" + label,
                $"The settings row \"{label}\" has no options to choose from. It shows the value it has. Give it options or an AcceptableValueList.");
        }

        /// <summary>
        /// A row with two buttons, off and on, as the game's own bool settings. The player's choice is written to the
        /// entry at once.
        /// </summary>
        /// <param name="entry">A bool entry of the mod's config.</param>
        /// <param name="label">The row's text. Null means the entry's key.</param>
        /// <param name="offText">The off button's text.</param>
        /// <param name="onText">The on button's text.</param>
        /// <exception cref="ArgumentNullException">The entry is null.</exception>
        /// <example>
        /// <code>
        /// var on = Config.Bind("General", "Enabled", true, "Scopes are never pulled to the eye.");
        /// mod.Settings.AddPage("No Eye Relief").Toggle(on, "No Eye Relief");
        /// </code>
        /// </example>
        /// <returns>The row. Never null.</returns>
        public SettingsRow Toggle(ConfigEntry<bool> entry, string label = null, string offText = "Off", string onText = "On")
        {
            Need(entry, "A toggle row");
            return Add(new SettingsRow(this, SettingsRowKind.Toggle, LabelOf(entry, label), entry)
            {
                Look = RowLook.Toggle,
                OffText = offText ?? "Off",
                OnText = onText ?? "On",
                Count = 1,
                GetIndex = () => entry.Value ? 1 : 0,
                SetIndex = i =>
                {
                    bool v = i != 0;
                    if (entry.Value == v) return false;
                    entry.Value = v;
                    return true;
                },
            });
        }

        /// <summary>
        /// A row to choose one of a list of strings. The entry stores the option itself.
        /// </summary>
        /// <param name="entry">A string entry of the mod's config.</param>
        /// <param name="label">The row's text. Null means the entry's key.</param>
        /// <param name="options">
        /// The values to choose from. Null means the entry's <c>AcceptableValueList</c>. A value in the file that is not
        /// in the list shows as the first option until the player chooses.
        /// </param>
        /// <param name="shownAs">The text shown for each option, in the same order. Null means the options themselves.</param>
        /// <param name="style">How the options show.</param>
        /// <exception cref="ArgumentNullException">The entry is null.</exception>
        /// <returns>The row. Never null.</returns>
        public SettingsRow Choice(ConfigEntry<string> entry, string label = null, IList<string> options = null, IList<string> shownAs = null, ChoiceStyle style = ChoiceStyle.Auto)
        {
            Need(entry, "A choice row");
            label = LabelOf(entry, label);
            string[] opts = null;
            if (options != null && options.Count > 0)
            {
                opts = new string[options.Count];
                options.CopyTo(opts, 0);
            }
            else if (entry.Description?.AcceptableValues is AcceptableValueList<string> list && list.AcceptableValues != null && list.AcceptableValues.Length > 0)
                opts = (string[])list.AcceptableValues.Clone();
            if (opts == null)
            {
                NoOptions(label);
                opts = new[] { entry.Value ?? "" };
            }
            return ChoiceRow(entry, label, Shown(opts, shownAs), style,
                () => SettingsRules.IndexOrFirst(Array.IndexOf(opts, entry.Value), opts.Length),
                i =>
                {
                    if (i < 0 || i >= opts.Length || entry.Value == opts[i]) return false;
                    entry.Value = opts[i];
                    return true;
                });
        }

        /// <summary>A row to choose one value of an enum. The entry stores the value's name.</summary>
        /// <typeparam name="T">The enum.</typeparam>
        /// <param name="entry">An enum entry of the mod's config.</param>
        /// <param name="label">The row's text. Null means the entry's key.</param>
        /// <param name="shownAs">The text shown for each value, in the enum's order. Null means the names, with underscores as spaces.</param>
        /// <param name="style">How the options show.</param>
        /// <exception cref="ArgumentNullException">The entry is null.</exception>
        /// <returns>The row. Never null.</returns>
        public SettingsRow Choice<T>(ConfigEntry<T> entry, string label = null, IList<string> shownAs = null, ChoiceStyle style = ChoiceStyle.Auto) where T : struct, Enum
        {
            Need(entry, "A choice row");
            label = LabelOf(entry, label);
            var values = (T[])Enum.GetValues(typeof(T));
            var names = new string[values.Length];
            for (int i = 0; i < values.Length; i++) names[i] = values[i].ToString();
            var cmp = EqualityComparer<T>.Default;
            if (values.Length == 0)
            {
                NoOptions(label);
                return ChoiceRow(entry, label, new[] { "" }, style, () => 0, i => false);
            }
            return ChoiceRow(entry, label, Shown(names, shownAs, SettingsRules.EnumLabel), style,
                () => SettingsRules.IndexOrFirst(Array.FindIndex(values, v => cmp.Equals(v, entry.Value)), values.Length),
                i =>
                {
                    if (i < 0 || i >= values.Length || cmp.Equals(entry.Value, values[i])) return false;
                    entry.Value = values[i];
                    return true;
                });
        }

        /// <summary>A row to choose one of a list by its index. The entry stores 0 for the first option.</summary>
        /// <param name="entry">An int entry of the mod's config.</param>
        /// <param name="shownAs">The text shown for each option. Null means the numbers of the entry's
        /// <c>AcceptableValueRange</c>, from 0.</param>
        /// <param name="label">The row's text. Null means the entry's key.</param>
        /// <param name="style">How the options show.</param>
        /// <exception cref="ArgumentNullException">The entry is null.</exception>
        /// <returns>The row. Never null.</returns>
        public SettingsRow Choice(ConfigEntry<int> entry, IList<string> shownAs, string label = null, ChoiceStyle style = ChoiceStyle.Auto)
        {
            Need(entry, "A choice row");
            label = LabelOf(entry, label);
            string[] labels;
            if (shownAs != null && shownAs.Count > 0)
            {
                labels = new string[shownAs.Count];
                for (int i = 0; i < labels.Length; i++) labels[i] = shownAs[i] ?? "";
            }
            else if (entry.Description?.AcceptableValues is AcceptableValueRange<int> range && range.MinValue >= 0 && range.MaxValue >= 0 && range.MaxValue < 1000)
            {
                labels = new string[range.MaxValue + 1];
                for (int i = 0; i < labels.Length; i++) labels[i] = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            else
            {
                NoOptions(label);
                labels = new[] { entry.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) };
                return ChoiceRow(entry, label, labels, style, () => 0, i => false);
            }
            int n = labels.Length;
            return ChoiceRow(entry, label, labels, style,
                () => SettingsRules.IndexOrFirst(entry.Value, n),
                i =>
                {
                    if (i < 0 || i >= n || entry.Value == i) return false;
                    entry.Value = i;
                    return true;
                });
        }

        SettingsRow SliderRow(ConfigEntryBase entry, string label, SliderScale scale, SliderOptions o, Func<double> get, Action<double> set)
        {
            var format = o?.Format;
            return Add(new SettingsRow(this, SettingsRowKind.Slider, LabelOf(entry, label), entry)
            {
                Look = RowLook.Steps,
                Count = scale.Steps,
                Drag = true,
                GetIndex = () => scale.IndexOf(get()),
                SetIndex = i =>
                {
                    double v = scale.ValueAt(i);
                    if (scale.Same(get(), v)) return false;
                    set(v);
                    return true;
                },
                TextOf = i => format != null ? format((float)scale.ValueAt(i)) : scale.Text(scale.ValueAt(i)),
                NumberText = i => scale.Text(scale.ValueAt(i)),
            });
        }

        /// <summary>
        /// A slider for a number. While the player drags, the entry follows at once and the file is saved half a second
        /// after the last change.
        /// </summary>
        /// <param name="entry">A float entry of the mod's config.</param>
        /// <param name="label">The row's text. Null means the entry's key.</param>
        /// <param name="options">Range, step, and format. Null means the defaults.</param>
        /// <exception cref="ArgumentNullException">The entry is null.</exception>
        /// <returns>The row. Never null.</returns>
        public SettingsRow Slider(ConfigEntry<float> entry, string label = null, SliderOptions options = null)
        {
            Need(entry, "A slider row");
            var range = entry.Description?.AcceptableValues as AcceptableValueRange<float>;
            var scale = SliderScale.For(options?.Min, options?.Max, options?.Step ?? 0f, range?.MinValue, range?.MaxValue, false);
            return SliderRow(entry, label, scale, options, () => entry.Value, v => entry.Value = (float)v);
        }

        /// <summary>A slider for a whole number, as <see cref="Slider(ConfigEntry{float}, string, SliderOptions)"/>.</summary>
        /// <param name="entry">An int entry of the mod's config.</param>
        /// <param name="label">The row's text. Null means the entry's key.</param>
        /// <param name="options">Range, step, and format. Null means the defaults.</param>
        /// <exception cref="ArgumentNullException">The entry is null.</exception>
        /// <returns>The row. Never null.</returns>
        public SettingsRow Slider(ConfigEntry<int> entry, string label = null, SliderOptions options = null)
        {
            Need(entry, "A slider row");
            var range = entry.Description?.AcceptableValues as AcceptableValueRange<int>;
            var scale = SliderScale.For(options?.Min, options?.Max, options?.Step ?? 0f, range?.MinValue, range?.MaxValue, true);
            return SliderRow(entry, label, scale, options, () => entry.Value, v => entry.Value = (int)Math.Round(v));
        }

        /// <summary>A button row, as the game's own "Calibrate Height". It stores nothing.</summary>
        /// <param name="label">The button's text.</param>
        /// <param name="onPress">Runs on the main thread when the player presses it. An exception is logged. Then the
        /// row's <see cref="SettingsRow.Changed"/> is raised and the page refreshed.</param>
        /// <returns>The row. Never null.</returns>
        public SettingsRow Button(string label, Action onPress)
            => Add(new SettingsRow(this, SettingsRowKind.Button, label ?? "", null) { Look = RowLook.Button, Press = onPress });

        /// <summary>
        /// A row of text, such as a note under the rows. It has the game's button row look with no reaction to the
        /// pointer.
        /// </summary>
        /// <param name="text">The text. One short line fits.</param>
        /// <returns>The row. Never null.</returns>
        public SettingsRow Label(string text)
            => Add(new SettingsRow(this, SettingsRowKind.Label, text ?? "", null) { Look = RowLook.Label });

        /// <summary>
        /// Shows every row's value and enabled state again. TubeKit does this by itself after any entry of the page
        /// changes. Call it after something an <see cref="SettingsRow.EnabledWhen"/> reads changed. On the main thread it
        /// takes effect at once, elsewhere at the next frame.
        /// </summary>
        public void Refresh()
        {
            if (TubeGame.IsMainThread) SettingsHub.RefreshNow(p => p == this);
            else SettingsHub.RequestRefresh(this);
        }
    }

    /// <summary>One row of a <see cref="SettingsPage"/>.</summary>
    public sealed class SettingsRow
    {
        bool enabled = true;

        internal SettingsRow(SettingsPage page, SettingsRowKind kind, string label, ConfigEntryBase entry)
        {
            Page = page;
            Kind = kind;
            Label = label;
            Entry = entry;
        }

        // what the backend builds and how the row reads and writes its entry, all as an index of the widget
        internal RowLook Look;
        internal string OffText = "Off", OnText = "On";
        internal string[] Labels;
        internal int Count;
        internal Func<int> GetIndex;
        internal Func<int, bool> SetIndex;
        internal Func<int, string> TextOf;
        internal Func<int, string> NumberText;
        internal Action Press;
        internal bool Drag;

        /// <summary>The page the row is on.</summary>
        public SettingsPage Page { get; }

        /// <summary>The kind of row.</summary>
        public SettingsRowKind Kind { get; }

        /// <summary>The row's text.</summary>
        public string Label { get; }

        /// <summary>The config entry the row shows, or null for a button or a label.</summary>
        public ConfigEntryBase Entry { get; }

        /// <summary>
        /// False shows the row dimmed and ignores the pointer, as RETUBED's own rows that do not apply. True by default.
        /// Setting it refreshes the row.
        /// </summary>
        public bool Enabled
        {
            get => enabled;
            set
            {
                if (enabled == value) return;
                enabled = value;
                Page.Refresh();
            }
        }

        /// <summary>
        /// When set, the row is enabled only while this returns true. It is read on every refresh, after
        /// <see cref="Enabled"/>. An exception counts as false and is logged once.
        /// </summary>
        /// <example>
        /// <code>
        /// row.EnabledWhen = () =&gt; myShaderBundle.Status.IsAvailable;
        /// myShaderBundle.Status.Changed += _ =&gt; row.Page.Refresh();
        /// </code>
        /// </example>
        public Func<bool> EnabledWhen { get; set; }

        /// <summary>
        /// Where the player can change the row. Default <see cref="SettingsPlaces.Everywhere"/>: settings can be tweaked
        /// mid-run, on the wrist menu and on a Facility VendO's ConfiguR app. Elsewhere the row shows dimmed and ignores
        /// the pointer, and on the wrist menu it says why ("Not during a run"). The value stays as it is. Setting it
        /// refreshes the row.
        /// </summary>
        /// <example>
        /// A setting that would change a run's balance, locked during runs:
        /// <code>
        /// row.AllowedIn = SettingsPlaces.Hub | SettingsPlaces.Sandbox;
        /// </code>
        /// </example>
        public SettingsPlaces AllowedIn
        {
            get => allowedIn;
            set
            {
                if (allowedIn == value) return;
                allowedIn = value;
                Page.Refresh();
            }
        }

        SettingsPlaces allowedIn = SettingsPlaces.Everywhere;

        /// <summary>the row cannot be changed in the place the player is in now (AllowedIn)</summary>
        internal bool IsLockedHere() => WristMenuRules.Locked((int)allowedIn, Places.Now());

        /// <summary>
        /// Raised on the main thread after the player changed the row (or pressed the button), after the entry has the new
        /// value. Changes made in code raise the entry's own <c>SettingChanged</c>, not this. A handler that throws is
        /// logged in the mod's log.
        /// </summary>
        public event Action<SettingsRow> Changed;

        internal void RaiseChanged()
        {
            var h = Changed;
            if (h == null) return;
            foreach (Action<SettingsRow> d in h.GetInvocationList())
                Safe.Run(Page.Mod.Log, $"a Changed handler of the settings row \"{Label}\"", () => d(this));
        }

        /// <summary>
        /// When set, the row shows only while this returns true. It is read on every refresh, as
        /// <see cref="EnabledWhen"/> is. A hidden row takes no room on the wrist: the rows under it move up. An exception
        /// counts as shown and is logged once. In ConfiguR the row hides too, on a RETUBED whose ConfiguR lets TubeKit
        /// hide a row. Elsewhere it shows.
        /// </summary>
        /// <example>
        /// A line shown only while a setting waits for a restart:
        /// <code>
        /// var note = page.Label("Restart the game to apply");
        /// note.ShownWhen = () =&gt; Quality.Value != qualityAtStart;
        /// </code>
        /// </example>
        public Func<bool> ShownWhen
        {
            get => shownWhen;
            set
            {
                if (shownWhen == value) return;
                shownWhen = value;
                Page.Refresh();
            }
        }

        Func<bool> shownWhen;

        /// <summary>in ConfiguR: ShownWhen says yes, or it is not set, or this game build cannot hide a row there</summary>
        internal bool IsShownNow() => !ConfiguRMenus.ShownWhenWorks || ShownWhenSays();

        /// <summary>on the wrist, which hides rows itself: ShownWhen says yes, or it is not set</summary>
        internal bool ShownWhenSays()
        {
            var when = shownWhen;
            if (when == null) return true;
            try { return when(); }
            catch (Exception e)
            {
                Page.Mod.Log.WarningOnce("tubekit-settings-shownwhen:" + Page.Key + ":" + Label,
                    $"The ShownWhen of the settings row \"{Label}\" failed ({e.GetType().Name}: {e.Message}). The row shows.");
                return true;
            }
        }

        /// <summary>Enabled, allowed in this place, and EnabledWhen says yes</summary>
        internal bool IsEnabledNow()
        {
            if (!enabled || IsLockedHere()) return false;
            var when = EnabledWhen;
            if (when == null) return true;
            try { return when(); }
            catch (Exception e)
            {
                Page.Mod.Log.WarningOnce("tubekit-settings-enabledwhen:" + Page.Key + ":" + Label,
                    $"The EnabledWhen of the settings row \"{Label}\" failed ({e.GetType().Name}: {e.Message}). The row is dimmed.");
                return false;
            }
        }
    }
}
