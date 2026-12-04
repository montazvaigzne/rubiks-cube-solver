using RubiksCube.Core;

namespace RubiksCube.Recognition;

// Something the user has to fix before the cube can be solved
public sealed class CubeRecognitionException(string message) : Exception(message);

// One sticker of one face
public sealed record StickerSample(int Index, Hsv Hsv, Color Color, double Confidence);

// The nine stickers of one uploaded photo, in reading order
public sealed record FaceRecognition(IReadOnlyList<StickerSample> Stickers, IReadOnlyList<string> Warnings)
{
    public Color[] Colors() => [.. Stickers.Select(sticker => sticker.Color)];

    // Stickers the classifier is not sure about, the user should check these
    public int[] Uncertain() => [.. Stickers.Where(sticker => sticker.Confidence < 0.5).Select(sticker => sticker.Index)];
}

// All six faces of the cube, in the project's face order
public sealed record CubeRecognition(IReadOnlyList<FaceRecognition> Faces, IReadOnlyList<string> Warnings)
{
    // The 54 stickers in net order: Up, Right, Front, Down, Left, Back
    public Color[] Stickers() => [.. Faces.SelectMany(face => face.Colors())];
}
