using StbImageResizeSharp;
using StbImageSharp;
using static StbImageResizeSharp.StbImageResize;

namespace RubiksCube.Recognition;

// Reads the nine sticker colours of one uploaded face photo
// The photo is expected to show just the face (the browser lets the user crop it), so
// two small libraries do all the work: StbImageSharp decodes the JPG/PNG and
// StbImageResizeSharp shrinks it to 9x9 pixels with a box filter, which averages every
// sticker into a 3x3 block. The middle pixel of each block is the average of the middle
// of the sticker, away from the black gaps between the stickers
public static class FaceRecognizer
{
    private const int Size = 9;

    public static Hsv[] ReadCells(byte[] imageBytes)
    {
        ImageResult image;

        try
        {
            image = ImageResult.FromMemory(imageBytes, ColorComponents.RedGreenBlue);
        }
        catch (Exception)
        {
            // Unsupported or damaged file
            throw new CubeRecognitionException("This file could not be read as an image. Please upload a JPG or PNG photo.");
        }

        if (image.Width < 30 || image.Height < 30)
        {
            throw new CubeRecognitionException("The photo is too small to read. Please upload a larger photo of the face.");
        }

        byte[] small = new byte[Size * Size * 3];

        stbir_resize_uint8_generic(
            image.Data, image.Width, image.Height, image.Width * 3,
            small, Size, Size, Size * 3, 3,
            -1, stbir__resize_flag.None, stbir_edge.STBIR_EDGE_CLAMP,
            stbir_filter.STBIR_FILTER_BOX, stbir_colorspace.STBIR_COLORSPACE_LINEAR);

        EnsurePhotoHasContent(small);

        Hsv[] cells = new Hsv[9];

        for (int index = 0; index < 9; index++)
        {
            int x = index % 3 * 3 + 1;
            int y = index / 3 * 3 + 1;
            int pixel = (y * Size + x) * 3;

            cells[index] = Hsv.FromRgb(small[pixel], small[pixel + 1], small[pixel + 2]);
        }

        return cells;
    }

    // A photo of a table, a wall or a closed box has no cube in it
    // A real face photo has bright stickers and dark gaps, so the brightness changes
    // across the picture. A flat picture does not change at all
    private static void EnsurePhotoHasContent(byte[] rgb)
    {
        double[] brightness = new double[rgb.Length / 3];

        for (int pixel = 0; pixel < brightness.Length; pixel++)
        {
            brightness[pixel] = 0.299 * rgb[pixel * 3] + 0.587 * rgb[pixel * 3 + 1] + 0.114 * rgb[pixel * 3 + 2];
        }

        double mean = brightness.Average();
        double deviation = Math.Sqrt(brightness.Average(value => (value - mean) * (value - mean)));

        if (deviation < 3)
        {
            throw new CubeRecognitionException("No cube was found in this photo. Hold the cube so it fills the picture and try again.");
        }
    }
}
