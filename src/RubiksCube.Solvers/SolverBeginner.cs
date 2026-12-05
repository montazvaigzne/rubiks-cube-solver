using RubiksCube.Core;

namespace RubiksCube.Solvers;

public class SolverBeginner
{
    // Solves the whole cube and returns the moves grouped by stage
    // The cube is left in the solved state. Throws when the cube cannot be solved,
    // which only happens when the state is not a real cube (see CubeValidator)
    public static List<SolveStage> Solve(Cube cube)
    {
        List<SolveStage> stages = [];

        // A cube whose white cross is already in place does not need the daisy detour,
        // and building one would only move the cross away and bring it back
        if (!IsWhiteCrossSolved(cube))
        {
            stages.Add(RunStage(cube, "daisy", "1. Daisy",
                "Put the four white edge stickers around the yellow centre on the bottom.", SolveDaisy));
        }

        stages.AddRange(
        [
            RunStage(cube, "white-cross", "2. White cross",
                "Bring the four white edge stickers next to the white centre.", SolveWhiteCross),

            RunStage(cube, "first-layer", "3. White corners",
                "Insert the four white corners to finish the first layer.", SolveFirstLayer),

            RunStage(cube, "middle-layer", "4. Second layer",
                "Insert the four edges that have no white or yellow.", SolveMiddleLayer),

            RunStage(cube, "oll", "5. Yellow face",
                "2-look OLL: first the yellow edges, then the yellow corners.", SolveOLL),

            RunStage(cube, "pll", "6. Last layer pieces",
                "2-look PLL: first the corners, then the edges.", SolvePLL)
        ]);

        // The solver must never hand back a solution that does not solve the cube
        if (!cube.IsSolved())
        {
            throw new InvalidOperationException("The solver could not solve this cube.");
        }

        return stages;
    }

    // Runs one stage and collects the moves it made
    private static SolveStage RunStage(Cube cube, string key, string title, string hint, Action<Cube> solve)
    {
        cube.MoveLog.Clear();
        cube.RecordMoves = true;
        solve(cube);
        cube.RecordMoves = false;

        // The cube records single quarter turns, the user reads merged ones
        List<string> moves = MoveInterpreter.Simplify(cube.MoveLog);

        return new SolveStage(key, title, hint, MoveDescriber.DescribeAll(moves));
    }

    // Finds the edge piece on the cube that matches the two specified colors
    public static (int, int) FindEdge(Cube cube, Color color1, Color color2)
    {
        // Iterate through all edge positions defined in CubeMap
        foreach (var edge in CubeMap.EdgePositions)
        {
            if (IsEdgeMatch(cube, edge[0], edge[1], color1, color2))
            {
                return (edge[0], edge[1]);
            }
        }

        return (-1, -1); // If no matching edge is found, return an invalid index pair
    }

    // Checks if the colors at the specified indices of the cube match the given colors, regardless of order
    private static bool IsEdgeMatch(Cube cube, int index1, int index2, Color color1, Color color2)
    {
        if ((cube.GetColor(index1) == color1 && cube.GetColor(index2) == color2) ||
           (cube.GetColor(index1) == color2 && cube.GetColor(index2) == color1))
        {
            return true;
        }
        return false;
    }

    // Checks if the colors at the specified indices of the cube match the given colors, regardless of order    
    private static bool IsCornerMatch(Cube cube, int index1, int index2, int index3, Color color1, Color color2, Color color3)
    {
        var colors = new[] { cube.GetColor(index1), cube.GetColor(index2), cube.GetColor(index3) };
        return colors.Contains(color1) && colors.Contains(color2) && colors.Contains(color3);
    }

    // Finds the corner piece on the cube that matches the three specified colors
    public static (int, int, int) FindCorner(Cube cube, Color color1, Color color2, Color color3)
    {
        foreach (var corner in CubeMap.CornerPositions)
        {
            if (IsCornerMatch(cube, corner[0], corner[1], corner[2], color1, color2, color3))
            {
                return (corner[0], corner[1], corner[2]);
            }
        }

        return (-1, -1, -1);
    }

    //Helper method to rotate the Down face until the specified index is free of a white edge piece
    public static void FreeUpSpace(Cube cube, int index)
    {
        while (cube.GetColor(index) == Color.White) cube.MoveD(true);
    }
    // Solves the Daisy pattern on the cube, ensuring that all four white edge pieces are positioned correctly on the Down face
    public static void SolveDaisy(Cube cube)
    {
        int failsafe = 0;

        while (!(cube.GetColor(28) == Color.White && cube.GetColor(30) == Color.White &&
                 cube.GetColor(32) == Color.White && cube.GetColor(34) == Color.White))
        {
            if (++failsafe > 50) break; // Failsafe to prevent infinite loops

            bool movedAnEdge = false;

            foreach (var edge in CubeMap.EdgePositions)
            {
                int wIdx = cube.GetColor(edge[0]) == Color.White ? edge[0] :
                          (cube.GetColor(edge[1]) == Color.White ? edge[1] : -1);

                if (wIdx == -1) continue;
                if (wIdx == 28 || wIdx == 30 || wIdx == 32 || wIdx == 34) continue;

                // Use ONLY wIdx to decide what to do
                switch (wIdx)
                {
                    // 1. DIRECT DROPS FROM MIDDLE LAYER TO DAISY
                    case 12: FreeUpSpace(cube, 28); cube.MoveF(true); break;
                    case 14: FreeUpSpace(cube, 34); cube.MoveB(true); break;
                    case 21: FreeUpSpace(cube, 30); cube.MoveL(true); break;
                    case 23: FreeUpSpace(cube, 32); cube.MoveR(true); break;

                    case 39: FreeUpSpace(cube, 34); cube.MoveB(false); break;
                    case 41: FreeUpSpace(cube, 28); cube.MoveF(false); break;
                    case 48: FreeUpSpace(cube, 32); cube.MoveR(true); break; //added a fix here, it was previously cube.MoveL(false) // right version:cube.MoveR(true);
                    case 50: FreeUpSpace(cube, 30); cube.MoveL(false); break; //added a fix here, it was previously cube.MoveR(false); //right version:cube.MoveL(false);


                    // 2. DIRECT DROPS FROM UP FACE (Facing UP)
                    case 7: FreeUpSpace(cube, 28); cube.MoveF(true); cube.MoveF(true); break;
                    case 5: FreeUpSpace(cube, 32); cube.MoveR(true); cube.MoveR(true); break;
                    case 1: FreeUpSpace(cube, 34); cube.MoveB(true); cube.MoveB(true); break;
                    case 3: FreeUpSpace(cube, 30); cube.MoveL(true); cube.MoveL(true); break;


                    // 3. CHAINED MOVES (Move to middle layer, then drop immediately)
                    case 19: cube.MoveF(false); FreeUpSpace(cube, 30); cube.MoveL(true); break;
                    case 10: cube.MoveR(false); FreeUpSpace(cube, 28); cube.MoveF(true); break;
                    case 46: cube.MoveB(false); FreeUpSpace(cube, 32); cube.MoveL(true); break;
                    case 37: cube.MoveL(true); FreeUpSpace(cube, 28); cube.MoveF(false); break;

                    // Bottom layer facing sideways (Push up to Middle, then drop immediately)
                    case 25: cube.MoveF(true); FreeUpSpace(cube, 30); cube.MoveL(true); break;
                    case 16: cube.MoveR(true); FreeUpSpace(cube, 28); cube.MoveF(true); break;
                    case 52: cube.MoveB(true); FreeUpSpace(cube, 32); cube.MoveR(true); break;
                    case 43: cube.MoveL(true); FreeUpSpace(cube, 28); cube.MoveF(false); break;
                }

                movedAnEdge = true;
                break; // Restart the while loop to re-evaluate
            }

            if (!movedAnEdge) break;
        }
    }

    // Checks if the white cross is already solved (all 4 edges are in place)
    // Public because Solve() uses it to decide whether the daisy stage is needed
    public static bool IsWhiteCrossSolved(Cube cube)
    {
        return cube.GetColor(7) == Color.White && cube.GetColor(19) == Color.Green &&
               cube.GetColor(5) == Color.White && cube.GetColor(10) == Color.Red &&
               cube.GetColor(1) == Color.White && cube.GetColor(46) == Color.Blue &&
               cube.GetColor(3) == Color.White && cube.GetColor(37) == Color.Orange;
    }

    // Main method to solve the white cross on the cube
    public static void SolveWhiteCross(Cube cube)
    {
        // If the cross is already solved, we don't need to do anything
        if (IsWhiteCrossSolved(cube)) return;

        // Ensure Daisy is built first
        SolveDaisy(cube);

        // 1. Insert Front edge (White-Green)
        // Rotate D until the side color at 25 is Green AND the bottom color at 28 is White
        while (cube.GetColor(25) != Color.Green || cube.GetColor(28) != Color.White)
        {
            cube.MoveD(true);
        }
        // Insert to Up face
        cube.MoveF(true);
        cube.MoveF(true);
        
        // 2. Insert Right edge (White-Red)
        // Rotate D until the side color at 16 is Red AND the bottom color at 32 is White
        while (cube.GetColor(16) != Color.Red || cube.GetColor(32) != Color.White)
        {
            cube.MoveD(true);
        }
        // Insert to Up face
        cube.MoveR(true);
        cube.MoveR(true);

        // 3. Insert Back edge (White-Blue)
        // Rotate D until the side color at 52 is Blue AND the bottom color at 34 is White
        while (cube.GetColor(52) != Color.Blue || cube.GetColor(34) != Color.White)
        {
            cube.MoveD(true);
        }
        // Insert to Up face
        cube.MoveB(true);
        cube.MoveB(true);

        // 4. Insert Left edge (White-Orange)
        // Rotate D until the side color at 43 is Orange AND the bottom color at 30 is White
        while (cube.GetColor(43) != Color.Orange || cube.GetColor(30) != Color.White)
        {
            cube.MoveD(true);
        }
        // Insert to Up face
        cube.MoveL(true);
        cube.MoveL(true);
    }

    // Main method to solve all 4 white corners of the first layer
    public static void SolveFirstLayer(Cube cube)
    {
        // 1. White-Green-Red corner (Front-Right)
        // U layer: Up(8), Front(20), Right(9)
        // D layer: Down(29), Front(26), Side=Right(15)
        SolveCorner(cube, Color.Green, Color.Red,
            8, 20, 9,
            29, 26, 15,
            "R' D D R D R' D' R", "F D F'", "R' D' R");

        // 2. White-Green-Orange corner (Front-Left)
        // U layer: Up(6), Front(18), Right(38) (Right here means the side face of the corner)
        // D layer: Down(27), Front(24), Side=Left(44)
        SolveCorner(cube, Color.Green, Color.Orange,
            6, 18, 38,
            27, 24, 44,
            "F' D D F D F' D' F", "F' D' F", "L D L'");

        // 3. White-Blue-Orange corner (Back-Left)
        // U layer: Up(0), Front(47), Right(36)
        // D layer: Down(33), Front(53), Side=Left(42)
        SolveCorner(cube, Color.Blue, Color.Orange,
            0, 47, 36,
            33, 53, 42,
            "L' D D L D L' D' L", "B D B'", "L' D' L");

        // 4. White-Blue-Red corner (Back-Right)
        // U layer: Up(2), Front(45), Right(11)
        // D layer: Down(35), Front(51), Side=Right(17)
        SolveCorner(cube, Color.Blue, Color.Red,
            2, 45, 11,
            35, 51, 17,
            "B' D D B D B' D' B", "B' D' B", "R D R'");
    }

    // Helper method to find, position, and insert a specific corner piece
    private static void SolveCorner(Cube cube, Color colorF, Color colorR,
                                    int uUp, int uFront, int uRight,       // U layer target (e.g., 8, 20, 9)
                                    int dDown, int dFront, int dSide,      // D layer target (e.g., 29, 26, 15)
                                    string algWhiteDown, string algWhiteFront, string algWhiteRight)
    {
        int failsafe = 0;

        // Check if the corner is already solved (using U layer targets)
        while (!(cube.GetColor(uUp) == Color.White &&
                 cube.GetColor(uFront) == colorF &&
                 cube.GetColor(uRight) == colorR))
        {
            if (++failsafe > 100) break;

            var pos = FindCorner(cube, Color.White, colorF, colorR);

            // Check if the corner is in the Up layer (0-8)
            bool inULayer = (pos.Item1 <= 8 || pos.Item2 <= 8 || pos.Item3 <= 8);

            if (inULayer)
            {
                EjectCorner(cube, pos);
            }
            else
            {
                // If in D layer, rotate D until it aligns with the target D coordinates
                while (!((pos.Item1 == dDown || pos.Item2 == dDown || pos.Item3 == dDown) &&
                         (pos.Item1 == dFront || pos.Item2 == dFront || pos.Item3 == dFront) &&
                         (pos.Item1 == dSide || pos.Item2 == dSide || pos.Item3 == dSide)))
                {
                    cube.MoveD(true);
                    pos = FindCorner(cube, Color.White, colorF, colorR);
                }

                // Now bring it UP to the target U coordinates based on orientation
                // Check which D-index has the white color
                if (cube.GetColor(dDown) == Color.White)
                {
                    // White is on the Down face
                    MoveInterpreter.ExecuteMove(cube, algWhiteDown);
                }
                else if (cube.GetColor(dFront) == Color.White)
                {
                    // White is on the Front/Back face
                    MoveInterpreter.ExecuteMove(cube, algWhiteFront);
                }
                else
                {
                    // White is on the Side face
                    MoveInterpreter.ExecuteMove(cube, algWhiteRight);
                }
            }
        }
    }

    // Takes a corner out of the Up layer and puts it down in the Down layer,
    // so it can be rotated and inserted normally
    private static void EjectCorner(Cube cube, (int, int, int) pos)
    {
        if (pos == (8, 9, 20)) MoveInterpreter.ExecuteMove(cube, "R' D R");       // Up-Right-Front
        else if (pos == (6, 18, 38)) MoveInterpreter.ExecuteMove(cube, "L D L'"); // Up-Front-Left
        else if (pos == (2, 45, 11)) MoveInterpreter.ExecuteMove(cube, "R D R'"); // Up-Back-Right
        else MoveInterpreter.ExecuteMove(cube, "L' D L");                         // Up-Left-Back
    }

    // Main method to solve the middle (second) layer
    // Assumes the white cross and the first layer are already solved
    public static void SolveMiddleLayer(Cube cube)
    {
        // 1. White-Green-Red edge (Front-Right)
        // Target: Front(23)=Green, Right(12)=Red
        SolveMiddleEdge(cube, Color.Green, Color.Red,
            23, 12,
            "D F D' F' D' R' D R",       // Green is on the Down face
            "D' R' D R D F D' F'");      // Red is on the Down face

        // 2. White-Green-Orange edge (Front-Left)
        // Target: Front(21)=Green, Left(41)=Orange
        SolveMiddleEdge(cube, Color.Green, Color.Orange,
            21, 41,
            "D' F' D F D L D' L'",       // Green is on the Down face
            "D L D' L' D' F' D F");      // Orange is on the Down face

        // 3. White-Blue-Red edge (Back-Right)
        // Target: Right(14)=Red, Back(48)=Blue
        SolveMiddleEdge(cube, Color.Red, Color.Blue,
            14, 48,
            "D R D' R' D' B' D B",       // Red is on the Down face
            "D' B' D B D R D' R'");      // Blue is on the Down face

        // 4. White-Blue-Orange edge (Back-Left)
        // Target: Left(39)=Orange, Back(50)=Blue
        SolveMiddleEdge(cube, Color.Orange, Color.Blue,
            39, 50,
            "D' L' D L D B D' B'",       // Orange is on the Down face
            "D B D' B' D' L' D L");      // Blue is on the Down face
    }

    // Helper method to find, position, and insert a specific middle-layer edge
    private static void SolveMiddleEdge(Cube cube, Color color1, Color color2,
                                        int targetIndex1, int targetIndex2,   // Middle-layer target (e.g., 23, 12)
                                        string algColor1Down, string algColor2Down)
    {
        int failsafe = 0;

        // Check if the edge is already solved (correct slot and correct orientation)
        while (!(cube.GetColor(targetIndex1) == color1 && cube.GetColor(targetIndex2) == color2))
        {
            if (++failsafe > 100) break;

            var pos = FindEdge(cube, color1, color2);

            // If the edge is stuck in one of the 4 middle-layer slots (FR, FL, BR, BL),
            // take it out to the Down layer first
            if (pos == (23, 12) || pos == (21, 41) || pos == (14, 48) || pos == (39, 50))
            {
                EjectMiddleEdge(cube, pos);
                continue;
            }

            // The edge is in the Down layer: rotate D until its side color matches the side center.
            // D slots: DF side=25 center=22, DR side=16 center=13, DB side=52 center=49, DL side=43 center=40
            int down;

            while (true)
            {
                // Remember which index is on the Down face, so we know which color to check later
                if (pos == (25, 28)) // Down-Front
                {
                    down = 28;
                    if (cube.GetColor(25) == cube.GetColor(22)) break;
                }
                else if (pos == (32, 16)) // Down-Right
                {
                    down = 32;
                    if (cube.GetColor(16) == cube.GetColor(13)) break;
                }
                else if (pos == (34, 52)) // Down-Back
                {
                    down = 34;
                    if (cube.GetColor(52) == cube.GetColor(49)) break;
                }
                else // Down-Left
                {
                    down = 30;
                    if (cube.GetColor(43) == cube.GetColor(40)) break;
                }

                cube.MoveD(true);
                pos = FindEdge(cube, color1, color2);
            }

            // Insert it into its slot using the algorithm that matches the color on the Down face
            if (cube.GetColor(down) == color1)
            {
                MoveInterpreter.ExecuteMove(cube, algColor1Down);
            }
            else
            {
                MoveInterpreter.ExecuteMove(cube, algColor2Down);
            }
        }
    }

    // Takes an edge out of a middle-layer slot and puts it back in the Down layer.
    // Uses the insert algorithm of that slot, so the already solved pieces stay intact.
    private static void EjectMiddleEdge(Cube cube, (int, int) pos)
    {
        if (pos == (23, 12)) MoveInterpreter.ExecuteMove(cube, "D' R' D R D F D' F'"); // Front-Right
        else if (pos == (21, 41)) MoveInterpreter.ExecuteMove(cube, "D L D' L' D' F' D F"); // Front-Left
        else if (pos == (14, 48)) MoveInterpreter.ExecuteMove(cube, "D' B' D B D R D' R'"); // Back-Right
        else MoveInterpreter.ExecuteMove(cube, "D' L' D L D B D' B'");                  // Back-Left
    }

    // Main method to solve OLL (orientation of the last layer)
    // Assumes the first two layers are already solved
    public static void SolveOLL(Cube cube)
    {
        SolveYellowCross(cube);
        SolveYellowCorners(cube);
    }

    // Orients the 4 yellow edges, so they form the yellow cross on the Down face
    private static void SolveYellowCross(Cube cube)
    {
        int failsafe = 0;

        // Check if all 4 Down edges have yellow on the Down face (28, 32, 34, 30)
        while (!(cube.GetColor(28) == Color.Yellow && cube.GetColor(32) == Color.Yellow &&
                 cube.GetColor(34) == Color.Yellow && cube.GetColor(30) == Color.Yellow))
        {
            if (++failsafe > 20) break;

            // Look up the edge case and its position, then execute that algorithm
            string alg = OllAlgorithms.EdgeLookup[OllAlgorithms.EdgeSignature(cube)];
            MoveInterpreter.ExecuteMove(cube, alg);
        }
    }

    // Orients the 4 yellow corners, so the whole Down face becomes yellow
    private static void SolveYellowCorners(Cube cube)
    {
        int failsafe = 0;

        // Check if all 4 Down corners have yellow on the Down face (29, 27, 33, 35)
        while (!(cube.GetColor(29) == Color.Yellow && cube.GetColor(27) == Color.Yellow &&
                 cube.GetColor(33) == Color.Yellow && cube.GetColor(35) == Color.Yellow))
        {
            if (++failsafe > 20) break;

            // Look up the corner case and its position, then execute that algorithm
            string alg = OllAlgorithms.CornerLookup[OllAlgorithms.CornerSignature(cube)];
            MoveInterpreter.ExecuteMove(cube, alg);
        }
    }

    // Main method to solve PLL (permutation of the last layer)
    // Assumes the first two layers are solved and the Down face is already yellow (OLL done)
    public static void SolvePLL(Cube cube)
    {
        SolveCornerPermutation(cube);
        SolveEdgePermutation(cube);
    }

    // Puts the 4 yellow corners in their correct slots
    private static void SolveCornerPermutation(Cube cube)
    {
        // The corners can only be in 24 permutations, so the lookup already has
        // the shortest sequence for the current permutation
        string signature = PllAlgorithms.CornerSignature(cube);
        MoveInterpreter.ExecuteMove(cube, PllAlgorithms.CornerLookup[signature]);
    }

    // Puts the 4 yellow edges in their correct slots
    private static void SolveEdgePermutation(Cube cube)
    {
        // Edge algorithms keep the corners in place, so the solved corners stay solved
        string signature = PllAlgorithms.EdgeSignature(cube);
        MoveInterpreter.ExecuteMove(cube, PllAlgorithms.EdgeLookup[signature]);
    }
}
