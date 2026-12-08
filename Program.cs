using ServicePractice.Services;
using Microsoft.EntityFrameworkCore;
using ServicePractice.Data;
using ServicePractice.Models;
var builder = WebApplication.CreateBuilder(args);


// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddHttpClient();
builder.Services.AddScoped<ExternalApiService>();

string connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Database connection string is missing.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));
builder.Services.AddScoped<DiscordWebhookService>();
builder.Services.AddHostedService<NotificationWorker>();
builder.Services.AddSingleton<MatchResultFormatter>();
builder.Services.AddSingleton<ScoringCalculator>();
builder.Services.AddSingleton<StandingsCalculator>();
builder.Services.AddScoped<TournamentDiscoveryService>();
builder.Services.AddScoped<DiscordBotService>();
builder.Services.AddHttpClient<SimulationService>(client =>
{
    client.BaseAddress = new Uri("http://127.0.0.1:8000/");
    client.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddScoped<MatchResultService>();
builder.Services.AddScoped<HistoricalDataService>();
var app = builder.Build();
Console.WriteLine($"ARGS: {string.Join(", ", args)}");
if (args.Contains("--test-discord"))
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider
    .GetRequiredService<ILoggerFactory>()
    .CreateLogger("DiscordTest");
    var discordBot = scope.ServiceProvider
        .GetRequiredService<DiscordBotService>();
    var channels   = await discordBot.GetChannelsAsync();
     foreach (var channel in channels )
        {
            logger.LogInformation(
                "Channel: {Name} | ID: {Id} | Type: {Type}",
                channel.Name,
                channel.Id,
                channel.Type
            );
            return;
        }
}

if (args.Contains("--test-create-channel"))
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider
    .GetRequiredService<ILoggerFactory>()
    .CreateLogger("DiscordTest");
    var discordBot = scope.ServiceProvider
        .GetRequiredService<DiscordBotService>();
    var channel   = await discordBot.CreateChannelAsync("test-pubg-channel");
     
            logger.LogInformation(
                "Channel: {Name} | ID: {Id} | Type: {Type}",
                channel.Name,
                channel.Id,
                channel.Type
            );
            
        return;
}


if (args.Contains("--test-get-or-create-channel"))
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider
    .GetRequiredService<ILoggerFactory>()
    .CreateLogger("DiscordTest");
    var discordBot = scope.ServiceProvider
        .GetRequiredService<DiscordBotService>();
    var channel   = await discordBot.GetOrCreateChannelAsync("test-pubg-new");
     
            logger.LogInformation(
                "Channel: {Name} | ID: {Id} | Type: {Type}",
                channel.Name,
                channel.Id,
                channel.Type
            );
            
        return;
}
if (args.Contains("--test-send-message"))
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider
    .GetRequiredService<ILoggerFactory>()
    .CreateLogger("DiscordTest");
    var discordBot = scope.ServiceProvider
        .GetRequiredService<DiscordBotService>();
    var channel   = await discordBot.GetOrCreateChannelAsync("test-pubg-new");
     
            logger.LogInformation(
                "Channel: {Name} | ID: {Id} | Type: {Type}",
                channel.Name,
                channel.Id,
                channel.Type
            );
    string message = "PUBG Bot Test - Hello World!";
    
    await discordBot.SendMessageAsync(channel.Id,message);

    logger.LogInformation(
    "Message sent successfully to {ChannelName}",
    channel.Name
    );
    return;
}
//testing auto discovery tournamentId

if (args.Contains("--test-discovery"))
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider
    .GetRequiredService<ILoggerFactory>()
    .CreateLogger("TournamentDiscoveryTest");

    var discovery = scope.ServiceProvider
        .GetRequiredService<TournamentDiscoveryService>();

    string apiKey = app.Configuration["Pubg:ApiKey"]
        ?? throw new InvalidOperationException("API Key missing");

    string eventName =
        app.Configuration["Pubg:TournamentSearch:Event"]
        ?? throw new InvalidOperationException("Event missing");

    int year = app.Configuration.GetValue<int>(
        "Pubg:TournamentSearch:Year");

    
using var cts = new CancellationTokenSource();

ConsoleCancelEventHandler cancelHandler = (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

Console.CancelKeyPress += cancelHandler;

try
{
    using var timer = new PeriodicTimer(
        TimeSpan.FromSeconds(10)
    );

    for (int poll = 1; poll <= 3; poll++)
    {
        if (cts.IsCancellationRequested)
            break;

        try
        {
            var tournaments = await discovery.FindCandidatesAsync(
                apiKey,
                eventName,
                year,
                cts.Token
            );

            logger.LogInformation(
                "Poll {Poll}/{Total} | Candidates: {Count}",
                poll,
                3,
                tournaments.Count
            );

            foreach (var tournament in tournaments)
            {
                logger.LogInformation(
                    "Candidate: {TournamentId}",
                    tournament.Id
                );
            }
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(
            ex,
            "Tournament Discovery failed at Poll {Poll}",
            poll
    );
        }

        if (poll < 3)
        {
            await timer.WaitForNextTickAsync(cts.Token);
        }
    }
}
catch (OperationCanceledException) when (cts.IsCancellationRequested)
{
    Console.WriteLine("Polling cancelled.");
}
finally
{
    Console.CancelKeyPress -= cancelHandler;
}

return;

}

if (args.Contains("--test-simulation"))
{
    using var scope = app.Services.CreateScope();

    var simulationService = scope.ServiceProvider
        .GetRequiredService<SimulationService>();

    var request = new SimulationRequest
    {
        HistoricalScores = new()
        {
            { "MiTH", new() { 15, 8, 3, 12, 7 } },
            { "BRU", new() { 3, 12, 0, 18, 10 } },
            { "SP", new() { 7, 20, 4, 8, 11 } }
        },

        CurrentScores = new()
        {
            { "MiTH", 45 },
            { "BRU", 32 },
            { "SP", 38 }
        },

        RemainingMatches = 3,
        QualifiedSlots = 2,
        NumSimulations = 1000
    };

    var result = await simulationService.SimulateAsync(request);

    Console.WriteLine("=== MONACO SIMULATION ===");

    foreach (var team in result.Probability)
    {
        Console.WriteLine($"{team.Key}: {team.Value:F2}%");
    }

    Console.WriteLine($"Mean Cutoff: {result.Cutoff.Mean:F2}");
    Console.WriteLine($"Median Cutoff: {result.Cutoff.Median:F2}");
    Console.WriteLine($"P90 Cutoff: {result.Cutoff.P90:F2}");

    return;
}

if (args.Contains("--test-historical"))
{
    using var scope = app.Services.CreateScope();

    var externalApiService = scope.ServiceProvider
        .GetRequiredService<ExternalApiService>();

    var historicalDataService = scope.ServiceProvider
        .GetRequiredService<HistoricalDataService>();

    var simulationService = scope.ServiceProvider
        .GetRequiredService<SimulationService>();

    string tournamentId = "as-pgc26sf";

    string apiKey = app.Configuration["Pubg:ApiKey"]
        ?? throw new InvalidOperationException("API Key missing");

    var tournament = await externalApiService
        .GetTournamentAsync(tournamentId, apiKey);

    if (tournament == null)
    {
        throw new InvalidOperationException("Tournament not found");
    }

    var matchIds = tournament.Included
        .Where(x => x.Type == "match")
        .OrderBy(x => x.Attributes?.CreatedAt)
        .Select(x => x.Id)
        .Distinct()
        .ToList();

    var historicalScores = await historicalDataService
        .BuildHistoricalScoresAsync(matchIds, tournamentId);

    Console.WriteLine($"Matches: {matchIds.Count}");
    Console.WriteLine($"Teams: {historicalScores.Count}");

    if (matchIds.Count != 5 ||
        historicalScores.Count != 16 ||
        historicalScores.Values.Any(x => x.Count != 5))
    {
        throw new InvalidOperationException("Historical data incomplete");
    }

    var currentScores = new Dictionary<string, int>();

    foreach (var team in historicalScores)
    {
        Console.WriteLine(
            $"{team.Key}: [{string.Join(", ", team.Value)}] " +
            $"Total: {team.Value.Sum()}");

        currentScores[team.Key] = 0;
    }

    var request = new SimulationRequest
    {
        HistoricalScores = historicalScores,
        CurrentScores = currentScores,
        RemainingMatches = 5,
        QualifiedSlots = 4,
        NumSimulations = 1000
    };

    var result = await simulationService.SimulateAsync(request);

    Console.WriteLine("=== HYPOTHETICAL SIMULATION ===");

    foreach (var team in result.Probability
        .OrderByDescending(x => x.Value))
    {
        Console.WriteLine($"{team.Key}: {team.Value:F2}%");
    }

    Console.WriteLine($"Mean Cutoff: {result.Cutoff.Mean:F2}");
    Console.WriteLine($"Median Cutoff: {result.Cutoff.Median:F2}");
    Console.WriteLine($"P90 Cutoff: {result.Cutoff.P90:F2}");

    return;
}



// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    await dbContext.Database.MigrateAsync();
}

app.Run();

