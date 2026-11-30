using Api.Errors;
using Api.OpenApi;
using Api.Security;
using Api.Seeding;
using Api.Serialization;
using Application;
using Application.Time;
using Infra;
using Scalar.AspNetCore;

// "dotnet Api.dll seed" runs the development seed (docker compose run --rm seed) instead of the web server.
var seedMode = args.Contains(DevelopmentSeed.Command);
var builder = WebApplication.CreateBuilder(args.Where(arg => arg != DevelopmentSeed.Command).ToArray());

const string FrontendPolicy = "Frontend";
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new UserStatusJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new UserProfileJsonConverter());
        // Keep the original JsonException in ModelState instead of copying its message as client-safe text.
        // ApiProblemDetails.FromModelState classifies the failure by exception type.
        options.AllowInputFormatterExceptionMessages = false;
    })
    .ConfigureApiBehaviorOptions(
        options => options.InvalidModelStateResponseFactory = ApiProblemDetails.FromModelState);
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions["traceId"] = ApiProblemDetails.TraceId(context.HttpContext));
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(BusinessTimeZone.FromId(builder.Configuration[BusinessTimeZone.ConfigurationKey]));
builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddKeycloakAuthentication();
builder.Services.AddHostedService<MasterUserBootstrapper>();
builder.Services.AddOpenApi(options => options.AddSchemaTransformer<UserStatusSchemaTransformer>());
builder.Services.AddCors(options =>
{
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    options.AddPolicy(FrontendPolicy, policy =>
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

if (seedMode)
{
    return await DevelopmentSeed.RunAsync(app.Services, app.Configuration, CancellationToken.None);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors(FrontendPolicy);
app.UseAuthentication();
app.UseAuthorization();

// The API documentation stays open in Development; the routes it describes still require a token.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapControllers();
app.Run();
return 0;

public partial class Program { }
