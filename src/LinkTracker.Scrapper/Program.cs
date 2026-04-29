using LinkTracker.Scrapper.Configuration;
using LinkTracker.Scrapper.Extensions;
using LinkTracker.Scrapper.Middleware;
using LinkTracker.Scrapper.Presenters.GrpcServices;

DotEnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDependencies(builder.Configuration);

var app = builder.Build();

app.ApplyDbMigrations();

app.UseMiddleware<SecretTokenAuthenticationMiddleware>();
app.MapControllers();
app.MapGrpcService<ScrapperGrpcService>();
app.MapGrpcReflectionService();

app.Run();
