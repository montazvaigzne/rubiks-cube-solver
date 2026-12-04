using RubiksCube.Core;

namespace RubiksCube.Recognition;

// A colour together with the HSV values it had in the photo, so it can be used
// as the reference for classifying the other stickers of the same cube
public sealed record ColorReference(Color Color, Hsv Sample);

public static class ColorReferences
{
    // How the six official colours look in normal daylight. Only used when there is no
    // better reference available (a single photo, or checking which face a photo shows)
    public static readonly ColorReference[] Standard =
    [
        new(Color.White, new Hsv(0, 0.04, 0.93)),
        new(Color.Yellow, new Hsv(55, 0.80, 0.95)),
        new(Color.Orange, new Hsv(28, 0.85, 0.95)),
        new(Color.Red, new Hsv(358, 0.80, 0.85)),
        new(Color.Green, new Hsv(125, 0.65, 0.70)),
        new(Color.Blue, new Hsv(215, 0.75, 0.80))
    ];

    // Anything further away than this from every reference colour is not trustworthy
    private const double MaxConfidentDistance = 0.42;

    // Finds the reference colour that looks most like the sticker
    // The confidence is 1 for a perfect match and 0 when the sticker is closer to none
    // of the reference colours (too dark, blurry or a completely different colour)
    public static (Color Color, double Confidence) Classify(Hsv sticker, IReadOnlyList<ColorReference> palette)
    {
        // A nearly black sticker has no colour at all, any hue would be random
        if (sticker.Value < 0.06) return (palette[0].Color, 0);

        Color best = palette[0].Color;
        double bestDistance = double.MaxValue;

        foreach (var reference in palette)
        {
            double distance = sticker.DistanceTo(reference.Sample);

            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = reference.Color;
            }
        }

        double confidence = 1 - bestDistance / MaxConfidentDistance;
        if (confidence < 0) confidence = 0;

        return (best, confidence);
    }
}
