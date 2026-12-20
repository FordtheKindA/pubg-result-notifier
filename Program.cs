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

if (args.Contains("--test-real-simulation"))
{
    using var scope = app.Services.CreateScope();

    var externalApiService = scope.ServiceProvider
        .GetRequiredService<ExternalApiService>();

    var historicalDataService = scope.ServiceProvider
        .GetRequiredService<HistoricalDataService>();

    var simulationService = scope.ServiceProvider
        .GetRequiredService<SimulationService>();

    var scoringCalculator = scope.ServiceProvider
        .GetRequiredService<ScoringCalculator>();

    string tournamentId = "as-pgc26sf";

    string apiKey = app.Configuration["Pubg:ApiKey"]
        ?? throw new InvalidOperationException("API Key missing");

    const int historicalMatchCount = 5;
    const int expectedTeams = 16;

    Console.WriteLine("=== MONACO REAL DATA INTEGRATION TEST ===");

    // T01: Fetch tournament
    var tournament = await externalApiService
        .GetTournamentAsync(tournamentId, apiKey);

    if (tournament == null)
    {
        throw new InvalidOperationException("Tournament not found");
    }

    Console.WriteLine("T01 Tournament API: PASS");

    // T02: Select historical matches
    var matchEntries = tournament.Included
        .Where(x => x.Type == "match")
        .ToList();

    if (matchEntries.Any(x => x.Attributes?.CreatedAt == null))
    {
        throw new InvalidOperationException(
            "Match timestamp missing");
    }

    var matchIds = matchEntries
        .OrderBy(x => x.Attributes?.CreatedAt)
        .Select(x => x.Id)
        .Distinct()
        .Take(historicalMatchCount)
        .ToList();

    if (matchIds.Count != historicalMatchCount)
    {
        throw new InvalidOperationException(
            "Insufficient historical matches");
    }

    Console.WriteLine($"Tournament: {tournamentId}");
    Console.WriteLine($"Historical matches: {matchIds.Count}");

    foreach (var matchId in matchIds)
    {
        Console.WriteLine($"Match ID: {matchId}");
    }

    Console.WriteLine("T02 Match Selection: PASS");

    // T03: Build historical scores
    var historicalScores = await historicalDataService
        .BuildHistoricalScoresAsync(matchIds, tournamentId);

    if (historicalScores.Count != expectedTeams ||
        historicalScores.Values.Any(
            x => x.Count != historicalMatchCount))
    {
        throw new InvalidOperationException(
            "Historical data incomplete");
    }

    foreach (var team in historicalScores)
    {
        foreach (var match in team.Value)
        {
            if (match.Placement < 1 ||
                match.Placement > expectedTeams ||
                match.Kills < 0 ||
                match.Damage < 0)
            {
                throw new InvalidOperationException(
                    $"Invalid match data: {team.Key}");
            }
        }

        if (team.Value.All(x => x.Damage == 0))
        {
            throw new InvalidOperationException(
                $"All damage values are zero: {team.Key}");
        }
    }

    // Validate unique placements in every match
    for (int i = 0; i < historicalMatchCount; i++)
    {
        var placements = historicalScores.Values
            .Select(matches => matches[i].Placement)
            .ToList();

        if (placements.Distinct().Count() != expectedTeams)
        {
            throw new InvalidOperationException(
                $"Duplicate placements in match {i + 1}");
        }
    }

    Console.WriteLine("\n=== HISTORICAL SCORES ===");

    foreach (var team in historicalScores)
    {
        Console.WriteLine($"\n{team.Key}");

        for (int i = 0; i < team.Value.Count; i++)
        {
            var match = team.Value[i];

            Console.WriteLine(
                $"Match {i + 1} | " +
                $"Placement: {match.Placement} | " +
                $"Kills: {match.Kills} | " +
                $"Damage: {match.Damage}");
        }
    }

    Console.WriteLine("\nT03 Historical Data: PASS");

    // T04: Build and validate current scores
    var currentScores = historicalDataService
        .BuildCurrentScores(historicalScores);

    if (currentScores.Count != historicalScores.Count)
    {
        throw new InvalidOperationException(
            "Current score team count mismatch");
    }

    foreach (var team in historicalScores)
    {
        var matches = team.Value;
        var current = currentScores[team.Key];
        var lastMatch = matches[^1];

        int expectedPlacementPoints = matches.Sum(
            x => scoringCalculator.GetPlacementPoints(x.Placement));

        int expectedTotalPoints = expectedPlacementPoints +
            matches.Sum(x => scoringCalculator.GetKillPoints(x.Kills));

        int expectedLastPlacement =
            scoringCalculator.GetPlacementPoints(lastMatch.Placement);

        int expectedLastPoints = expectedLastPlacement +
            scoringCalculator.GetKillPoints(lastMatch.Kills);

        if (current.TotalPoints != expectedTotalPoints ||
            current.PlacementPoints != expectedPlacementPoints ||
            current.LastMatchPoints != expectedLastPoints ||
            current.LastMatchPlacementPoints != expectedLastPlacement ||
            current.LastMatchDamage != lastMatch.Damage)
        {
            throw new InvalidOperationException(
                $"Current score mismatch: {team.Key}");
        }
    }

    Console.WriteLine("\n=== CURRENT STANDINGS ===");

    var standings = currentScores
        .OrderByDescending(x => x.Value.TotalPoints)
        .ThenByDescending(x => x.Value.PlacementPoints)
        .ThenByDescending(x => x.Value.LastMatchPoints)
        .ThenByDescending(x => x.Value.LastMatchPlacementPoints)
        .ThenByDescending(x => x.Value.LastMatchDamage)
        .ToList();

    int rank = 0;

    foreach (var team in standings)
    {
        rank++;

        Console.WriteLine(
            $"#{rank} {team.Key,-10} | " +
            $"Total: {team.Value.TotalPoints,3} | " +
            $"Placement: {team.Value.PlacementPoints,3} | " +
            $"Last Points: {team.Value.LastMatchPoints,2} | " +
            $"Last Placement Pts: {team.Value.LastMatchPlacementPoints,2} | " +
            $"Last Damage: {team.Value.LastMatchDamage}");
    }

    Console.WriteLine("\nT04 Current Scores: PASS");

    // T05: Create simulation request
    var request = new SimulationRequest
    {
        HistoricalScores = historicalScores,
        CurrentScores = currentScores,
        RemainingMatches = 3,
        Targets = new List<int> { 1, 2, 3, 5, 8, 12 },
        NumSimulations = 1000,
        Seed = 42
    };

    Console.WriteLine("\n=== SIMULATION CONFIG ===");
    Console.WriteLine($"Teams: {currentScores.Count}");
    Console.WriteLine($"Remaining Matches: {request.RemainingMatches}");
    Console.WriteLine($"Simulations: {request.NumSimulations}");
    Console.WriteLine($"Seed: {request.Seed}");
    Console.WriteLine("Scenario: Hypothetical 3 remaining matches");

    var stopwatch = System.Diagnostics.Stopwatch.StartNew();

    var result = await simulationService.SimulateAsync(request);

    stopwatch.Stop();

    Console.WriteLine("T05 Python API Integration: PASS");

    // T06: Validate response
    if (!result.Probability.Keys.ToHashSet()
            .SetEquals(currentScores.Keys) ||
        !result.Cutoff.Keys.ToHashSet()
            .SetEquals(request.Targets))
    {
        throw new InvalidOperationException(
            "Invalid response structure");
    }

    foreach (var team in result.Probability)
    {
        if (!team.Value.Keys.ToHashSet()
                .SetEquals(request.Targets))
        {
            throw new InvalidOperationException(
                $"Missing targets: {team.Key}");
        }

        double previous = 0;

        foreach (var target in request.Targets)
        {
            double probability = team.Value[target];

            if (!double.IsFinite(probability) ||
                probability < 0 ||
                probability > 100 ||
                probability < previous)
            {
                throw new InvalidOperationException(
                    $"Invalid probability: {team.Key}");
            }

            previous = probability;
        }
    }

    foreach (var target in request.Targets)
    {
        double totalProbability = result.Probability.Values
            .Sum(x => x[target]);

        if (Math.Abs(totalProbability - target * 100) > 0.000001)
        {
            throw new InvalidOperationException(
                $"Invalid total probability: Top {target}");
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
                $"Invalid cutoff: Top {target}");
        }
    }

    Console.WriteLine("T06 Response Validation: PASS");

    // T07: Same seed verification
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

    Console.WriteLine("T07 Same Seed: PASS");

    // Display prediction results
    Console.WriteLine("\n=== QUALIFICATION PROBABILITY ===");

    foreach (var team in result.Probability
        .OrderByDescending(x => x.Value[8])
        .ThenByDescending(x => x.Value[1]))
    {
        Console.WriteLine(
            $"{team.Key,-10} | " +
            string.Join(" | ", request.Targets.Select(
                target => $"Top{target}: {team.Value[target]:F2}%")));
    }

    Console.WriteLine("\n=== CUTOFF STATISTICS ===");

    foreach (var target in request.Targets)
    {
        var cutoff = result.Cutoff[target];

        Console.WriteLine(
            $"Top {target,-2} | " +
            $"Mean: {cutoff.Mean:F2} | " +
            $"Median: {cutoff.Median:F2} | " +
            $"P90: {cutoff.P90:F2} | " +
            $"P95: {cutoff.P95:F2}");
    }

    Console.WriteLine(
        $"\nSimulation duration: {stopwatch.ElapsedMilliseconds} ms");

    Console.WriteLine(
        "\nALL REAL DATA INTEGRATION TESTS PASSED");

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

