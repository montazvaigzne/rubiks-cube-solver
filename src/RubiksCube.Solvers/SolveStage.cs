namespace RubiksCube.Solvers;

// One stage of the beginner method together with the moves it needed
// The UI shows these one after another, and the moves are already merged
// into standard notation (R, R', R2, U, M2 ...)
public sealed record SolveStage(string Key, string Title, string Hint, IReadOnlyList<MoveDescription> Moves);
