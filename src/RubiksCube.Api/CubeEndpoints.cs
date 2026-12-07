using RubiksCube.Core;
using RubiksCube.Recognition;
using RubiksCube.Solvers;

namespace RubiksCube.Api;

// The REST API the frontend talks to
public static class CubeEndpoints
{
    // The biggest photo the server accepts
    private const long MaxPhotoBytes = 4 * 1024 * 1024;

    // The six upload slots, in the order the cube stores its faces
    private static readonly (string Key, string Name)[] Slots =
    [
        ("up", "Up"),
        ("right", "Right"),
        ("front", "Front"),
        ("down", "Down"),
        ("left", "Left"),
        ("back", "Back")
    ];

    public static void MapCubeEndpoints(this WebApplication app)
    {
        app.MapGet("/api/health", () => "System is running!");

        // Six photos in, 54 recognised stickers out
        app.MapPost("/api/cube/recognize", Recognize);

        // Is this state a real cube?
        app.MapPost("/api/cube/validate", Validate);

        // Solve it and describe every move
        app.MapPost("/api/cube/solve", Solve);
    }

    private static async Task<IResult> Recognize(HttpRequest request)
    {
        if (!request.HasFormContentType)
        {
            return Error(StatusCodes.Status400BadRequest,
                "Send the six face photos as a multipart form.");
        }

        var form = await request.ReadFormAsync();

        // Read the photos in the fixed slot order, so the result does not depend on
        // the order the browser happened to send them in
        IFormFile?[] photos = new IFormFile?[Slots.Length];

        for (int slot = 0; slot < Slots.Length; slot++)
        {
            photos[slot] = form.Files[Slots[slot].Key];
        }

        if (photos.Any(photo => photo is null))
        {
            // Fallback: six unnamed photos are taken in upload order
            if (form.Files.Count == Slots.Length)
            {
                for (int slot = 0; slot < Slots.Length; slot++)
                {
                    photos[slot] = form.Files[slot];
                }
            }
            else
            {
                string missing = string.Join(", ", Slots.Where((_, slot) => photos[slot] is null).Select(s => s.Name));
                return Error(StatusCodes.Status400BadRequest, $"These faces are missing: {missing}.");
            }
        }

        List<byte[]> images = [];

        foreach (var photo in photos)
        {
            if (photo!.Length == 0)
            {
                return Error(StatusCodes.Status400BadRequest, "One of the photos is empty.");
            }

            if (photo.Length > MaxPhotoBytes)
            {
                return Error(StatusCodes.Status400BadRequest,
                    $"'{photo.FileName}' is larger than 4 MB. Please use a smaller photo.");
            }

            using var memory = new MemoryStream();
            await photo.CopyToAsync(memory);
            images.Add(memory.ToArray());
        }

        CubeRecognition recognition;

        try
        {
            recognition = CubeRecognizer.Recognize(images);
        }
        catch (CubeRecognitionException ex)
        {
            // No cube in the photo, unreadable file, photo too small
            return Error(StatusCodes.Status400BadRequest, ex.Message);
        }

        FaceResult[] faces = new FaceResult[Slots.Length];
        List<int> uncertain = [];

        for (int slot = 0; slot < Slots.Length; slot++)
        {
            var face = recognition.Faces[slot];
            int[] faceUncertain = face.Uncertain();

            uncertain.AddRange(faceUncertain.Select(index => slot * CubeBuilder.StickersPerFace + index));

            faces[slot] = new FaceResult(
                Slots[slot].Key,
                Slots[slot].Name,
                [.. face.Colors().Select(ColourName)],
                faceUncertain,
                [.. face.Warnings]);
        }

        return Results.Ok(new RecognizeResponse(faces, [.. recognition.Warnings], [.. uncertain]));
    }

    private static IResult Validate(SolveRequest request)
    {
        if (!TryReadStickers(request, out Color[] stickers, out string error))
        {
            return Error(StatusCodes.Status400BadRequest, error);
        }

        IReadOnlyList<CubeIssue> issues = CubeValidator.FindIssues(stickers);

        return Results.Ok(new ValidateResponse(issues.Count == 0, [.. issues.Select(ToDto)]));
    }

    private static IResult Solve(SolveRequest request)
    {
        if (!TryReadStickers(request, out Color[] stickers, out string error))
        {
            return Error(StatusCodes.Status400BadRequest, error);
        }

        IReadOnlyList<CubeIssue> issues = CubeValidator.FindIssues(stickers);

        if (issues.Count > 0)
        {
            // Tell the user what is wrong instead of trying to solve it
            return Results.Json(
                new ProblemResponse("This cube cannot be solved.", [.. issues.Select(ToDto)]),
                statusCode: StatusCodes.Status400BadRequest);
        }

        Cube cube = CubeBuilder.FromStickers(stickers);
        List<SolveStage> stages;

        try
        {
            stages = SolverBeginner.Solve(cube);
        }
        catch (InvalidOperationException)
        {
            // The solver could not find a solution (should not happen for a valid cube)
            return Error(StatusCodes.Status500InternalServerError,
                "The solver could not find a solution for this cube. Please check the stickers and try again.");
        }

        // The 3D animation needs the cube after every single move, so the moves are
        // replayed on a fresh copy while the endpoint builds the response
        List<string> notations =
            [.. stages.SelectMany(stage => stage.Moves).Select(description => description.Notation)];

        List<Color[]> timeline = SolveTimeline.StatesAfter(stickers, notations);

        StageDto[] stageDtos = new StageDto[stages.Count];
        int stateIndex = 0;

        for (int stage = 0; stage < stages.Count; stage++)
        {
            MoveDto[] moves = new MoveDto[stages[stage].Moves.Count];

            for (int move = 0; move < moves.Length; move++)
            {
                MoveDescription description = stages[stage].Moves[move];
                Color[] before = stateIndex == 0 ? stickers : timeline[stateIndex - 1];
                Color[] after = timeline[stateIndex++];

                // The animation shows a double turn as two single turns, so it needs
                // the cube between the two halves as well
                string[]? halfway = description.QuarterTurns == 2
                    ? [.. SolveTimeline.HalfwayState(before, description.Notation).Select(ColourName)]
                    : null;

                moves[move] = new MoveDto(
                    description.Notation,
                    description.Face,
                    description.Colour,
                    description.Direction,
                    description.QuarterTurns,
                    [.. after.Select(ColourName)],
                    halfway);
            }

            stageDtos[stage] = new StageDto(
                stages[stage].Key,
                stages[stage].Title,
                stages[stage].Hint,
                moves);
        }

        return Results.Ok(new SolveResponse(
            cube.IsSolved(),
            stageDtos.Sum(stage => stage.Moves.Length),
            [.. stickers.Select(ColourName)],
            stageDtos));
    }

    // Reads 54 colour names into the sticker array
    private static bool TryReadStickers(SolveRequest request, out Color[] stickers, out string error)
    {
        stickers = [];
        error = "";

        int expected = CubeBuilder.FaceCount * CubeBuilder.StickersPerFace;

        if (request?.Stickers is null || request.Stickers.Length != expected)
        {
            error = $"A cube needs {expected} stickers, got {request?.Stickers?.Length ?? 0}.";
            return false;
        }

        stickers = new Color[expected];

        for (int index = 0; index < expected; index++)
        {
            if (!Enum.TryParse(request.Stickers[index], ignoreCase: true, out Color colour))
            {
                error = $"'{request.Stickers[index]}' is not a colour. Use white, yellow, red, orange, blue or green.";
                return false;
            }

            stickers[index] = colour;
        }

        return true;
    }

    private static IssueDto ToDto(CubeIssue issue)
    {
        return new IssueDto(issue.Code, issue.Message, [.. issue.Stickers], issue.Face, issue.Turns);
    }

    private static string ColourName(Color color) => color.ToString().ToLowerInvariant();

    private static IResult Error(int statusCode, string message)
    {
        return Results.Json(new ProblemResponse(message, []), statusCode: statusCode);
    }
}
