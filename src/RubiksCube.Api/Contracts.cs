namespace RubiksCube.Api;

// Everything the browser sends and receives. Colours travel as text ("white", "green")
// so the frontend never has to know the order of the C# enum

public sealed record SolveRequest(string[] Stickers);

public sealed record FaceResult(
    string Key,
    string Name,
    string[] Colors,
    int[] Uncertain,
    string[] Warnings);

public sealed record RecognizeResponse(
    FaceResult[] Faces,
    string[] Warnings,
    int[] Uncertain);

public sealed record MoveDto(
    string Notation,
    string Face,
    string Colour,
    string Direction,
    int QuarterTurns,
    string[] StateAfter,
    string[]? StateHalfway);   // after the first quarter of a double turn, else null

public sealed record StageDto(
    string Key,
    string Title,
    string Hint,
    MoveDto[] Moves);

public sealed record SolveResponse(
    bool Solved,
    int TotalMoves,
    string[] StartState,
    StageDto[] Stages);

public sealed record IssueDto(
    string Code,
    string Message,
    int[] Stickers,
    int Face,     // only for "rotated": the face to turn, else -1
    int Turns);   // only for "rotated": clockwise quarter turns, else 0

public sealed record ProblemResponse(
    string Message,
    IssueDto[] Issues);

public sealed record ValidateResponse(
    bool Valid,
    IssueDto[] Issues);
