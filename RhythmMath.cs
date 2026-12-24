using UnityEngine;

namespace SpunkStockToolBox;

internal static class RhythmMath
{
    /// <summary>
    /// Returns +1 when notes descend from +Y toward the judgement line (normal gravity),
    /// and -1 when notes ascend from -Y toward the judgement line (flipped gravity).
    /// </summary>
    internal static float GetApproachSign(BeatScroller scroller, Transform fallbackPivot = null)
    {
        if (scroller != null && scroller.transform.parent != null)
        {
            float parentScaleY = scroller.transform.parent.lossyScale.y;
            if (Mathf.Abs(parentScaleY) > 0.0001f)
            {
                return parentScaleY < 0f ? -1f : 1f;
            }
        }

        if (fallbackPivot != null)
        {
            float pivotScaleY = fallbackPivot.lossyScale.y;
            if (Mathf.Abs(pivotScaleY) > 0.0001f)
            {
                return pivotScaleY < 0f ? -1f : 1f;
            }
        }

        GameManager gm = GameManager.instance;
        if (gm != null && gm.hitDistance < 0f)
        {
            return -1f;
        }

        return 1f;
    }

    /// <summary>
    /// Computes the true real-time world-space vertical speed of scrolling notes (units / second),
    /// accurately incorporating BeatScroller.speed, spdMultiplier, live song pitch (TempoUp/TempoDown),
    /// and parent world scale.
    /// </summary>
    internal static float GetWorldScrollSpeed(BeatScroller scroller)
    {
        if (scroller == null)
        {
            return 4f;
        }

        float pitch = 1f;
        if (scroller.theSong != null && scroller.theSong.pitch > 0.01f)
        {
            pitch = scroller.theSong.pitch;
        }

        float scaleY = 1f;
        if (scroller.transform.parent != null)
        {
            float absScale = Mathf.Abs(scroller.transform.parent.lossyScale.y);
            if (absScale > 0.001f)
            {
                scaleY = absScale;
            }
        }

        float speed = Mathf.Abs(scroller.speed * scroller.spdMultiplier * pitch) * scaleY;
        return Mathf.Max(0.5f, speed);
    }
}
