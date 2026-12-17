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
        HistoricalScores = new() {
            ["MiTH"] = new List<MatchRecordDto>(),
            ["SP"]=new List<MatchRecordDto>(),
            ["BRU"]=new List<MatchRecordDto>()},
        CurrentScores = new(){
            ["MiTH"]= new CurrentScoreDto(){TotalPoints=45 ,PlacementPoints=20,LastMatchPoints=15 ,LastMatchPlacementPoints=10 ,LastMatchDamage=1800},
            ["BRU"] =new CurrentScoreDto(){TotalPoints=32 ,PlacementPoints=12,LastMatchPoints=8 ,LastMatchPlacementPoints=4 ,LastMatchDamage=1200},
            ["SP"] = new CurrentScoreDto(){TotalPoints=38 ,PlacementPoints=15,LastMatchPoints=10 ,LastMatchPlacementPoints=6 ,LastMatchDamage=1500},
            },

        RemainingMatches = 0,
        Targets = new List<int>{1,2,3},
        NumSimulations = 1000,
        Seed = 42
    };

    var result = await simulationService.SimulateAsync(request);

    Console.WriteLine("=== MONACO SIMULATION ===");

    foreach (var team in result.Probability)
    {
        Console.WriteLine($"{team.Key}");
        foreach (var target in team.Value)
        {
            Console.WriteLine($"Top{target.Key} {target.Value:F2}%");
        }
    }

    foreach(var Cutoff in result.Cutoff)
    {
    Console.WriteLine($"Top {Cutoff.Key}");
    Console.WriteLine($"Mean Cutoff: {Cutoff.Value.Mean:F2}");
    Console.WriteLine($"Median Cutoff: {Cutoff.Value.Median:F2}");
    Console.WriteLine($"P90 Cutoff: {Cutoff.Value.P90:F2}");
    Console.WriteLine($"P95 Cutoff: {Cutoff.Value.P95:F2}");
    }
    

    return;
}

// if (args.Contains("--test-historical"))
// {
//     using var scope = app.Services.CreateScope();

//     var externalApiService = scope.ServiceProvider
//         .GetRequiredService<ExternalApiService>();

//     var historicalDataService = scope.ServiceProvider
//         .GetRequiredService<HistoricalDataService>();

//     var simulationService = scope.ServiceProvider
//         .GetRequiredService<SimulationService>();

//     string tournamentId = "as-pgc26sf";

//     string apiKey = app.Configuration["Pubg:ApiKey"]
//         ?? throw new InvalidOperationException("API Key missing");

//     var tournament = await externalApiService
//         .GetTournamentAsync(tournamentId, apiKey);

//     if (tournament == null)
//     {
//         throw new InvalidOperationException("Tournament not found");
//     }

//     var matchIds = tournament.Included
//         .Where(x => x.Type == "match")
//         .OrderBy(x => x.Attributes?.CreatedAt)
//         .Select(x => x.Id)
//         .Distinct()
//         .ToList();

//     var historicalScores = await historicalDataService
//         .BuildHistoricalScoresAsync(matchIds, tournamentId);

//     Console.WriteLine($"Matches: {matchIds.Count}");
//     Console.WriteLine($"Teams: {historicalScores.Count}");

//     if (matchIds.Count != 5 ||
//         historicalScores.Count != 16 ||
//         historicalScores.Values.Any(x => x.Count != 5))
//     {
//         throw new InvalidOperationException("Historical data incomplete");
//     }

//     var currentScores = new Dictionary<string, int>();

//     foreach (var team in historicalScores)
//     {
//         Console.WriteLine(
//             $"{team.Key}: [{string.Join(", ", team.Value)}] " +
//             $"Total: {team.Value.Sum()}");

//         currentScores[team.Key] = 0;
//     }

    // var request = new SimulationRequest
    // {
    //     HistoricalScores = new() {
    //         ["MiTH"] = new List<MatchRecordDto>(),
    //         ["SP"]=new List<MatchRecordDto>(),
    //         ["BRU"]=new List<MatchRecordDto>()},
    //     CurrentScores = new(){
    //         ["MiTH"]= new CurrentScoreDto(){TotalPoints=45 ,PlacementPoints=20,LastMatchPoints=15 ,LastMatchPlacementPoints=10 ,LastMatchDamage=1800},
    //         ["BRU"] =new CurrentScoreDto(){TotalPoints=32 ,PlacementPoints=12,LastMatchPoints=8 ,LastMatchPlacementPoints=4 ,LastMatchDamage=1200},
    //         ["SP"] = new CurrentScoreDto(){TotalPoints=38 ,PlacementPoints=15,LastMatchPoints=10 ,LastMatchPlacementPoints=6 ,LastMatchDamage=1500},
    //         },

    //     RemainingMatches = 0,
    //     Targets = new List<int>{1,2,3},
    //     NumSimulations = 1000,
    //     Seed = 42
    // };

//     var result = await simulationService.SimulateAsync(request);

//     Console.WriteLine("=== HYPOTHETICAL SIMULATION ===");

//     foreach (var team in result.Probability
//         .OrderByDescending(x => x.Value))
//     {
//         Console.WriteLine($"{team.Key}: {team.Value:F2}%");
//     }

    

//     Console.WriteLine($"Mean Cutoff: {result.Cutoff.Mean:F2}");
//     Console.WriteLine($"Median Cutoff: {result.Cutoff.Median:F2}");
//     Console.WriteLine($"P90 Cutoff: {result.Cutoff.P90:F2}");

//     return;
// }

if (args.Contains("--test-montecarlo"))
{
    using var scope = app.Services.CreateScope();

    var simulationService = scope.ServiceProvider
        .GetRequiredService<SimulationService>();

    var request = new SimulationRequest
    {
        RemainingMatches = 3,
        Targets = new List<int> { 1, 2, 3, 5, 8, 12 },
        NumSimulations = 1000,
        Seed = 42
    };

    // Generate test data
    for (int i = 1; i <= 16; i++)
    {
        string team = $"Team{i}";

        request.HistoricalScores[team] = new List<MatchRecordDto>
        {
            new()
            {
                Placement = i,
                Kills = 2,
                Damage = 500
            },
            new()
            {
                Placement = i % 16 + 1,
                Kills = 4,
                Damage = 800
            }
        };

        request.CurrentScores[team] = new CurrentScoreDto
        {
            TotalPoints = 170 - i * 10
        };
    }

    var stopwatch = System.Diagnostics.Stopwatch.StartNew();

    var result = await simulationService.SimulateAsync(request);

    stopwatch.Stop();

    Console.WriteLine("=== MONACO MONTE CARLO TEST ===");

    // Validate response structure
    if (result.Probability.Count != 16 ||
        result.Cutoff.Count != request.Targets.Count)
    {
        throw new InvalidOperationException(
            "Invalid response structure");
    }

    // Validate probability range and monotonicity
    foreach (var team in result.Probability)
    {
        double previous = 0;

        if (team.Value.Count != request.Targets.Count)
        {
            throw new InvalidOperationException(
                "Missing probability targets");
        }

        foreach (var target in request.Targets)
        {
            double probability = team.Value[target];

            if (!double.IsFinite(probability) ||
                probability < 0 ||
                probability > 100 ||
                probability < previous)
            {
                throw new InvalidOperationException(
                    "Invalid probability");
            }

            previous = probability;
        }
    }

    // Validate total probability and cutoff statistics
    foreach (var target in request.Targets)
    {
        double totalProbability = result.Probability.Values
            .Sum(team => team[target]);

        if (Math.Abs(totalProbability - target * 100) > 0.000001)
        {
            throw new InvalidOperationException(
                "Invalid total probability");
        }

        var cutoff = result.Cutoff[target];

        if (!double.IsFinite(cutoff.Mean) ||
            !double.IsFinite(cutoff.Median) ||
            !double.IsFinite(cutoff.P90) ||
            !double.IsFinite(cutoff.P95) ||
            cutoff.Median > cutoff.P90 ||
            cutoff.P90 > cutoff.P95)
        {
            throw new InvalidOperationException(
                "Invalid cutoff statistics");
        }

        Console.WriteLine($"\nTop {target}");
        Console.WriteLine($"Total Probability: {totalProbability:F2}%");
        Console.WriteLine($"Mean Cutoff: {cutoff.Mean:F2}");
        Console.WriteLine($"Median Cutoff: {cutoff.Median:F2}");
        Console.WriteLine($"P90 Cutoff: {cutoff.P90:F2}");
        Console.WriteLine($"P95 Cutoff: {cutoff.P95:F2}");
    }

    // Validate deterministic results with the same seed
    var repeated = await simulationService.SimulateAsync(request);

    foreach (var team in result.Probability)
    {
        foreach (var target in request.Targets)
        {
            if (team.Value[target] !=
                repeated.Probability[team.Key][target])
            {
                throw new InvalidOperationException(
                    "Same seed probability mismatch");
            }
        }
    }

    foreach (var target in request.Targets)
    {
        var first = result.Cutoff[target];
        var second = repeated.Cutoff[target];

        if (first.Mean != second.Mean ||
            first.Median != second.Median ||
            first.P90 != second.P90 ||
            first.P95 != second.P95)
        {
            throw new InvalidOperationException(
                "Same seed cutoff mismatch");
        }
    }

    Console.WriteLine("\nResponse Structure: PASS");
    Console.WriteLine("Probability Range: PASS");
    Console.WriteLine("Probability Monotonicity: PASS");
    Console.WriteLine("Total Probability: PASS");
    Console.WriteLine("Cutoff Statistics: PASS");
    Console.WriteLine("Same Seed: PASS");

    Console.WriteLine(
        $"First request duration: {stopwatch.ElapsedMilliseconds} ms");

    Console.WriteLine("\nALL MONTE CARLO INTEGRATION TESTS PASSED");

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

