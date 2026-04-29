using LinkTracker.Bot.Configuration;
using LinkTracker.Bot.Extensions;
using LinkTracker.Bot.GrpcServices;
using LinkTracker.Bot.Interceptors;
using LinkTracker.Bot.Middleware;

DotEnvLoader.Load();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDependencies(builder.Configuration);
builder.Services.AddControllers();
builder.Services.AddGrpc(options =>
{
    options.Interceptors.Add<SecretTokenServerInterceptor>();
});
builder.Services.AddGrpcReflection();

var app = builder.Build();

app.ApplyDbMigrations();

app.UseMiddleware<SecretTokenAuthenticationMiddleware>();
app.MapControllers();
app.MapGrpcService<BotUpdatesGrpcService>();
app.MapGrpcReflectionService();

app.Run();
