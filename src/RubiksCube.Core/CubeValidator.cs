namespace RubiksCube.Core;

// One reason why the entered cube cannot be solved
// Face and Turns are only set for a "rotated" issue: press the rotate button of that
// face Turns times (clockwise quarter turns) and the problem goes away
public sealed record CubeIssue(string Code, string Message, IReadOnlyList<int> Stickers, int Face = -1, int Turns = 0);

// Checks that a 54 sticker cube is a real, solvable cube
// The checks run in order, because a later check only makes sense when the earlier
// ones passed (there is no point testing corner twists when red appears 10 times)
public static class CubeValidator
{
    // Every face is identified by the colour of its centre sticker
    public static readonly Color[] CentreColors =
        [Color.White, Color.Red, Color.Green, Color.Yellow, Color.Orange, Color.Blue];

    public static readonly int[] CentreStickers = [4, 13, 22, 31, 40, 49];

    public static readonly string[] FaceNames = ["Up", "Right", "Front", "Down", "Left", "Back"];

    public static IReadOnlyList<CubeIssue> FindIssues(IReadOnlyList<Color> state)
    {
        List<CubeIssue> issues = [];

        if (state.Count != CubeBuilder.FaceCount * CubeBuilder.StickersPerFace)
        {
            issues.Add(new CubeIssue(
                "size",
                $"A cube has {CubeBuilder.FaceCount * CubeBuilder.StickersPerFace} stickers, got {state.Count}.",
                []));
            return issues;
        }

        // 1. Nine stickers of every colour
        CheckColorCounts(state, issues);

        // 2. The right colour in every centre
        CheckCentres(state, issues);

        // The piece checks repeat the same information when the two checks above failed
        if (issues.Count > 0) return issues;

        issues = FindPieceIssues(state);
        if (issues.Count == 0) return issues;

        // 7. The most common mistake is a photo taken with the cube held the wrong way
        // up, which turns a whole face. The colours are then all right but the pieces
        // are not, and a list of impossible corners does not tell the user what to do
        // If turning one face (or two) makes the cube valid, say that instead
        List<CubeIssue> turned = FindTurnedFaces(state);
        return turned.Count > 0 ? turned : issues;
    }

    // Checks 3 to 6: the pieces themselves, once the colours and centres are right
    private static List<CubeIssue> FindPieceIssues(IReadOnlyList<Color> state)
    {
        List<CubeIssue> issues = [];

        // 3. Only real corner and edge pieces, each one exactly once
        int[] cornerPieces = ReadCornerPieces(state, issues);
        int[] edgePieces = ReadEdgePieces(state, issues);
        if (issues.Count > 0) return issues;

        // 4. A corner can be twisted, but only two of them can (twist sum divisible by 3)
        CheckCornerTwist(state, cornerPieces, issues);

        // 5. An edge can be flipped, but only two of them can (flip sum is even)
        CheckEdgeFlip(state, edgePieces, issues);

        // 6. Swapping two corners needs swapping two edges as well
        CheckPermutationParity(cornerPieces, edgePieces, issues);

        return issues;
    }

    // Tries turning every face 1 to 3 quarter turns, then every pair of faces
    // Only an unambiguous answer is reported: if two different fixes both work,
    // guessing could make things worse, so the normal piece issues are shown instead
    private static List<CubeIssue> FindTurnedFaces(IReadOnlyList<Color> state)
    {
        List<(int Face, int Turns)> singles = [];

        for (int face = 0; face < CubeBuilder.FaceCount; face++)
        {
            for (int turns = 1; turns <= 3; turns++)
            {
                if (FindPieceIssues(TurnFace(state, face, turns)).Count == 0)
                {
                    singles.Add((face, turns));
                    break;   // a symmetric face can be fixed by two turn counts, keep the smallest
                }
            }
        }

        if (singles.Count == 1)
        {
            return [TurnedIssue(singles[0].Face, singles[0].Turns, alone: true)];
        }

        if (singles.Count > 1) return [];

        List<(int First, int FirstTurns, int Second, int SecondTurns)> pairs = [];

        for (int first = 0; first < CubeBuilder.FaceCount; first++)
        {
            for (int second = first + 1; second < CubeBuilder.FaceCount; second++)
            {
                bool found = false;

                for (int firstTurns = 1; firstTurns <= 3 && !found; firstTurns++)
                {
                    Color[] once = TurnFace(state, first, firstTurns);

                    for (int secondTurns = 1; secondTurns <= 3 && !found; secondTurns++)
                    {
                        if (FindPieceIssues(TurnFace(once, second, secondTurns)).Count == 0)
                        {
                            pairs.Add((first, firstTurns, second, secondTurns));
                            found = true;
                        }
                    }
                }
            }
        }

        if (pairs.Count != 1) return [];

        var pair = pairs[0];
        return
        [
            TurnedIssue(pair.First, pair.FirstTurns, alone: false),
            TurnedIssue(pair.Second, pair.SecondTurns, alone: false)
        ];
    }

    private static CubeIssue TurnedIssue(int face, int turns, bool alone)
    {
        string how = turns switch
        {
            1 => "a quarter turn clockwise (press ⟳ once)",
            2 => "half a turn (press ⟳ twice)",
            _ => "a quarter turn counter-clockwise (press ⟳ three times)"
        };

        string name = $"{FaceNames[face]} ({CentreColors[face].ToString().ToLowerInvariant()} centre)";
        string start = alone
            ? $"The colours are all there, but the {name} face looks turned, probably because the cube was held at a different angle for that photo."
            : $"The {name} face looks turned in its photo.";

        string end = alone
            ? " After that the cube is valid."
            : " Turn this face and the other one listed here, and the cube is valid.";

        int[] stickers = [.. Enumerable.Range(face * CubeBuilder.StickersPerFace, CubeBuilder.StickersPerFace)];

        return new CubeIssue("rotated", $"{start} Rotate it {how}.{end}", stickers, face, turns);
    }

    // The same clockwise quarter turn as the rotate button in the browser:
    // the sticker that was bottom-left becomes top-left
    private static readonly int[] ClockwiseQuarter = [6, 3, 0, 7, 4, 1, 8, 5, 2];

    public static Color[] TurnFace(IReadOnlyList<Color> state, int face, int turns)
    {
        Color[] result = [.. state];
        int start = face * CubeBuilder.StickersPerFace;

        for (int turn = 0; turn < turns; turn++)
        {
            Color[] old = result[start..(start + CubeBuilder.StickersPerFace)];

            for (int index = 0; index < CubeBuilder.StickersPerFace; index++)
            {
                result[start + index] = old[ClockwiseQuarter[index]];
            }
        }

        return result;
    }

    public static bool IsValid(IReadOnlyList<Color> state) => FindIssues(state).Count == 0;

    // Colour counts: exactly nine stickers of each of the six colours
    private static void CheckColorCounts(IReadOnlyList<Color> state, List<CubeIssue> issues)
    {
        foreach (var color in Enum.GetValues<Color>())
        {
            List<int> stickers = [];

            for (int i = 0; i < state.Count; i++)
            {
                if (state[i] == color) stickers.Add(i);
            }

            if (stickers.Count != CubeBuilder.StickersPerFace)
            {
                issues.Add(new CubeIssue(
                    "count",
                    $"{color} appears {stickers.Count} times, but every colour must appear exactly 9 times.",
                    stickers));
            }
        }
    }

    // Centres: face n must have the colour the fixed orientation expects
    private static void CheckCentres(IReadOnlyList<Color> state, List<CubeIssue> issues)
    {
        for (int face = 0; face < CubeBuilder.FaceCount; face++)
        {
            int sticker = CentreStickers[face];

            if (state[sticker] != CentreColors[face])
            {
                issues.Add(new CubeIssue(
                    "centre",
                    $"The {FaceNames[face]} centre is {state[sticker]}, but it must be {CentreColors[face]}. "
                    + "Check that the right photo was uploaded for this face.",
                    [sticker]));
            }
        }
    }

    // Reads which corner piece sits in every corner slot, -1 when the colours cannot exist
    private static int[] ReadCornerPieces(IReadOnlyList<Color> state, List<CubeIssue> issues)
    {
        int[] pieces = new int[CubeMap.CornerPositions.Length];

        for (int slot = 0; slot < pieces.Length; slot++)
        {
            int[] stickers = CubeMap.CornerPositions[slot];
            Color first = state[stickers[0]];
            Color second = state[stickers[1]];
            Color third = state[stickers[2]];

            pieces[slot] = CubePieces.FindCornerPiece(first, second, third);

            if (pieces[slot] < 0)
            {
                issues.Add(new CubeIssue(
                    "corner",
                    $"There is no corner piece with the colours {first}, {second}, {third}.",
                    stickers));
                continue;
            }

            // The same piece can only be in one place
            for (int other = 0; other < slot; other++)
            {
                if (pieces[other] == pieces[slot])
                {
                    issues.Add(new CubeIssue(
                        "corner",
                        $"Two corners have the colours {first}, {second}, {third}.",
                        [.. CubeMap.CornerPositions[other], .. stickers]));
                }
            }
        }

        return pieces;
    }

    // Reads which edge piece sits in every edge slot, -1 when the colours cannot exist
    private static int[] ReadEdgePieces(IReadOnlyList<Color> state, List<CubeIssue> issues)
    {
        int[] pieces = new int[CubeMap.EdgePositions.Length];

        for (int slot = 0; slot < pieces.Length; slot++)
        {
            int[] stickers = CubeMap.EdgePositions[slot];
            Color first = state[stickers[0]];
            Color second = state[stickers[1]];

            pieces[slot] = CubePieces.FindEdgePiece(first, second);

            if (pieces[slot] < 0)
            {
                issues.Add(new CubeIssue(
                    "edge",
                    $"There is no edge piece with the colours {first} and {second}.",
                    stickers));
                continue;
            }

            for (int other = 0; other < slot; other++)
            {
                if (pieces[other] == pieces[slot])
                {
                    issues.Add(new CubeIssue(
                        "edge",
                        $"Two edges have the colours {first} and {second}.",
                        [.. CubeMap.EdgePositions[other], .. stickers]));
                }
            }
        }

        return pieces;
    }

    // A single corner cannot be twisted: 0 for correct, 1 or 2 for the two twist directions
    // The twists of all corners always add up to a multiple of three
    // The reference colour belongs to the piece that is in the corner, not to the corner slot
    private static void CheckCornerTwist(IReadOnlyList<Color> state, int[] cornerPieces, List<CubeIssue> issues)
    {
        int twistSum = 0;

        for (int slot = 0; slot < CubeMap.CornerPositions.Length; slot++)
        {
            int[] stickers = CubePieces.CornerTwistOrder[slot];
            Color reference = CubePieces.CornerReference[cornerPieces[slot]];

            int twist;
            if (state[stickers[0]] == reference) twist = 0;
            else if (state[stickers[1]] == reference) twist = 1;
            else twist = 2;

            twistSum += twist;
        }

        if (twistSum % 3 != 0)
        {
            issues.Add(new CubeIssue(
                "twist",
                "One corner is twisted in place. A real cube can never show this, so one of its stickers was read wrong.",
                []));
        }
    }

    // A single edge cannot be flipped: 0 when its reference colour is on the reference
    // sticker. The number of flipped edges is always even
    private static void CheckEdgeFlip(IReadOnlyList<Color> state, int[] edgePieces, List<CubeIssue> issues)
    {
        int flipped = 0;

        for (int slot = 0; slot < CubeMap.EdgePositions.Length; slot++)
        {
            Color reference = CubePieces.EdgeColors[edgePieces[slot]][0];

            if (state[CubePieces.EdgeReferenceSticker[slot]] != reference) flipped++;
        }

        if (flipped % 2 != 0)
        {
            issues.Add(new CubeIssue(
                "flip",
                "One edge is flipped in place. A real cube can never show this, so one of its stickers was read wrong.",
                []));
        }
    }

    // Corners and edges must need the same number of swaps, otherwise two pieces
    // are swapped which a real cube cannot do
    private static void CheckPermutationParity(int[] cornerPieces, int[] edgePieces, List<CubeIssue> issues)
    {
        if (CountSwaps(cornerPieces) % 2 == CountSwaps(edgePieces) % 2) return;

        issues.Add(new CubeIssue(
            "parity",
            "Two pieces are swapped. A real cube can never show this, so two stickers were read wrong.",
            []));
    }

    // Number of swaps needed to put the pieces back in order
    private static int CountSwaps(int[] pieces)
    {
        int swaps = 0;

        for (int i = 0; i < pieces.Length; i++)
        {
            for (int j = i + 1; j < pieces.Length; j++)
            {
                if (pieces[i] > pieces[j]) swaps++;
            }
        }

        return swaps;
    }
}
