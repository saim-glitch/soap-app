using System;
using UnityEngine;

namespace SoapStudio
{
    /// <summary>
    /// Portrait camera. Frames the soap for any screen shape, eases in a little while
    /// cutting, and on the final cut slows time and pushes in. "Reduce motion"
    /// switches the zoom and slow motion off.
    /// </summary>
    public sealed class CameraDirector : MonoBehaviour
    {
        const float BaseFov = 45f;
        const float Pitch = 58f;

        Camera cam;
        FeelBalance feel;
        Vector3 basePosition, focus;
        Quaternion baseRotation;
        float cutZoom, cutZoomTarget, extraZoom;
        Vector3 nudge, nudgeTarget;
        bool reduceMotion;
        TweenHandle slowMo, poseTween;
        float poseBlend;
        Vector3 revealPosition;
        Quaternion revealRotation;

        public Camera Camera { get { return cam; } }

        public void Init(Camera camera, FeelBalance feelBalance)
        {
            cam = camera;
            feel = feelBalance;
            cam.fieldOfView = BaseFov;
        }

        public void SetReduceMotion(bool on) { reduceMotion = on; }

        /// <summary>Places the camera so the soap fits the screen with room for the interface.</summary>
        public void Frame(Bounds bounds)
        {
            focus = bounds.center;
            baseRotation = Quaternion.Euler(Pitch, 0f, 0f);
            Vector3 forward = baseRotation * Vector3.forward;
            float aspect = Mathf.Max(0.3f, (float)Screen.width / Mathf.Max(1, Screen.height));
            float tanV = Mathf.Tan(BaseFov * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * aspect;
            float halfWidth = bounds.extents.x + 0.3f;
            // Length seen at an angle, plus the height of the bar.
            float halfLength = bounds.extents.z * Mathf.Sin(Pitch * Mathf.Deg2Rad) + bounds.extents.y * Mathf.Cos(Pitch * Mathf.Deg2Rad) + 0.15f;
            float distance = Mathf.Max(halfWidth / tanH, halfLength / (tanV * 0.66f));
            distance += bounds.extents.z * Mathf.Cos(Pitch * Mathf.Deg2Rad); // near end of the bar is closer to the lens
            basePosition = focus - forward * distance;
            poseBlend = 0f;
            extraZoom = 0f;
            Apply(1f);
        }

        /// <summary>Gentle zoom while the blade is cutting.</summary>
        public void SetCutting(bool cutting, Vector3 bladePosition)
        {
            cutZoomTarget = cutting && !reduceMotion ? 1f : 0f;
            nudgeTarget = cutting && !reduceMotion ? (bladePosition - focus) * 0.08f : Vector3.zero;
        }

        /// <summary>Slow motion and zoom on the last cut. Calls back when time is normal again.</summary>
        public void FinalCut(Vector3 position, Action onDone)
        {
            if (reduceMotion)
            {
                Tween.Delay(0.25f, onDone);
                return;
            }
            float scale = Mathf.Clamp(feel.finalSlowMoScale, 0.05f, 1f);
            Time.timeScale = scale;
            Time.fixedDeltaTime = 0.02f * scale;
            nudgeTarget = (position - focus) * 0.25f;
            if (slowMo != null) slowMo.Kill();
            slowMo = Tween.To(0f, 1f, feel.finalSlowMoSeconds, v =>
            {
                extraZoom = Mathf.Sin(v * Mathf.PI) * feel.finalZoomFov;
                // Ease back to full speed over the last third.
                float k = Mathf.InverseLerp(0.66f, 1f, v);
                float s = Mathf.Lerp(scale, 1f, k);
                Time.timeScale = s;
                Time.fixedDeltaTime = 0.02f * s;
            }, Ease.Linear, () =>
            {
                RestoreTime();
                extraZoom = 0f;
                nudgeTarget = Vector3.zero;
                if (onDone != null) onDone();
            });
        }

        public static void RestoreTime()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
        }

        /// <summary>Moves in to look at the prize.</summary>
        public void RevealPose(Vector3 prizePosition, float seconds = 0.7f)
        {
            revealRotation = Quaternion.Euler(32f, 0f, 0f);
            revealPosition = prizePosition + Vector3.up * 0.3f - (revealRotation * Vector3.forward) * 2.4f;
            if (poseTween != null) poseTween.Kill();
            if (reduceMotion) { poseBlend = 1f; return; }
            poseTween = Tween.To(poseBlend, 1f, seconds, v => poseBlend = v, Ease.InOutCubic);
        }

        void LateUpdate()
        {
            if (cam == null) return;
            Apply(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
        }

        void Apply(float dt)
        {
            float k = 1f - Mathf.Exp(-4f * dt);
            cutZoom = Mathf.Lerp(cutZoom, cutZoomTarget, k);
            nudge = Vector3.Lerp(nudge, nudgeTarget, k);
            Vector3 position = Vector3.Lerp(basePosition + nudge, revealPosition, poseBlend);
            Quaternion rotation = Quaternion.Slerp(baseRotation, revealRotation, poseBlend);
            cam.transform.SetPositionAndRotation(position, rotation);
            cam.fieldOfView = BaseFov - cutZoom * feel.cutZoomFov * (1f - poseBlend) - extraZoom;
        }

        void OnDestroy() { RestoreTime(); }
    }
}
