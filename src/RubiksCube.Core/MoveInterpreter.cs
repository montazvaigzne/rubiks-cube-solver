namespace RubiksCube.Core;

public static class MoveInterpreter
{
    // Method to execute one or more moves on the cube based on the move string
    // (e.g. "R", "R'", "R2", or a whole sequence like "R2 D' F")
    public static void ExecuteMove(Cube cube, string moves)
    {
        if (string.IsNullOrWhiteSpace(moves)) return;

        foreach (var move in moves.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            // Check if the move is clockwise or counter-clockwise
            bool clockwise = !move.Contains('\'');

            // A "2" suffix means a double turn (the face is rotated twice)
            int turns = move.Contains('2') ? 2 : 1;

            // Get the face character (U, R, F, D, L, B)
            char face = move[0];

            for (int i = 0; i < turns; i++)
            {
                switch (face)
                {
                    case 'U': cube.MoveU(clockwise); break;
                    case 'D': cube.MoveD(clockwise); break;
                    case 'R': cube.MoveR(clockwise); break;
                    case 'L': cube.MoveL(clockwise); break;
                    case 'M': cube.MoveM(clockwise); break;
                    case 'F': cube.MoveF(clockwise); break;
                    case 'B': cube.MoveB(clockwise); break;
                }
            }
        }
    }

    // Merges runs of quarter turns of the same face into one move:
    // "R R" -> "R2", "R R R" -> "R'", "R R R R" -> nothing
    // The solver records single quarter turns, this turns them into readable notation
    public static List<string> Simplify(IEnumerable<string> turns)
    {
        List<string> result = [];
        char? currentFace = null;
        int quarterTurns = 0;

        foreach (var move in turns)
        {
            char face = move[0];

            // How many clockwise quarter turns this move means: R = 1, R2 = 2, R' = 3
            int amount = 1;
            if (move.Contains('2')) amount = 2;
            else if (move.Contains('\'')) amount = 3;

            if (face != currentFace && currentFace is not null)
            {
                AddMerged(result, currentFace.Value, quarterTurns);
                quarterTurns = 0;
            }

            currentFace = face;
            quarterTurns = (quarterTurns + amount) % 4;
        }

        if (currentFace is not null) AddMerged(result, currentFace.Value, quarterTurns);

        return result;
    }

    // Writes one merged move for a face that was turned 0-3 times clockwise
    private static void AddMerged(List<string> result, char face, int quarterTurns)
    {
        if (quarterTurns == 0) return;              // the turns cancel each other out

        if (quarterTurns == 1) result.Add(face.ToString());
        else if (quarterTurns == 2) result.Add(face + "2");
        else result.Add(face + "'");
    }

    // Returns the inverse of a move sequence (e.g. "R U2 F'" -> "F U2 R'")
    public static string Invert(string moves)
    {
        return string.Join(" ", moves
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Reverse()
            .Select(move =>
            {
                // A double turn is its own inverse
                if (move.Contains('2')) return move[0] + "2";

                return move.Contains('\'') ? move[0].ToString() : move + "'";
            }));
    }
}
