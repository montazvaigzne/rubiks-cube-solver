namespace RubiksCube.Core;

// The 8 corner and 12 edge pieces as they sit on a solved cube, in the same order as
// CubeMap.CornerPositions and CubeMap.EdgePositions
//
// The first sticker of every corner is the one on the Up or Down face, so a corner is
// twisted when its white or yellow sticker is not first
// The reference sticker of an edge is the one on Up/Down, or on Front/Back for the four
// middle layer edges, so an edge is flipped when its reference colour is not on it
// Validation uses these two facts to detect impossible cubes
public static class CubePieces
{
    // Corner colours, in the order of CubeMap.CornerPositions
    public static readonly Color[][] CornerColors =
    [
        [Color.White, Color.Red, Color.Green],      // URF (Up-Right-Front)
        [Color.White, Color.Green, Color.Orange],   // UFL (Up-Front-Left)
        [Color.White, Color.Orange, Color.Blue],    // ULB (Up-Left-Back)
        [Color.White, Color.Blue, Color.Red],       // UBR (Up-Back-Right)
        [Color.Yellow, Color.Green, Color.Red],     // DFR (Down-Front-Right)
        [Color.Yellow, Color.Green, Color.Orange],  // DFL (Down-Front-Left)
        [Color.Yellow, Color.Blue, Color.Orange],   // DBL (Down-Back-Left)
        [Color.Yellow, Color.Red, Color.Blue]       // DRB (Down-Right-Back)
    ];

    // The white or yellow sticker of every corner (the one that must be on Up or Down)
    public static readonly Color[] CornerReference = [Color.White, Color.White, Color.White, Color.White, Color.Yellow, Color.Yellow, Color.Yellow, Color.Yellow];

    // The three stickers of every corner in the order a twist carries them
    // Seven corners are already listed that way in CubeMap.CornerPositions, but the
    // Down-Front-Left corner (27, 24, 44) goes round the other way, so its last two
    // stickers are swapped. Without this the "twist sum is a multiple of three" test
    // gives false alarms on real cubes
    public static readonly int[][] CornerTwistOrder =
    [
        [8, 9, 20],     // URF
        [6, 18, 38],    // UFL
        [0, 36, 47],    // ULB
        [2, 45, 11],    // UBR
        [29, 26, 15],   // DFR
        [27, 44, 24],   // DFL (swapped)
        [33, 53, 42],   // DBL
        [35, 17, 51]    // DRB
    ];

    // Edge colours, in the order of CubeMap.EdgePositions
    public static readonly Color[][] EdgeColors =
    [
        [Color.White, Color.Green],    // UF (Up-Front)
        [Color.White, Color.Red],      // UR (Up-Right)
        [Color.White, Color.Blue],     // UB (Up-Back)
        [Color.White, Color.Orange],   // UL (Up-Left)
        [Color.Yellow, Color.Green],   // DF (Down-Front)
        [Color.Yellow, Color.Red],     // DR (Down-Right)
        [Color.Yellow, Color.Blue],    // DB (Down-Back)
        [Color.Yellow, Color.Orange],  // DL (Down-Left)
        [Color.Green, Color.Red],      // FR (Front-Right)
        [Color.Green, Color.Orange],   // FL (Front-Left)
        [Color.Blue, Color.Red],       // BR (Back-Right)
        [Color.Blue, Color.Orange]     // BL (Back-Left)
    ];

    // Sticker index that must hold the reference colour of every edge
    public static readonly int[] EdgeReferenceSticker =
    [
        7,   // UF, Up sticker
        5,   // UR, Up sticker
        1,   // UB, Up sticker
        3,   // UL, Up sticker
        28,  // DF, Down sticker
        32,  // DR, Down sticker
        34,  // DB, Down sticker
        30,  // DL, Down sticker
        23,  // FR, Front sticker
        21,  // FL, Front sticker
        48,  // BR, Back sticker
        50   // BL, Back sticker
    ];

    // Finds which corner piece has exactly these three colours, -1 when there is none
    public static int FindCornerPiece(Color first, Color second, Color third)
    {
        for (int piece = 0; piece < CornerColors.Length; piece++)
        {
            if (HasSameColors(CornerColors[piece], [first, second, third])) return piece;
        }

        return -1;
    }

    // Finds which edge piece has exactly these two colours, -1 when there is none
    public static int FindEdgePiece(Color first, Color second)
    {
        for (int piece = 0; piece < EdgeColors.Length; piece++)
        {
            if (HasSameColors(EdgeColors[piece], [first, second])) return piece;
        }

        return -1;
    }

    // True when both arrays hold the same colours with the same multiplicities
    private static bool HasSameColors(Color[] pieceColors, Color[] stickers)
    {
        List<Color> remaining = [.. pieceColors];

        foreach (var color in stickers)
        {
            if (!remaining.Remove(color)) return false;
        }

        return remaining.Count == 0;
    }
}
