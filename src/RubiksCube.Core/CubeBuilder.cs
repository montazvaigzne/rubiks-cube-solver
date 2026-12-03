namespace RubiksCube.Core;

// Builds the 54 sticker cube from the six 9 sticker faces that the user sent
// The face order is the same one used everywhere else in the project:
// Up 0-8, Right 9-17, Front 18-26, Down 27-35, Left 36-44, Back 45-53
// The builder only copies stickers. Checking that the faces are connected correctly
// (opposite colours, nine stickers each, solvable) is CubeValidator's job
public static class CubeBuilder
{
    public const int FaceCount = 6;
    public const int StickersPerFace = 9;

    public static Cube FromFaces(IReadOnlyList<IReadOnlyList<Color>> faces)
    {
        if (faces.Count != FaceCount)
        {
            throw new ArgumentException($"A cube needs {FaceCount} faces, got {faces.Count}.", nameof(faces));
        }

        var cube = new Cube();

        for (int face = 0; face < FaceCount; face++)
        {
            if (faces[face].Count != StickersPerFace)
            {
                throw new ArgumentException(
                    $"Face {face} needs {StickersPerFace} stickers, got {faces[face].Count}.", nameof(faces));
            }

            for (int sticker = 0; sticker < StickersPerFace; sticker++)
            {
                cube.SetColor(face * StickersPerFace + sticker, faces[face][sticker]);
            }
        }

        return cube;
    }

    // Builds the cube when the 54 stickers are already in one flat array
    // (Up, Right, Front, Down, Left, Back). The API and the timeline both start here
    public static Cube FromStickers(IReadOnlyList<Color> stickers)
    {
        if (stickers.Count != FaceCount * StickersPerFace)
        {
            throw new ArgumentException(
                $"A cube has {FaceCount * StickersPerFace} stickers, got {stickers.Count}.", nameof(stickers));
        }

        var cube = new Cube();

        for (int sticker = 0; sticker < stickers.Count; sticker++)
        {
            cube.SetColor(sticker, stickers[sticker]);
        }

        return cube;
    }

    // The opposite direction, used to send the cube to the browser as a 2D net
    public static Color[][] ToFaces(Cube cube)
    {
        Color[][] faces = new Color[FaceCount][];

        for (int face = 0; face < FaceCount; face++)
        {
            faces[face] = new Color[StickersPerFace];

            for (int sticker = 0; sticker < StickersPerFace; sticker++)
            {
                faces[face][sticker] = cube.GetColor(face * StickersPerFace + sticker);
            }
        }

        return faces;
    }
}
