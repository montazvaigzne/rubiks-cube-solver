namespace RubiksCube.Recognition;

// A colour as hue (0-360 degrees), saturation and value (both 0-1)
// HSV is used instead of RGB because the hue of a sticker stays roughly the same when
// the photo is darker or brighter, while every RGB value changes with the lighting
public readonly record struct Hsv(double Hue, double Saturation, double Value)
{
    public static Hsv FromRgb(int red, int green, int blue)
    {
        double r = red / 255.0;
        double g = green / 255.0;
        double b = blue / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double difference = max - min;

        double value = max;
        double saturation = max == 0 ? 0 : difference / max;

        double hue;
        if (difference == 0) hue = 0;                                        // grey, no hue
        else if (max == r) hue = 60 * (((g - b) / difference) % 6);
        else if (max == g) hue = 60 * (((b - r) / difference) + 2);
        else hue = 60 * (((r - g) / difference) + 4);

        if (hue < 0) hue += 360;

        return new Hsv(hue, saturation, value);
    }

    // How different two colours look. 0 means identical, 1 means as different as possible
    public double DistanceTo(Hsv other)
    {
        double saturationDistance = Math.Abs(Saturation - other.Saturation);
        double valueDistance = Math.Abs(Value - other.Value);

        // A grey or white sticker has no reliable hue (a shadow makes any hue appear),
        // so hue is only compared when both colours are actually coloured
        if (Saturation <= 0.20 || other.Saturation <= 0.20)
        {
            return 0.5 * saturationDistance + 0.5 * valueDistance;
        }

        // Hue is an angle, so 359 and 1 are two degrees apart and not 358
        double hueDifference = Math.Abs(Hue - other.Hue);
        if (hueDifference > 180) hueDifference = 360 - hueDifference;

        return 0.6 * (hueDifference / 180) + 0.2 * saturationDistance + 0.2 * valueDistance;
    }
}
