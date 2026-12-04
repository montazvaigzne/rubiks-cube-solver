using RubiksCube.Core;

namespace RubiksCube.Recognition;

// Reads all six faces of the cube at once
//
// The centre sticker of a face never moves, so the six photos always contain exactly one
// real sample of every colour, taken under the same lighting. Those six samples are used
// as the palette for the other 48 stickers, which makes the reading independent of how
// bright or warm the photos are. With an official cube this is the same as the standard
// palette, with a custom cube it still works
public static class CubeRecognizer
{
    public static CubeRecognition Recognize(IReadOnlyList<byte[]> images)
    {
        if (images.Count != CubeBuilder.FaceCount)
        {
            throw new CubeRecognitionException($"Six face photos are needed, got {images.Count}.");
        }

        Hsv[][] faces = [.. images.Select(FaceRecognizer.ReadCells)];

        // Face n is supposed to be stored in slot n, so its centre is the sample of
        // the colour that belongs to slot n
        List<ColorReference> palette = [];

        for (int face = 0; face < CubeBuilder.FaceCount; face++)
        {
            palette.Add(new ColorReference(CubeValidator.CentreColors[face], faces[face][4]));
        }

        List<string> warnings = [.. CheckCentres(faces)];

        FaceRecognition[] recognised = new FaceRecognition[CubeBuilder.FaceCount];

        for (int face = 0; face < CubeBuilder.FaceCount; face++)
        {
            List<StickerSample> stickers = [];

            for (int index = 0; index < CubeBuilder.StickersPerFace; index++)
            {
                var (color, confidence) = ColorReferences.Classify(faces[face][index], palette);
                stickers.Add(new StickerSample(index, faces[face][index], color, confidence));
            }

            List<string> faceWarnings = [];

            int uncertain = stickers.Count(sticker => sticker.Confidence < 0.5);
            if (uncertain > 0)
            {
                faceWarnings.Add($"{uncertain} of the 9 stickers could not be read with confidence.");
            }

            recognised[face] = new FaceRecognition(stickers, faceWarnings);
        }

        return new CubeRecognition(recognised, warnings);
    }

    // The centre of the photo in slot n must look like the colour of face n
    // When it does not, the wrong photo is in that slot, and the user should know
    private static List<string> CheckCentres(Hsv[][] faces)
    {
        List<string> warnings = [];
        (Color Color, double Confidence)[] guessed = new (Color, double)[CubeBuilder.FaceCount];

        for (int face = 0; face < CubeBuilder.FaceCount; face++)
        {
            guessed[face] = ColorReferences.Classify(faces[face][4], ColorReferences.Standard);

            if (guessed[face].Confidence >= 0.6 && guessed[face].Color != CubeValidator.CentreColors[face])
            {
                warnings.Add(
                    $"The photo in the {CubeValidator.FaceNames[face]} slot looks like the {guessed[face].Color} face, "
                    + $"but the {CubeValidator.CentreColors[face]} face belongs there.");
            }
        }

        // Two slots showing the same centre colour means one face was uploaded twice
        // The limit is small because yellow and orange are only about 0.09 apart,
        // while a photo used twice gives the same colour twice (distance 0)
        for (int first = 0; first < CubeBuilder.FaceCount; first++)
        {
            for (int second = first + 1; second < CubeBuilder.FaceCount; second++)
            {
                if (faces[first][4].DistanceTo(faces[second][4]) < 0.04)
                {
                    warnings.Add(
                        $"The {CubeValidator.FaceNames[first]} and {CubeValidator.FaceNames[second]} photos "
                        + "show almost the same centre colour. Check that all six faces were uploaded.");
                }
            }
        }

        return warnings;
    }
}
