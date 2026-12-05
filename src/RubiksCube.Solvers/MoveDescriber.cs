using RubiksCube.Core;

namespace RubiksCube.Solvers;

// Turns a move from the solver into something the user can follow
// The solver always works with Green in front, but the name of a face is the colour
// the user sees on it, so the description uses the colours of the cube itself and
// never assumes how the user is holding it
public sealed record MoveDescription(
    string Notation,
    string Face,        // "Right face", "Middle slice" ...
    string Colour,      // "Red", "between Left and Right" ...
    string Direction,   // "clockwise", "counter-clockwise", "half turn"
    int QuarterTurns);  // 1 or 2

public static class MoveDescriber
{
    // The colours of the six faces in the project's fixed orientation
    private static readonly Dictionary<char, string> FaceColours = new()
    {
        ['U'] = "White",
        ['D'] = "Yellow",
        ['F'] = "Green",
        ['B'] = "Blue",
        ['L'] = "Orange",
        ['R'] = "Red"
    };

    private static readonly Dictionary<char, string> FaceNames = new()
    {
        ['U'] = "Up face",
        ['D'] = "Down face",
        ['F'] = "Front face",
        ['B'] = "Back face",
        ['L'] = "Left face",
        ['R'] = "Right face"
    };

    // Turns one move such as "R", "R'" or "U2" into a readable description
    public static MoveDescription Describe(string move)
    {
        char face = move[0];
        bool doubleTurn = move.Contains('2');
        bool counterClockwise = move.Contains('\'');

        int quarterTurns = doubleTurn ? 2 : 1;

        string direction;
        if (doubleTurn) direction = "half turn";
        else if (counterClockwise) direction = "counter-clockwise";
        else direction = "clockwise";

        // The M slice sits between the Left and Right faces. It follows the Left face,
        // so seen from the front the middle column goes down for M and up for M'
        if (face == 'M')
        {
            string sliceDirection = doubleTurn ? "half turn" : (counterClockwise ? "upwards" : "downwards");
            return new MoveDescription(move, "Middle slice", "between Left and Right", sliceDirection, quarterTurns);
        }

        return new MoveDescription(move, FaceNames[face], FaceColours[face], direction, quarterTurns);
    }

    public static List<MoveDescription> DescribeAll(IEnumerable<string> moves)
    {
        return [.. moves.Select(Describe)];
    }
}
