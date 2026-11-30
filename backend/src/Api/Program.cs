using Api.Errors;
using Api.OpenApi;
using Api.Serialization;
using Application;
using Application.Time;
using Infra;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

const string FrontendPolicy = "Frontend";
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new UserStatusJsonConverter());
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
builder.Services.AddOpenApi(options => options.AddSchemaTransformer<UserStatusSchemaTransformer>());
builder.Services.AddCors(options =>
{
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    options.AddPolicy(FrontendPolicy, policy =>
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors(FrontendPolicy);
app.MapControllers();
app.Run();

public partial class Program { }
