// A stage's loot and enemies blocks made in code (StageLoot, StageEnemies), written as campaigns.json writes them, so
// CampaignStageFile reads them with the file's rules and messages (CampaignRules.CheckShape). Game-free: the offline test
// compiles it with CampaignStageTypes.cs.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace TubeKit.Backend
{
    /// <summary>
    /// A stage's blocks made in code, written as campaigns.json writes them. A value the file cannot hold (a number that
    /// is not finite, a null in a list) is written so that the reader names the mistake
    /// </summary>
    internal static class StageJson
    {
        internal static string PresetWord(LootPreset p) => (int)p >= 0 && (int)p < CampaignStageFile.Presets.Length ? CampaignStageFile.Presets[(int)p] : "?";

        sealed class W
        {
            readonly StringBuilder sb = new StringBuilder("{");
            bool first = true;

            void Key(string k)
            {
                if (!first) sb.Append(',');
                first = false;
                Text(sb, k);
                sb.Append(':');
            }

            internal W Raw(string k, string json) { Key(k); sb.Append(json); return this; }
            internal W Str(string k, string v) { if (v != null) { Key(k); Text(sb, v); } return this; }
            internal W Num(string k, double? v) { if (v.HasValue) Raw(k, Number(v.Value)); return this; }
            internal W Int(string k, int? v) { if (v.HasValue) Raw(k, v.Value.ToString(CultureInfo.InvariantCulture)); return this; }
            internal W Bool(string k, bool? v) { if (v.HasValue) Raw(k, v.Value ? "true" : "false"); return this; }
            internal bool Empty => first;
            public override string ToString() => sb.ToString() + "}";
        }

        static void Text(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
        }

        static string Number(double d) => double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("R", CultureInfo.InvariantCulture);

        static string Words(IList<string> places)
        {
            if (places == null || places.Count == 0) return null;
            var sb = new StringBuilder("[");
            for (int i = 0; i < places.Count; i++)
            {
                if (i > 0) sb.Append(',');
                if (places[i] == null) sb.Append("null"); else Text(sb, places[i]);
            }
            return sb.Append(']').ToString();
        }

        static string Picks(IList<WeightedId> list)
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(',');
                var p = list[i];
                sb.Append(p == null ? "null" : new W().Str("id", p.Id).Num("weight", p.Weight).ToString());
            }
            return sb.Append(']').ToString();
        }

        internal static string Loot(StageLoot l)
        {
            var w = new W();
            w.Str("base", l.FromGame ? CampaignStageFile.BaseGame : CampaignStageFile.BaseNone);
            var b = new W().Int("total", l.TotalBudget).Int("perRoll", l.PerRollBudget).Num("totalTimes", l.TotalBudgetTimes).Num("perRollTimes", l.PerRollBudgetTimes);
            if (!b.Empty) w.Raw("budget", b.ToString());
            if (!l.WeatherLoot) w.Bool("weather", false);
            if (l.Presets.Count > 0) w.Raw("presets", Words(l.Presets.Select(PresetWord).ToList()));
            foreach (var (key, list) in new[] { ("remove", l.Remove), ("weights", l.Weights) })
            {
                if (list.Count == 0) continue;
                w.Raw(key, "[" + string.Join(",", list.Select(r => r == null ? "null" : Rule(r, key == "weights"))) + "]");
            }
            if (l.Add.Count > 0) w.Raw("add", "[" + string.Join(",", l.Add.Select(a => a == null ? "null" : Entry(a))) + "]");
            return w.ToString();
        }

        static string Rule(LootRule r, bool weighted)
        {
            var w = new W();
            var places = Words(r.Places);
            if (places != null) w.Raw("place", places);
            w.Str("loot", r.Loot).Str("items", r.ItemSource);
            if (weighted) w.Num("weight", r.Weight);
            else if (r.Weight.HasValue) w.Num("weight", r.Weight);
            return w.ToString();
        }

        static string Entry(LootEntry a)
        {
            var w = new W();
            var places = Words(a.Places);
            if (places != null) w.Raw("place", places);
            if (a.Weight != 1) w.Num("weight", a.Weight);
            if (a.BudgetTimes != 1) w.Num("budgetTimes", a.BudgetTimes);
            w.Str("item", a.Item).Str("loot", a.Loot);
            if (a.Items.Count > 0 && a.ItemSource != null) w.Raw("items", "{" + "\"list\":" + Picks(a.Items) + "}");
            else if (a.Items.Count > 0) w.Raw("items", Picks(a.Items));
            else w.Str("items", a.ItemSource);
            return w.ToString();
        }

        internal static string Enemies(StageEnemies e)
        {
            var w = new W();
            var r = new W().Num("chance", e.RoomChance);
            if (e.RoomEncounters.Count > 0) r.Raw("encounters", Picks(e.RoomEncounters));
            if (!r.Empty) w.Raw("rooms", r.ToString());
            var h = new W().Num("density", e.HallDensity).Int("min", e.HallMin).Int("max", e.HallMax);
            if (e.HallEncounters.Count > 0) h.Raw("encounters", Picks(e.HallEncounters));
            if (!h.Empty) w.Raw("halls", h.ToString());
            w.Num("countTimes", e.CountTimes);
            if (e.Replace.Count > 0)
                w.Raw("replace", "[" + string.Join(",", e.Replace.Select(s => s == null ? "null" : new W().Str("from", s.From).Raw("to", Picks(s.To)).ToString())) + "]");
            w.Bool("civilians", e.Civilians).Bool("boss", e.Boss);
            var a = new W().Str("pool", e.AlertPool).Int("first", e.AlertFirst);
            if (!a.Empty) w.Raw("alert", a.ToString());
            w.Bool("repopulate", e.Repopulate);
            return w.ToString();
        }
    }
}
