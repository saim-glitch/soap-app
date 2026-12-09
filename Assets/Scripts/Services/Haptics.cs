using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Mock haptics for the editor and for devices without a vibration motor. It keeps
    /// a live readout (LastEvent, Level) that the debug label in the HUD shows, so
    /// haptic timing can be checked without a phone.
    /// </summary>
    public sealed class MockHapticsService : IHapticsService
    {
        public bool IsSupported { get { return true; } }
        public string LastEvent { get; private set; }
        public float Level { get; private set; }
        public int TickCount { get; private set; }
        public int PulseCount { get; private set; }

        public void Initialize() { LastEvent = "ready"; }

        public void Tick(float intensity, float sharpness)
        {
            TickCount++;
            Level = Mathf.Max(Level, intensity);
            LastEvent = "tick " + intensity.ToString("0.00");
        }

        public void SetContinuous(float intensity, float sharpness)
        {
            Level = intensity;
            if (intensity > 0.001f) LastEvent = "scrape " + intensity.ToString("0.00");
        }

        public void Pulse(float intensity, float seconds)
        {
            PulseCount++;
            Level = intensity;
            LastEvent = "PULSE " + intensity.ToString("0.00");
        }

        public void StopAll() { Level = 0f; }
    }

#if UNITY_ANDROID
    /// <summary>Android haptics through android.os.Vibrator and VibrationEffect (API 26 and later).</summary>
    public sealed class AndroidHapticsService : IHapticsService
    {
        AndroidJavaObject vibrator;
        AndroidJavaClass effectClass;
        int sdk;
        bool hasVibrator, hasAmplitude;
        float lastTickTime = -1f, lastContinuousTime = -1f;
        bool continuousOn;

        public bool IsSupported { get { return hasVibrator; } }

        public void Initialize()
        {
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                hasVibrator = vibrator != null && vibrator.Call<bool>("hasVibrator");
                if (sdk >= 26)
                {
                    effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                    hasAmplitude = hasVibrator && vibrator.Call<bool>("hasAmplitudeControl");
                }
            }
            catch (Exception e)
            {
                hasVibrator = false;
                Debug.LogWarning("[Haptics] Android vibrator not available: " + e.Message);
            }
        }

        void Vibrate(long milliseconds, float intensity)
        {
            if (!hasVibrator || milliseconds <= 0) return;
            try
            {
                if (sdk >= 26 && effectClass != null)
                {
                    int amplitude = hasAmplitude ? Mathf.Clamp(Mathf.RoundToInt(intensity * 255f), 1, 255) : -1; // -1 = DEFAULT_AMPLITUDE
                    using (var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, amplitude))
                        vibrator.Call("vibrate", effect);
                }
                else
                {
                    // Old devices: no amplitude control. The call below also makes Unity add
                    // the VIBRATE permission to the Android manifest.
                    if (milliseconds >= 40) Handheld.Vibrate();
                    else vibrator.Call("vibrate", milliseconds);
                }
            }
            catch (Exception e) { Debug.LogWarning("[Haptics] vibrate failed: " + e.Message); }
        }

        public void Tick(float intensity, float sharpness)
        {
            float now = Time.unscaledTime;
            if (now - lastTickTime < 0.03f) return;
            lastTickTime = now;
            // Without amplitude control, a shorter buzz stands in for a softer one.
            long ms = hasAmplitude ? (long)Mathf.Lerp(8f, 14f, 1f - sharpness) : (long)Mathf.Lerp(4f, 14f, intensity);
            Vibrate(ms, intensity);
        }

        public void SetContinuous(float intensity, float sharpness)
        {
            if (intensity <= 0.01f)
            {
                if (continuousOn) { continuousOn = false; }
                return;
            }
            float now = Time.unscaledTime;
            if (now - lastContinuousTime < 0.045f) return;
            lastContinuousTime = now;
            continuousOn = true;
            if (hasAmplitude) Vibrate(55, intensity);
            else Vibrate((long)Mathf.Lerp(6f, 30f, intensity), 1f);
        }

        public void Pulse(float intensity, float seconds)
        {
            Vibrate((long)Mathf.Clamp(seconds * 1000f, 20f, 600f), intensity);
        }

        public void StopAll()
        {
            continuousOn = false;
            try { if (hasVibrator) vibrator.Call("cancel"); }
            catch (Exception) { }
        }
    }
#endif

#if UNITY_IOS
    /// <summary>iOS haptics through Core Haptics. Native side: Assets/Plugins/iOS/SoapHapticsBridge.mm.</summary>
    public sealed class IOSHapticsService : IHapticsService
    {
        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.U1)] static extern bool SoapHaptics_Init();
        [DllImport("__Internal")] static extern void SoapHaptics_Tick(float intensity, float sharpness);
        [DllImport("__Internal")] static extern void SoapHaptics_Continuous(float intensity, float sharpness);
        [DllImport("__Internal")] static extern void SoapHaptics_Pulse(float intensity, float seconds);
        [DllImport("__Internal")] static extern void SoapHaptics_Stop();

        bool supported;
        float lastTickTime = -1f, lastContinuousTime = -1f;
        bool continuousOn;

        public bool IsSupported { get { return supported; } }

        public void Initialize()
        {
            try { supported = SoapHaptics_Init(); }
            catch (Exception e) { supported = false; Debug.LogWarning("[Haptics] Core Haptics not available: " + e.Message); }
        }

        public void Tick(float intensity, float sharpness)
        {
            if (!supported) return;
            float now = Time.unscaledTime;
            if (now - lastTickTime < 0.02f) return;
            lastTickTime = now;
            SoapHaptics_Tick(Mathf.Clamp01(intensity), Mathf.Clamp01(sharpness));
        }

        public void SetContinuous(float intensity, float sharpness)
        {
            if (!supported) return;
            if (intensity <= 0.01f)
            {
                if (continuousOn) { continuousOn = false; SoapHaptics_Continuous(0f, 0f); }
                return;
            }
            float now = Time.unscaledTime;
            if (continuousOn && now - lastContinuousTime < 0.03f) return;
            lastContinuousTime = now;
            continuousOn = true;
            SoapHaptics_Continuous(Mathf.Clamp01(intensity), Mathf.Clamp01(sharpness));
        }

        public void Pulse(float intensity, float seconds)
        {
            if (supported) SoapHaptics_Pulse(Mathf.Clamp01(intensity), Mathf.Clamp(seconds, 0.02f, 1f));
        }

        public void StopAll()
        {
            continuousOn = false;
            if (supported) SoapHaptics_Stop();
        }
    }
#endif

    public static class HapticsFactory
    {
        /// <summary>Picks the right haptics for the platform. Falls back to the mock when there is no motor.</summary>
        public static IHapticsService Create()
        {
            IHapticsService service = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            service = new AndroidHapticsService();
#elif UNITY_IOS && !UNITY_EDITOR
            service = new IOSHapticsService();
#endif
            if (service != null)
            {
                service.Initialize();
                if (service.IsSupported) return service;
            }
            var mock = new MockHapticsService();
            mock.Initialize();
            return mock;
        }
    }
}
