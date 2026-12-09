using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Sits in front of the real analytics kit. Until the age answer and consent are
    /// known, events are only held in memory: nothing is sent and the kit is not even
    /// started. Open(true) starts the kit and sends the held events; Open(false)
    /// throws them away and drops everything after that.
    /// </summary>
    public sealed class GatedAnalytics : IAnalyticsService
    {
        public enum GateState { Pending, Allowed, Denied }

        struct Held { public string name; public Dictionary<string, object> parameters; }

        const int MaxHeld = 1000;
        readonly IAnalyticsService inner;
        readonly List<Held> held = new List<Held>();

        public GateState State { get; private set; }
        public int HeldCount { get { return held.Count; } }

        public GatedAnalytics(IAnalyticsService inner)
        {
            this.inner = inner;
            State = GateState.Pending;
        }

        /// <summary>Not used directly: call Open once privacy choices are known.</summary>
        public void Initialize(string userId) { Open(true, userId); }

        public void Open(bool allowed, string userId)
        {
            if (allowed)
            {
                bool wasAllowed = State == GateState.Allowed;
                State = GateState.Allowed;
                if (!wasAllowed) inner.Initialize(userId);
                for (int i = 0; i < held.Count; i++) inner.Track(held[i].name, held[i].parameters);
                held.Clear();
                inner.Flush();
            }
            else
            {
                State = GateState.Denied;
                held.Clear();
            }
        }

        public void Track(string eventName, Dictionary<string, object> parameters)
        {
            if (State == GateState.Denied) return;
            if (parameters == null) parameters = new Dictionary<string, object>();
            parameters["client_time"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            if (State == GateState.Allowed) { inner.Track(eventName, parameters); return; }
            if (held.Count >= MaxHeld) held.RemoveAt(0);
            held.Add(new Held { name = eventName, parameters = parameters });
        }

        public void Flush() { if (State == GateState.Allowed) inner.Flush(); }
    }

    /// <summary>Mock analytics: writes each event to the console and to analytics_log.jsonl.</summary>
    public sealed class MockAnalyticsService : IAnalyticsService
    {
        readonly List<string> history = new List<string>();
        readonly StringBuilder pending = new StringBuilder();
        string userId = "";
        string logPath;

        public bool IsInitialized { get; private set; }
        public IList<string> History { get { return history; } }
        public bool LogToConsole = true;

        public void Initialize(string userId)
        {
            this.userId = userId ?? "";
            IsInitialized = true;
            try { logPath = Path.Combine(Application.persistentDataPath, "analytics_log.jsonl"); }
            catch (Exception) { logPath = null; }
        }

        public void Track(string eventName, Dictionary<string, object> parameters)
        {
            if (!IsInitialized) return; // a real kit would also refuse events before it is started
            string line = ToJsonLine(eventName, userId, parameters);
            history.Add(line);
            if (history.Count > 300) history.RemoveAt(0);
            pending.AppendLine(line);
            if (LogToConsole) Debug.Log("[Analytics] " + line);
        }

        public void Flush()
        {
            if (pending.Length == 0 || string.IsNullOrEmpty(logPath)) { pending.Length = 0; return; }
            try { File.AppendAllText(logPath, pending.ToString()); }
            catch (Exception e) { Debug.LogWarning("[Analytics] Could not write log: " + e.Message); }
            pending.Length = 0;
        }

        public static string ToJsonLine(string eventName, string userId, Dictionary<string, object> parameters)
        {
            var sb = new StringBuilder(160);
            sb.Append("{\"event\":\"").Append(Escape(eventName)).Append("\",\"user\":\"").Append(Escape(userId)).Append('"');
            if (parameters != null)
            {
                foreach (var kv in parameters)
                {
                    sb.Append(",\"").Append(Escape(kv.Key)).Append("\":");
                    object v = kv.Value;
                    if (v == null) sb.Append("null");
                    else if (v is bool) sb.Append((bool)v ? "true" : "false");
                    else if (v is int || v is long) sb.Append(Convert.ToInt64(v).ToString(CultureInfo.InvariantCulture));
                    else if (v is float || v is double) sb.Append(Convert.ToDouble(v).ToString("0.###", CultureInfo.InvariantCulture));
                    else sb.Append('"').Append(Escape(v.ToString())).Append('"');
                }
            }
            sb.Append('}');
            return sb.ToString();
        }

        static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
        }
    }

    /// <summary>Every analytics event the game sends, in one place.</summary>
    public static class AnalyticsEvents
    {
        static Dictionary<string, object> P(params object[] pairs)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < pairs.Length; i += 2) d[(string)pairs[i]] = pairs[i + 1];
            return d;
        }

        static void Send(string name, Dictionary<string, object> p)
        {
            if (Services.Analytics != null) Services.Analytics.Track(name, p);
        }

        public static void SessionStart(int sessionNumber, IEnumerable<KeyValuePair<string, string>> variants)
        {
            var p = P("session_number", sessionNumber, "app_version", Application.version, "platform", Application.platform.ToString());
            if (variants != null) foreach (var kv in variants) p["ab_" + kv.Key] = kv.Value;
            Send("session_start", p);
        }

        public static void SessionEnd(float seconds) { Send("session_end", P("seconds", seconds)); }

        public static void LevelStart(int number, LevelDef def, string tool)
        {
            Send("level_start", P("level", number, "soap", def.soap, "mode", def.mode, "twist", def.twist, "tool", tool));
        }

        public static void LevelComplete(int number, LevelDef def, float seconds, int strokes, int stars,
            int perfectLayers, float smoothness, int coins)
        {
            Send("level_complete", P("level", number, "soap", def.soap, "mode", def.mode, "twist", def.twist,
                "time", seconds, "strokes", strokes, "stars", stars, "perfect_layers", perfectLayers,
                "smoothness", smoothness, "coins", coins));
        }

        public static void AdShown(string adType, string placement) { Send("ad_shown", P("ad_type", adType, "placement", placement)); }
        public static void RewardClaimed(string placement, int amount) { Send("reward_claimed", P("placement", placement, "amount", amount)); }
        public static void Purchase(string productId, string price) { Send("purchase", P("product", productId, "price", price)); }
        public static void SoapUnlocked(string soapId, int level) { Send("soap_unlocked", P("soap", soapId, "level", level)); }
        public static void ToolUnlocked(string toolId, int price) { Send("tool_unlocked", P("tool", toolId, "price", price)); }
        public static void ToolUpgraded(string toolId, int newLevel, int cost) { Send("tool_upgraded", P("tool", toolId, "tool_level", newLevel, "cost", cost)); }
        public static void PrizeFound(string prizeId, int rarity, bool duplicate, int level) { Send("prize_found", P("prize", prizeId, "rarity", rarity, "duplicate", duplicate, "level", level)); }
    }
}
