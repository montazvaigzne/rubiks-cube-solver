using RubiksCube.Core;
using RubiksCube.Solvers;
using Xunit;

namespace RubiksCube.Tests.Solvers;

public class SolveAllTests
{
    // TEST GROUP: Solve() solves the cube and the moves it reports are the moves it made

    [Theory]
    [InlineData("R U R' U' F' U' F")]
    [InlineData("F R U' R' U' R U R' F'")]
    [InlineData("R U2 R' U' R U' R' L' U2 L U L' U L")]
    [InlineData("M2 D' M2 D2 M2 D' M2")]                      // needs an M turn in the PLL step
    [InlineData("D R' D' R D F D F' R' D' R U' R' D R")]
    [InlineData("B L U L' U' B' R U R' U' R' F R F'")]
    public void Solve_ShouldSolveTheCube_AndReportMovesThatDoIt(string scramble)
    {
        var cube = new Cube();
        MoveInterpreter.ExecuteMove(cube, scramble);

        var stages = SolverBeginner.Solve(cube);

        Assert.True(cube.IsSolved());

        // The reported moves must solve the same scramble on their own
        var replay = new Cube();
        MoveInterpreter.ExecuteMove(replay, scramble);

        foreach (var stage in stages)
        {
            MoveInterpreter.ExecuteMove(replay, string.Join(" ", stage.Moves.Select(move => move.Notation)));
        }

        Assert.True(replay.IsSolved());
    }

    [Fact]
    public void Solve_ShouldAlwaysReturnSixStagesInOrder()
    {
        var cube = new Cube();
        MoveInterpreter.ExecuteMove(cube, "R U R' U' F' U' F");

        var stages = SolverBeginner.Solve(cube);

        Assert.Equal(6, stages.Count);
        Assert.Equal(
            ["daisy", "white-cross", "first-layer", "middle-layer", "oll", "pll"],
            stages.Select(stage => stage.Key));
    }

    [Fact]
    public void DaisyStage_ShouldPutTheFourWhiteEdgesOnTheDownFace()
    {
        var cube = new Cube();
        MoveInterpreter.ExecuteMove(cube, "R U R' U' F' U' F");

        var stages = SolverBeginner.Solve(cube);

        // Replay only the daisy stage on a fresh cube
        var replay = new Cube();
        MoveInterpreter.ExecuteMove(replay, "R U R' U' F' U' F");
        MoveInterpreter.ExecuteMove(replay, string.Join(" ", stages[0].Moves.Select(move => move.Notation)));

        Assert.Equal(Color.White, replay.GetColor(28));
        Assert.Equal(Color.White, replay.GetColor(30));
        Assert.Equal(Color.White, replay.GetColor(32));
        Assert.Equal(Color.White, replay.GetColor(34));
    }

    [Fact]
    public void Timeline_ShouldHoldTheCubeAfterEveryMove()
    {
        var cube = new Cube();
        MoveInterpreter.ExecuteMove(cube, "R U R' U' F' U' F R2 D'");

        Color[] start = [.. cube.State];
        var stages = SolverBeginner.Solve(cube);

        string[] moves = [.. stages.SelectMany(stage => stage.Moves).Select(move => move.Notation)];
        var states = SolveTimeline.StatesAfter(start, moves);

        Assert.Equal(moves.Length, states.Count);

        var replay = CubeBuilder.FromStickers(start);

        for (int index = 0; index < moves.Length; index++)
        {
            MoveInterpreter.ExecuteMove(replay, moves[index]);

            Assert.Equal(replay.State, states[index]);
        }

        Assert.True(states[^1].SequenceEqual(new Cube().State));
    }

    [Fact]
    public void Solve_OnSolvedCube_ShouldReturnNoMoves()
    {
        var stages = SolverBeginner.Solve(new Cube());

        Assert.All(stages, stage => Assert.Empty(stage.Moves));
    }

    [Fact]
    public void Solve_ShouldNotRecordMovesWhenItIsNotAsked()
    {
        var cube = new Cube();
        MoveInterpreter.ExecuteMove(cube, "R U R' U'");

        Assert.Empty(cube.MoveLog);
    }

    // TEST GROUP: every move is described for the user

    [Theory]
    [InlineData("R", "Right face", "Red", "clockwise", 1)]
    [InlineData("U'", "Up face", "White", "counter-clockwise", 1)]
    [InlineData("F2", "Front face", "Green", "half turn", 2)]
    [InlineData("M", "Middle slice", "between Left and Right", "downwards", 1)]
    [InlineData("M2", "Middle slice", "between Left and Right", "half turn", 2)]
    public void Describe_ShouldNameTheFaceAndDirection(string move, string face, string colour, string direction, int quarterTurns)
    {
        var description = MoveDescriber.Describe(move);

        Assert.Equal(move, description.Notation);
        Assert.Equal(face, description.Face);
        Assert.Equal(colour, description.Colour);
        Assert.Equal(direction, description.Direction);
        Assert.Equal(quarterTurns, description.QuarterTurns);
    }

    // TEST GROUP: the recorded quarter turns are merged into readable notation

    [Fact]
    public void Simplify_ShouldMergeRepeatedTurns()
    {
        Assert.Equal(["R2"], MoveInterpreter.Simplify(["R", "R"]));
        Assert.Equal(["R'"], MoveInterpreter.Simplify(["R", "R", "R"]));
        Assert.Equal([], MoveInterpreter.Simplify(["R", "R", "R", "R"]));
        Assert.Equal(["R", "U'"], MoveInterpreter.Simplify(["R", "U'"]));
        Assert.Equal(["R2", "U"], MoveInterpreter.Simplify(["R", "R", "U"]));
    }

    [Fact]
    public void Simplify_ShouldDropTurnsThatCancelOut()
    {
        Assert.Equal([], MoveInterpreter.Simplify(["R", "R'"]));
        Assert.Equal(["U"], MoveInterpreter.Simplify(["R", "R'", "U"]));
    }
}
