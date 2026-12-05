using RubiksCube.Core;

namespace RubiksCube.Solvers;

// Replays the reported moves on a copy of the cube and returns the 54 stickers
// after every single move
//
// The 3D animation in the browser uses these states instead of its own move logic,
// so the browser never needs a copy of the move rules. The picture always shows
// exactly the cube the C# engine has
public static class SolveTimeline
{
    public static List<Color[]> StatesAfter(IReadOnlyList<Color> start, IEnumerable<string> moves)
    {
        Cube cube = CubeBuilder.FromStickers(start);
        List<Color[]> states = [];

        foreach (string move in moves)
        {
            MoveInterpreter.ExecuteMove(cube, move);
            states.Add([.. cube.State]);
        }

        return states;
    }

    // The cube after only the first quarter of a double turn such as "D2": one
    // clockwise "D". The browser animates the first half the same way
    public static Color[] HalfwayState(IReadOnlyList<Color> before, string doubleMove)
    {
        Cube cube = CubeBuilder.FromStickers(before);
        MoveInterpreter.ExecuteMove(cube, doubleMove[0].ToString());

        return [.. cube.State];
    }
}
