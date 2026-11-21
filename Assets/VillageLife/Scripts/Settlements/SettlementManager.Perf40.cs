using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 40 (report «гра лагає сильно»: a 0.8-3 s frame once every game hour, 1.5-8 s once a day): the hourly and
    /// the daily work of the villages is timed part by part. When an hour (or a day) takes more than SlowMs, one line
    /// «ПОВІЛЬНО» goes into the session log with the slowest parts and the village each one ran for, so the next bug
    /// report shows exactly what to speed up.
    /// </summary>
    public sealed partial class SettlementManager
    {
        const double SlowMs40 = 40.0;
        readonly System.Diagnostics.Stopwatch _watch40 = new System.Diagnostics.Stopwatch();
        readonly Dictionary<string, double> _slow40 = new Dictionary<string, double>();
        readonly Dictionary<string, KeyValuePair<string, double>> _slowWorst40 = new Dictionary<string, KeyValuePair<string, double>>();
        readonly List<KeyValuePair<string, double>> _slowSort40 = new List<KeyValuePair<string, double>>();

        void BeginSlow40()
        {
            _slow40.Clear();
            _slowWorst40.Clear();
            _watch40.Restart();
        }

        void T40(string part, string village, Action work)
        {
            double t0 = _watch40.Elapsed.TotalMilliseconds;
            work();
            double ms = _watch40.Elapsed.TotalMilliseconds - t0;
            _slow40.TryGetValue(part, out double sum);
            _slow40[part] = sum + ms;
            if (village != null && (!_slowWorst40.TryGetValue(part, out var w) || ms > w.Value)) _slowWorst40[part] = new KeyValuePair<string, double>(village, ms);
        }

        void EndSlow40(string what)
        {
            _watch40.Stop();
            double total = _watch40.Elapsed.TotalMilliseconds;
            if (total < SlowMs40) return;
            _slowSort40.Clear();
            foreach (var kv in _slow40) _slowSort40.Add(kv);
            _slowSort40.Sort((a, b) => b.Value.CompareTo(a.Value));
            var sb = new StringBuilder();
            sb.Append(what).Append(": ").Append(Mathf.RoundToInt((float)total)).Append(" мс; найдовше: ");
            for (int i = 0; i < _slowSort40.Count && i < 5; i++)
            {
                var kv = _slowSort40[i];
                if (i > 0) sb.Append(", ");
                sb.Append(kv.Key).Append(' ').Append(Mathf.RoundToInt((float)kv.Value)).Append(" мс");
                if (_slowWorst40.TryGetValue(kv.Key, out var w)) sb.Append(" (найбільше «").Append(w.Key).Append("» ").Append(Mathf.RoundToInt((float)w.Value)).Append(')');
            }
            VillageLife.UI.DiagnosticsRecorder.Event("ПОВІЛЬНО", sb.ToString());
        }
    }
}
