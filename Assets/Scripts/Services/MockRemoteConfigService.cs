using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SoapStudio
{
    [Serializable] public class RemoteValue { public string key; public string value; }
    [Serializable] public class RemoteVariant { public string name; public int weight = 1; public RemoteValue[] overrides; }
    [Serializable] public class RemoteTest { public string name; public RemoteVariant[] variants; }
    [Serializable] public class RemoteFile { public RemoteValue[] values; public RemoteTest[] tests; }

    /// <summary>
    /// Mock remote settings. Reads Resources/Data/remote_defaults.json, puts the player
    /// into one variant of each A/B test (stable for an install) and applies that
    /// variant's overrides. A real kit would fetch the same keys from a server.
    /// </summary>
    public sealed class MockRemoteConfigService : IRemoteConfigService
    {
        readonly Dictionary<string, string> values = new Dictionary<string, string>();
        readonly Dictionary<string, string> variants = new Dictionary<string, string>();
        readonly string json;

        public MockRemoteConfigService(string json) { this.json = json; }

        public IEnumerable<KeyValuePair<string, string>> ActiveVariants { get { return variants; } }

        public void Initialize(string userId, Action onReady)
        {
            values.Clear();
            variants.Clear();
            RemoteFile file = null;
            try { if (!string.IsNullOrEmpty(json)) file = JsonUtility.FromJson<RemoteFile>(json); }
            catch (Exception e) { Debug.LogWarning("[RemoteConfig] Bad defaults file: " + e.Message); }
            if (file != null)
            {
                if (file.values != null)
                    foreach (var v in file.values) if (!string.IsNullOrEmpty(v.key)) values[v.key] = v.value ?? "";
                if (file.tests != null)
                    foreach (var test in file.tests) Assign(test, userId);
            }
            if (onReady != null) onReady();
        }

        void Assign(RemoteTest test, string userId)
        {
            if (test == null || test.variants == null || test.variants.Length == 0 || string.IsNullOrEmpty(test.name)) return;
            int total = 0;
            foreach (var v in test.variants) total += Mathf.Max(0, v.weight);
            if (total <= 0) return;
            int roll = (int)(Rng.Hash((userId ?? "") + ":" + test.name) % (uint)total);
            foreach (var v in test.variants)
            {
                roll -= Mathf.Max(0, v.weight);
                if (roll >= 0) continue;
                variants[test.name] = v.name ?? "";
                if (v.overrides != null)
                    foreach (var o in v.overrides) if (!string.IsNullOrEmpty(o.key)) values[o.key] = o.value ?? "";
                return;
            }
        }

        public string GetString(string key, string fallback)
        {
            string v;
            return values.TryGetValue(key, out v) && !string.IsNullOrEmpty(v) ? v : fallback;
        }

        public int GetInt(string key, int fallback)
        {
            string v; int r;
            return values.TryGetValue(key, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out r) ? r : fallback;
        }

        public float GetFloat(string key, float fallback)
        {
            string v; float r;
            return values.TryGetValue(key, out v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out r) ? r : fallback;
        }

        public bool GetBool(string key, bool fallback)
        {
            string v; bool r;
            return values.TryGetValue(key, out v) && bool.TryParse(v, out r) ? r : fallback;
        }

        public string GetVariant(string testName)
        {
            string v;
            return variants.TryGetValue(testName, out v) ? v : "";
        }
    }
}
