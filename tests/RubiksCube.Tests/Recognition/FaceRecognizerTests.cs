using RubiksCube.Core;
using RubiksCube.Recognition;
using StbImageWriteSharp;

namespace RubiksCube.Tests.Recognition;

public class FaceRecognizerTests
{
    private static readonly byte[] Black = [10, 10, 10];

    private static readonly Dictionary<Color, byte[]> Paint = new()
    {
        [Color.White] = [235, 235, 235],
        [Color.Yellow] = [245, 225, 40],
        [Color.Orange] = [245, 130, 30],
        [Color.Red] = [215, 30, 40],
        [Color.Green] = [40, 180, 70],
        [Color.Blue] = [30, 90, 210]
    };

    private static byte[] Png(byte[] rgb, int size)
    {
        using var stream = new MemoryStream();
        new ImageWriter().WritePng(rgb, size, size, ColorComponents.RedGreenBlue, stream);
        return stream.ToArray();
    }

    // A 300x300 face: nine 100 px cells, each a coloured sticker with a black border
    private static byte[] DrawFace(Color[] stickers)
    {
        byte[] rgb = new byte[300 * 300 * 3];

        for (int y = 0; y < 300; y++)
        {
            for (int x = 0; x < 300; x++)
            {
                bool gap = x % 100 < 8 || x % 100 > 92 || y % 100 < 8 || y % 100 > 92;
                byte[] colour = gap ? Black : Paint[stickers[y / 100 * 3 + x / 100]];
                colour.CopyTo(rgb, (y * 300 + x) * 3);
            }
        }

        return Png(rgb, 300);
    }

    [Fact]
    public void ReadsEveryStickerOfAFace()
    {
        Color[] expected =
        [
            Color.Red, Color.White, Color.Blue,
            Color.Green, Color.Yellow, Color.Orange,
            Color.White, Color.Blue, Color.Red
        ];

        Hsv[] cells = FaceRecognizer.ReadCells(DrawFace(expected));

        Color[] actual = [.. cells.Select(cell => ColorReferences.Classify(cell, ColorReferences.Standard).Color)];

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void RejectsAPhotoWithoutACube()
    {
        byte[] grey = Enumerable.Repeat((byte)120, 200 * 200 * 3).ToArray();

        Assert.Throws<CubeRecognitionException>(() => FaceRecognizer.ReadCells(Png(grey, 200)));
    }

    [Fact]
    public void RejectsAFileThatIsNotAnImage()
    {
        Assert.Throws<CubeRecognitionException>(() => FaceRecognizer.ReadCells([1, 2, 3, 4]));
    }
}
