using RubiksCube.Api;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// The frontend is plain HTML/CSS/JS in wwwroot, so it is served from the same port
// as the API and the browser never needs CORS or a second server
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapCubeEndpoints();

app.Run();
