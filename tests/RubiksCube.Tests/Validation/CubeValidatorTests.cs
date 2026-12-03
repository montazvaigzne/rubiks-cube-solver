using RubiksCube.Core;
using Xunit;

namespace RubiksCube.Tests.Validation;

public class CubeValidatorTests
{
    // The 54 stickers of a solved cube
    private static Color[] SolvedStickers() => [.. new Cube().State];

    // The 54 stickers after a scramble
    private static Color[] ScrambledStickers(string scramble)
    {
        var cube = new Cube();
        MoveInterpreter.ExecuteMove(cube, scramble);

        return [.. cube.State];
    }

    private static string CodeOf(IReadOnlyList<CubeIssue> issues) => string.Join(" ", issues.Select(issue => issue.Code));

    // TEST GROUP: a real cube is always accepted

    [Fact]
    public void SolvedCube_ShouldBeValid()
    {
        Assert.Empty(CubeValidator.FindIssues(SolvedStickers()));
    }

    [Theory]
    [InlineData("R U R' U' F' U' F")]
    [InlineData("F R U' R' U' R U R' F'")]
    [InlineData("R U2 R' U' R U' R' L' U2 L U L' U L")]
    [InlineData("M2 D' M2 D2 M2 D' M2")]                      // a PLL edge case full of M turns
    [InlineData("D R' D' R D F D F' R' D' R U' R' D R")]
    public void ScrambledCube_ShouldBeValid(string scramble)
    {
        Assert.Empty(CubeValidator.FindIssues(ScrambledStickers(scramble)));
    }

    // TEST GROUP: every reachable state must be accepted, so the orientation rules
    // of the corners and edges cannot be wrong for any single move
    // This is what catches an orientation table that is off by one corner

    // Only the six face turns: an M turn moves the centres too, and a cube whose centres
    // have moved cannot be solved in the fixed orientation, so it is rejected on purpose
    private static string[] AllSingleMoves()
    {
        return
        [
            .. new[] { "U", "D", "R", "L", "F", "B" }
                .SelectMany(face => new[] { "", "'", "2" }.Select(suffix => face + suffix))
        ];
    }

    public static TheoryData<string> SingleMoves
    {
        get
        {
            TheoryData<string> moves = [];

            foreach (var move in AllSingleMoves()) moves.Add(move);

            return moves;
        }
    }

    [Theory]
    [MemberData(nameof(SingleMoves))]
    public void OneMoveFromSolved_ShouldBeValid(string move)
    {
        Assert.Empty(CubeValidator.FindIssues(ScrambledStickers(move)));
    }

    [Fact]
    public void TwoMovesFromSolved_ShouldAlwaysBeValid()
    {
        foreach (var first in AllSingleMoves())
        {
            foreach (var second in AllSingleMoves())
            {
                var issues = CubeValidator.FindIssues(ScrambledStickers($"{first} {second}"));

                Assert.True(issues.Count == 0, $"{first} {second} was rejected: {CodeOf(issues)}");
            }
        }
    }

    // TEST GROUP: the checks that catch a wrong entry

    [Fact]
    public void TenthRedSticker_ShouldBeReportedAsWrongCount()
    {
        Color[] stickers = SolvedStickers();

        // The extra red is taken from the green face, so only the counts are wrong
        stickers[19] = Color.Red;

        var issues = CubeValidator.FindIssues(stickers);

        Assert.Contains("count", CodeOf(issues));
    }

    [Fact]
    public void WrongCentreColour_ShouldBeReportedAsCentre()
    {
        Color[] stickers = SolvedStickers();

        // A red sticker in the middle of the green face
        stickers[22] = Color.Red;
        stickers[13] = Color.Green;

        var issues = CubeValidator.FindIssues(stickers);

        Assert.Contains("centre", CodeOf(issues));
        Assert.Contains(issues, issue => issue.Stickers.Contains(22));
    }

    [Fact]
    public void OneFlippedEdge_ShouldBeReportedAsFlip()
    {
        Color[] stickers = SolvedStickers();

        // Swap the two stickers of the Up-Front edge (7 and 19)
        (stickers[7], stickers[19]) = (stickers[19], stickers[7]);

        var issues = CubeValidator.FindIssues(stickers);

        Assert.Equal("flip", CodeOf(issues));
    }

    [Fact]
    public void OneTwistedCorner_ShouldBeReportedAsTwist()
    {
        Color[] stickers = SolvedStickers();

        // Turn the three stickers of the Down-Front-Right corner (29, 26, 15) once
        (stickers[29], stickers[26], stickers[15]) = (stickers[26], stickers[15], stickers[29]);

        var issues = CubeValidator.FindIssues(stickers);

        Assert.Equal("twist", CodeOf(issues));
    }

    [Fact]
    public void TwoSwappedCorners_ShouldBeReportedAsParity()
    {
        Color[] stickers = SolvedStickers();

        // Swap the whole Up-Right-Front corner (8, 9, 20) with the Up-Front-Left one (6, 18, 38)
        (stickers[8], stickers[6]) = (stickers[6], stickers[8]);
        (stickers[9], stickers[18]) = (stickers[18], stickers[9]);
        (stickers[20], stickers[38]) = (stickers[38], stickers[20]);

        var issues = CubeValidator.FindIssues(stickers);

        Assert.Equal("parity", CodeOf(issues));
    }

    [Fact]
    public void ImpossibleCorner_ShouldBeReportedAsCorner()
    {
        Color[] stickers = SolvedStickers();

        // Two white stickers in one corner and two red ones in another
        // The colour counts stay correct, only the pieces are impossible
        stickers[9] = Color.White;
        stickers[6] = Color.Red;

        var issues = CubeValidator.FindIssues(stickers);

        Assert.Contains("corner", CodeOf(issues));
    }

    [Fact]
    public void WrongStickerCount_ShouldBeReportedAsSize()
    {
        Assert.Equal("size", CodeOf(CubeValidator.FindIssues(new Color[53])));
    }

    // TEST GROUP: a face photographed at the wrong angle

    // The Down face turned 180 degrees is the classic mistake: the user flips the cube
    // over towards the camera instead of away from it
    [Theory]
    [InlineData("R U F' D2 L B' U2 R' D F2 L' U B D'", 3, 2)]
    [InlineData("D R' D' R D F D F' R' D' R U' R' D R", 3, 2)]
    [InlineData("R U F' D2 L B' U2 R' D F2 L' U B D'", 0, 1)]
    [InlineData("R U F' D2 L B' U2 R' D F2 L' U B D'", 2, 3)]
    [InlineData("R U F' D2 L B' U2 R' D F2 L' U B D'", 4, 2)]
    [InlineData("F R U' R' U' R U R' F'", 1, 3)]
    [InlineData("R U2 R' U' R U' R' L' U2 L U L' U L", 5, 2)]
    public void TurnedFace_ShouldBeReportedWithTheFix(string scramble, int face, int photoTurns)
    {
        Color[] photographed = CubeValidator.TurnFace(ScrambledStickers(scramble), face, photoTurns);

        var issues = CubeValidator.FindIssues(photographed);

        var issue = Assert.Single(issues);
        Assert.Equal("rotated", issue.Code);
        Assert.Equal(face, issue.Face);
        Assert.Equal((4 - photoTurns) % 4, issue.Turns);
        Assert.Contains(CubeValidator.FaceNames[face], issue.Message);

        // Applying the suggested fix gives a valid cube
        Assert.Empty(CubeValidator.FindIssues(CubeValidator.TurnFace(photographed, issue.Face, issue.Turns)));
    }

    [Fact]
    public void TwoTurnedFaces_ShouldBothBeReported()
    {
        Color[] cube = ScrambledStickers("R U F' D2 L B' U2 R' D F2 L' U B D'");
        cube = CubeValidator.TurnFace(cube, 0, 2);
        cube = CubeValidator.TurnFace(cube, 3, 1);

        var issues = CubeValidator.FindIssues(cube);

        Assert.Equal("rotated rotated", CodeOf(issues));
        Assert.Equal([0, 3], issues.Select(issue => issue.Face));
        Assert.Equal([2, 3], issues.Select(issue => issue.Turns));
    }

    // TEST GROUP: reading the pieces

    [Fact]
    public void SolvedCube_ShouldReadThePiecesInOrder()
    {
        for (int piece = 0; piece < CubePieces.CornerColors.Length; piece++)
        {
            Assert.Equal(piece, CubePieces.FindCornerPiece(
                CubePieces.CornerColors[piece][0],
                CubePieces.CornerColors[piece][1],
                CubePieces.CornerColors[piece][2]));
        }

        for (int piece = 0; piece < CubePieces.EdgeColors.Length; piece++)
        {
            Assert.Equal(piece, CubePieces.FindEdgePiece(
                CubePieces.EdgeColors[piece][0],
                CubePieces.EdgeColors[piece][1]));
        }
    }

    [Fact]
    public void EdgeWithTwoEqualColours_ShouldNotExist()
    {
        Assert.Equal(-1, CubePieces.FindEdgePiece(Color.Red, Color.Red));
    }
}
