using Application.Exceptions;
using Application.Users.Commands.EnsureMasterUser;
using FluentValidation;
using MediatR;

namespace Api.Security;

// Creates the first master user on startup from the Bootstrap:Master settings (MASTER_* in .env), so a new
// installation has someone who can sign in. Keycloak may still be starting, so it retries for a while.
internal sealed class MasterUserBootstrapper(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<MasterUserBootstrapper> logger) : BackgroundService
{
    private const int MaxAttempts = 30;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var master = configuration.GetSection("Bootstrap:Master");
        if (string.IsNullOrWhiteSpace(master["Email"]))
        {
            logger.LogInformation("No initial master user configured (Bootstrap:Master:Email); skipping.");
            return;
        }

        var command = new EnsureMasterUserCommand(master["FullName"], master["Email"], master["Cpf"], master["Password"]);
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var created = await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, stoppingToken);
                if (created)
                {
                    logger.LogInformation("Initial master user {Email} created. The password must be changed on the first login.",
                        command.Email);
                }

                return;
            }
            catch (ValidationException exception)
            {
                logger.LogError("Initial master user settings are invalid: {Errors}",
                    string.Join("; ", exception.Errors.Select(error => $"{error.PropertyName}: {error.ErrorMessage}")));
                return;
            }
            catch (UserConflictException exception)
            {
                logger.LogError("Cannot create the initial master user: the {Field} is already in use, probably by a " +
                    "Keycloak account left from a previous database. Delete that account in Keycloak or change MASTER_*.",
                    exception.Field);
                return;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning("Initial master user not created yet (attempt {Attempt} of {MaxAttempts}): {Reason}",
                    attempt, MaxAttempts, exception.Message);
                await Task.Delay(RetryDelay, stoppingToken);
            }
        }

        logger.LogError("Gave up creating the initial master user after {MaxAttempts} attempts.", MaxAttempts);
    }
}
