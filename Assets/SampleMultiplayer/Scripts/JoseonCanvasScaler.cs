using UnityEngine;
using UnityEngine.UI;

namespace Mumi.SampleMultiplayer
{
    // Match width/height uniformly, with a readability floor for small desktop windows.
    public sealed class JoseonCanvasScaler : CanvasScaler
    {
        public const float MinimumScale=.65f;
        protected override void HandleScaleWithScreenSize()
        {
            var size=GetComponent<Canvas>().renderingDisplaySize;
            SetScaleFactor(CalculateScale(size,referenceResolution));
            SetReferencePixelsPerUnit(referencePixelsPerUnit);
        }
        public static float CalculateScale(Vector2 pixels,Vector2 reference)
        {
            // Extra-wide displays gain side space rather than needlessly enlarging the UI.
            float factor=pixels.x/pixels.y>16f/9f?pixels.y/reference.y:Mathf.Sqrt(pixels.x/reference.x*pixels.y/reference.y);
            return Mathf.Max(MinimumScale,factor);
        }
    }
}
