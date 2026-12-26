using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using ServicePractice.Data;
using ServicePractice.Models;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;



namespace ServicePractice.Services;

public class NotificationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MatchResultFormatter _formatter;  
    private readonly IConfiguration _configuration;
    private readonly StandingsCalculator _standingsCalculator;
    private readonly ILogger<NotificationWorker> _logger;

    public NotificationWorker(
    IServiceScopeFactory scopeFactory,
    MatchResultFormatter formatter,
    IConfiguration configuration,
    StandingsCalculator standingsCalculator,
    ILogger<NotificationWorker> logger)
    {
    _scopeFactory = scopeFactory;
    _formatter = formatter;
    _configuration = configuration;
    _standingsCalculator = standingsCalculator;
    _logger = logger;
    }


    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var candidateTournamentIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string? replayTournamentId  = _configuration.GetValue<string?>("Pubg:ReplayTournamentId");
        bool processingDryRun = _configuration.GetValue<bool>("Pubg:ProcessingDryRun");
        
        DateTimeOffset nextDiscoveryAt = DateTimeOffset.MinValue;
        DateTimeOffset nextMatchAt = DateTimeOffset.MinValue;
        string cutoffText = _configuration["Pubg:ProcessingNotBeforeUtc"]?? throw new InvalidOperationException(
        "ProcessingNotBeforeUtc is missing");

        if (!DateTimeOffset.TryParse(
            cutoffText,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal |
            DateTimeStyles.AdjustToUniversal,
            out var processingNotBeforeUtc))
        {
            throw new InvalidOperationException(
                "ProcessingNotBeforeUtc has an invalid date format");
        }

        _logger.LogInformation(
            "Processing cutoff (UTC): {Cutoff}",
            processingNotBeforeUtc
        );
        while (!stoppingToken.IsCancellationRequested)
        {
            using var scope = _scopeFactory.CreateScope();
            
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var externalApiService =
                scope.ServiceProvider
                    .GetRequiredService<ExternalApiService>();
            var discoveryService = scope.ServiceProvider
                .GetRequiredService<TournamentDiscoveryService>();

            
            
            string apiKey =_configuration["Pubg:ApiKey"] ?? throw new InvalidOperationException("PUBG API key is not configured");
            string eventName = _configuration["Pubg:TournamentSearch:Event"]
                ?? throw new InvalidOperationException("Event is missing");

            int year = _configuration.GetValue<int>(
                "Pubg:TournamentSearch:Year");

            if (DateTimeOffset.UtcNow >= nextDiscoveryAt)
            {
                nextDiscoveryAt = DateTimeOffset.UtcNow.AddMinutes(5);

                try
                {
                var candidates = await discoveryService.FindCandidatesAsync(
                    apiKey,
                    eventName,
                    year,
                    stoppingToken
                 );

                    _logger.LogInformation(
                    "Tournament Discovery found {Count} candidates",
                        candidates.Count
                    );
                    candidateTournamentIds.Clear();
                    foreach (var candidate in candidates)
                    {
                        if (candidate.Id == "as-appgc26") //test -day excluded
                            continue;
                        if(!string.IsNullOrWhiteSpace(replayTournamentId) && !string.Equals(candidate.Id,replayTournamentId,StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        {
                            
                        }
                        candidateTournamentIds.Add(candidate.Id);
                    }

                    _logger.LogInformation(
                     "Cached tournament candidates: {Count}",
                        candidateTournamentIds.Count
                    );
                    }
                    catch (HttpRequestException ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Tournament Discovery API request failed"
                    );
                }
            }
            
            
            if (_configuration.GetValue<bool>("Pubg:DiscoveryOnly"))
            {
                if (DateTimeOffset.UtcNow >= nextMatchAt)
                {
                    nextMatchAt = DateTimeOffset.UtcNow.AddMinutes(2);

                    _logger.LogInformation(
                        "[DRY RUN] Match polling due — processing skipped"
                    );
                    foreach (var tournamentIdCandidate in candidateTournamentIds.OrderBy(x=>x))
                    {
                        _logger.LogInformation(
                            "[DRY RUN] Would check matches for {TournamentId}",
                            tournamentIdCandidate
                        );
                        try
                        {
                            
                            var candidateTournament = await externalApiService.GetTournamentAsync(
                                tournamentIdCandidate,
                                apiKey
                            );
                            var latestMatch = candidateTournament?.Included?
                            .Where(x => x.Type == "match")
                            .OrderByDescending(x => x.Attributes?.CreatedAt)
                            .FirstOrDefault();

                            _logger.LogInformation(
                            "Candidate={TournamentId}, LatestMatchCreatedAt={CreatedAt}",
                            tournamentIdCandidate,
                            latestMatch?.Attributes?.CreatedAt);

                            var earliestMatch = candidateTournament?.Included?
                            .Where(x => x.Type == "match")
                            .OrderBy(x => x.Attributes?.CreatedAt)
                            .FirstOrDefault();

                            _logger.LogInformation(
                            "Candidate={TournamentId}, EarliestMatchCreatedAt={CreatedAt}",
                            tournamentIdCandidate,
                            earliestMatch?.Attributes?.CreatedAt);

                            _logger.LogInformation(
                                "[DRY RUN] {TournamentId} | EarliestKind={EarliestKind}, LatestKind={LatestKind}",
                                tournamentIdCandidate,
                                earliestMatch?.Attributes?.CreatedAt.Kind,
                                latestMatch?.Attributes?.CreatedAt.Kind
                            );
                        

                            int matchCount = candidateTournament?.Included?
                                .Count(x => x.Type == "match") ?? 0;

                            _logger.LogInformation(
                                "[DRY RUN] Tournament {TournamentId} has {MatchCount} matches",
                                tournamentIdCandidate,
                                matchCount
                            );
                            var candidateMatchIds = candidateTournament?.Included?
                            .Where(x => x.Type == "match")
                            .Select(x => x.Id)
                            .ToHashSet() ?? new HashSet<string>();

                        var sentCandidateMatchIds = await dbContext.SentMatches
                            .Where(x => x.TournamentId == tournamentIdCandidate)
                            .Select(x => x.MatchId)
                            .ToHashSetAsync(stoppingToken);
                        
                        int eligiblePendingCount = candidateTournament?.Included?
                        .Count(x =>
                            x.Type == "match" &&
                            IsWithinProcessingWindow(
                                x.Attributes?.CreatedAt,
                                processingNotBeforeUtc
                            ) &&
                            !sentCandidateMatchIds.Contains(x.Id)
                        ) ?? 0;

                        _logger.LogInformation(
                            "[DRY RUN] {TournamentId} | Eligible Pending: {Count}",
                            tournamentIdCandidate,
                            eligiblePendingCount
                        );
                                                
                        int pendingCount = candidateMatchIds.Count(
                            id => !sentCandidateMatchIds.Contains(id)
                        );

                        _logger.LogInformation(
                            "[DRY RUN] {TournamentId} | Pending matches: {Count}",
                            tournamentIdCandidate,
                            pendingCount
                        );
                        }
                        catch (HttpRequestException ex)
                        {
                            _logger.LogWarning(
                                ex,
                                "[DRY RUN] Failed to fetch tournament {TournamentId}",
                                tournamentIdCandidate
                            );
                        }
                        catch (OperationCanceledException ex)
                            when (!stoppingToken.IsCancellationRequested)
                        {
                            _logger.LogWarning(
                                ex,
                                "[DRY RUN] Tournament {TournamentId} request timed out",
                                tournamentIdCandidate
                            );
                        }
                    }
                }

                await Task.Delay(
                    TimeSpan.FromSeconds(10),
                    stoppingToken
                );
                continue;
            }
            if (DateTimeOffset.UtcNow < nextMatchAt)
            {
                await Task.Delay(
                TimeSpan.FromSeconds(10),
                stoppingToken
                );

                continue;
            }

            nextMatchAt = DateTimeOffset.UtcNow.AddMinutes(1);  
            foreach (var tournamentIdCandidate in candidateTournamentIds.OrderBy(x=>x))
            {
                try
                {
                    await ProcessTournamentAsync(
                        tournamentIdCandidate,
                        apiKey,
                        processingNotBeforeUtc,
                        stoppingToken
                    );
                }
                catch (HttpRequestException ex)
                {
                    _logger.LogWarning(
                        ex,
                        "Failed to process tournament {TournamentId}",
                        tournamentIdCandidate
                    );
                }
                catch (OperationCanceledException ex)
                    when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogWarning(
                        ex,
                        "Tournament {TournamentId} processing timed out or was canceled unexpectedly",
                        tournamentIdCandidate
                    );
                }
            }
            
            
            await Task.Delay(
                TimeSpan.FromSeconds(10),
                stoppingToken
            );
        }
    }
    private async Task ProcessTournamentAsync(
    string tournamentId,
    string apiKey,
    DateTimeOffset processingNotBeforeUtc,
    CancellationToken stoppingToken)
    {
    using var scope = _scopeFactory.CreateScope();
    bool processingDryRun =
            _configuration.GetValue<bool>("Pubg:ProcessingDryRun");
    bool simulationEnabled = _configuration.GetValue<bool>("Pubg:Simulation:Enabled");
    string? SimulationTournamentId = _configuration.GetValue<string?>("Pubg:Simulation:TournamentID");
    int simulationTotalMatches = _configuration.GetValue<int>("Pubg:Simulation:TotalMatches");
    int numSimulations = _configuration.GetValue<int>("Pubg:Simulation:NumSimulations");
    int? simulationSeed = _configuration.GetValue<int?>("Pubg:Simulation:Seed");
    bool shouldSimulate = string.Equals(tournamentId , SimulationTournamentId,StringComparison.OrdinalIgnoreCase) && simulationEnabled;
    if (shouldSimulate &&
    (simulationTotalMatches <= 0 ||
     numSimulations <= 0 ||
     numSimulations > 100000))
    {
    _logger.LogWarning(
        "Invalid simulation configuration for {TournamentId}. Simulation skipped.",
        tournamentId
    );

    shouldSimulate = false;
    }
    if (!processingDryRun &&
    !_configuration.GetValue<bool>("Pubg:LiveSendEnabled"))
    {
        throw new InvalidOperationException(
            "Live processing is disabled."
        );
    }

    var dbContext = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();
    var externalApiService = scope.ServiceProvider
        .GetRequiredService<ExternalApiService>();
    var matchResultService = scope.ServiceProvider
        .GetRequiredService<MatchResultService>();
    var historicalDataService = scope.ServiceProvider
        .GetRequiredService<HistoricalDataService>();
    var simulationService = scope.ServiceProvider
        .GetRequiredService<SimulationService>();
    var tournament =
            await externalApiService.GetTournamentAsync(tournamentId,apiKey);

            if (tournament == null)
            {
                _logger.LogWarning(
                    "Tournament {TournamentId} not found",
                    tournamentId
                );

                return;
            }

            var matches = tournament.Included
                .Where(x => x.Type == "match")
                .OrderBy(x => x.Attributes?.CreatedAt)
                .ToList();
            var standings = await dbContext.TeamStandings
                .Where(x => x.TournamentId == tournamentId)
                .ToDictionaryAsync(
                    x => x.TeamTag,
                    stoppingToken
                );
            if (standings.Count == 0)
            {
                var sentMatchIds = await dbContext.SentMatches
                    .Where(x => x.TournamentId == tournamentId)
                    .Select(x => x.MatchId)
                    .ToHashSetAsync(stoppingToken);

                if (sentMatchIds.Count > 0)
                {
                    Console.WriteLine(
                        $"Backfilling standings from {sentMatchIds.Count} sent matches..."
                    );

                    for (int i = 0; i < matches.Count; i++)
                    {
                        var currentMatch = matches[i];

                        if (!sentMatchIds.Contains(currentMatch.Id))
                        {
                            continue;
                        }

                        var matchResult =
                            await matchResultService.BuildMatchResultAsync(
                                currentMatch.Id,
                                i+1,
                                tournamentId
                            );

                        if (matchResult == null)
                        {
                            continue;
                        }

                        _standingsCalculator.ApplyMatch(
                            standings,
                            matchResult,
                            tournamentId
                        );
                    }

                    if (!processingDryRun)
                    {
                        foreach (var standing in standings.Values)
                        {
                            if (standing.Id == 0)
                            {
                                dbContext.TeamStandings.Add(standing);
                            }
                        }

                        await dbContext.SaveChangesAsync(stoppingToken);
                    }

                    Console.WriteLine(
                        $"Backfill complete: {standings.Count} teams"
                    );
                }
            }

            Console.WriteLine($"Loaded {standings.Count} team standings");
            foreach (var standing in standings.Values
                    .OrderByDescending(x => x.TotalPoints)
                    .ThenByDescending(x => x.TotalPlacementPoints)
                    .ThenByDescending(x => x.LastMatchPoints)
                    .ThenBy(x => x.LastMatchPlacement)
                    .ThenByDescending(x => x.LastMatchDamage))
             
                {
                    Console.WriteLine(
                        $"{standing.TeamTag} | " +
                        $"MP: {standing.MatchesPlayed} | " +
                        $"Kills: {standing.TotalKills} | " +
                        $"PlacementPts: {standing.TotalPlacementPoints} | " +
                        $"Total: {standing.TotalPoints}"
                    );
                }
            
            List<MatchResult> newMatchResults = new();

            for(int i=0;i<matches.Count;i++)
            {
                var currentMatch = matches[i];
                if (!IsWithinProcessingWindow(
                    currentMatch.Attributes?.CreatedAt,
                    processingNotBeforeUtc))
                {
                    _logger.LogInformation(
                        "Skipping Match {MatchId}: Invalid timestamp or before cutoff",
                        currentMatch.Id
                    );

                    continue;
                }
                bool alreadySent =
                            await dbContext.SentMatches
                                .AnyAsync(
                                    x => x.TournamentId == tournamentId
                                    && x.MatchId == currentMatch.Id,
                                    stoppingToken
                                );

                        if (alreadySent)
                        {
                            continue;
                        }

                var matchResult =
                    await matchResultService.BuildMatchResultAsync(
                        currentMatch.Id,
                        i+1,
                        tournamentId
                    );

                if (matchResult == null)
                {
                    break;
                }

                Console.WriteLine(
                    $"Match: {matchResult.MatchId} | " +
                    $"Map: {matchResult.MapName} | " +
                    $"Teams: {matchResult.Teams.Count}"
                );

                    newMatchResults.Add(matchResult);
            }

            if (newMatchResults.Count > 0)
            {
                int processedMatches = await dbContext.SentMatches
                .CountAsync(
                    x => x.TournamentId == tournamentId,
                    stoppingToken);
                DiscordChannel? channel = null;
                foreach (var matchResult in newMatchResults)
                {
                    
                    var preview =_standingsCalculator.BuildPreview(standings,matchResult);
                    string matchMessage =_formatter.FormatMatchResult(matchResult);

                    string standingsMessage =
                        _formatter.FormatStandings(
                            preview,
                            matchResult.MatchNumber
                        );
                    var survivalMessage = await SurvivalStandingsCalculator.BuildAsync(
                                            dbContext,
                                            _configuration,
                                            tournamentId,
                                            standings,
                                            matchResult,
                                            processedMatches,
                                            stoppingToken);

                    if (survivalMessage != null)
                    {
                    if (matchMessage.Length+ survivalMessage.Length+ Environment.NewLine.Length * 2 <= 2000)
                    {
                       standingsMessage = survivalMessage;
                    }
                    else
                    {
                       _logger.LogWarning(
                        "Survival message exceeds Discord limit");
                    }
                    }
                    string message =
                        matchMessage +
                        Environment.NewLine +
                        Environment.NewLine +
                        standingsMessage;

                    if (processingDryRun)
                    {
                        if (survivalMessage != null)
                        {
                            Console.WriteLine(survivalMessage);
                        }
                        _logger.LogInformation(
                            "[PROCESSING DRY RUN] Match {MatchNumber} | Length: {Length}",
                            matchResult.MatchNumber,
                            message.Length
                        );

                        _standingsCalculator.ApplyMatch(
                            standings,
                            matchResult,
                            tournamentId
                        );
                        processedMatches++;
                        
                    }else{
                            var discordBot = scope.ServiceProvider
                                .GetRequiredService<DiscordBotService>();

                            channel ??= await discordBot.GetOrCreateChannelAsync(
                                tournamentId,
                                stoppingToken
                            );

                            _logger.LogInformation(
                                "Sending Match {MatchNumber} | Channel: {ChannelName} | Length: {Length}",
                                matchResult.MatchNumber,
                                channel.Name,
                                message.Length
                            );

                            await discordBot.SendMessageAsync(
                                channel.Id,
                                message,
                                stoppingToken
                            );

                            _logger.LogInformation(
                                "Match {MatchNumber} send success",
                                matchResult.MatchNumber
                            );

                            _standingsCalculator.ApplyMatch(
                                standings,
                                matchResult,
                                tournamentId
                            );

                            foreach (var standing in standings.Values)
                            {
                                if (standing.Id == 0)
                                {
                                    dbContext.TeamStandings.Add(standing);
                                }
                            }

                            dbContext.SentMatches.Add(
                                new SentMatches
                                {
                                    TournamentId = tournamentId,
                                    MatchId = matchResult.MatchId,
                                    SentAt = DateTime.UtcNow
                                }
                            );

                            await dbContext.SaveChangesAsync(stoppingToken);

                            processedMatches++;
                        }
                        if(shouldSimulate){
                        try
                        {
                        if (matchResult.MatchNumber > simulationTotalMatches ||matchResult.MatchNumber<=0)
                        {
                            throw new InvalidOperationException("Invalid match number for simulation.");
                        }
                            var selectedMatches = matches.Take(matchResult.MatchNumber);
                            var selectedIds = selectedMatches.Select(x=>x.Id);
                            List<string> historicalMatchIds  = selectedIds.ToList();
                            var historicalScores = await historicalDataService.BuildHistoricalScoresAsync(historicalMatchIds,tournamentId);
                            var currentScores = historicalDataService.BuildCurrentScores(historicalScores);
                            int totalMatches = simulationTotalMatches;
                            int remainingMatches = totalMatches-matchResult.MatchNumber;
                            var request = 
                            new SimulationRequest
                            {
                                HistoricalScores = historicalScores,
                                CurrentScores = currentScores,
                                RemainingMatches = remainingMatches,
                                Targets = new List<int>([1,2,3,5,8,12]),
                                NumSimulations = numSimulations,
                                Seed=simulationSeed

                            };
                            var simulationResponse = await simulationService.SimulateAsync(request, stoppingToken);
                            List<string> probabilityLines = new();
                            foreach(var team in simulationResponse.Probability)
                            {
                                    var teamTag = team.Key;
                                    var teamProb = team.Value;
                                    bool hasTop1 = teamProb.TryGetValue(1, out double top1);
                                    bool hasTop2 = teamProb.TryGetValue(2, out double top2);
                                    bool hasTop3 = teamProb.TryGetValue(3, out double top3);
                                    bool hasTop5 = teamProb.TryGetValue(5, out double top5);
                                    bool hasTop8 = teamProb.TryGetValue(8, out double top8);
                                    bool hasTop12 = teamProb.TryGetValue(12, out double top12);
                                    string top1Text = hasTop1 ? top1 + "%" : "N/A";
                                    string top2Text = hasTop2 ? top2 + "%" : "N/A";
                                    string top3Text = hasTop3 ? top3 + "%" : "N/A";
                                    string top5Text = hasTop5 ? top5 + "%" : "N/A";
                                    string top12Text = hasTop12 ? top12 + "%" : "N/A";
                                    string top8Text = hasTop8 ? top8 + "%" : "N/A";
                                    string teamLine =
                                                    $"{teamTag} | T1: {top1Text} | T2: {top2Text} | " +
                                                    $"T3: {top3Text} | T5: {top5Text} | " +
                                                    $"T8: {top8Text} | T12: {top12Text}";
                                    probabilityLines.Add(teamLine);
                                    

                            }
                            List<string> cutoffLines = new();
                            foreach (var cutoff in simulationResponse.Cutoff)
                            {
                                var target = cutoff.Key;
                                var stats = cutoff.Value;
                                var mean = stats.Mean;
                                var median = stats.Median;
                                var p90 = stats.P90;
                                var p95 = stats.P95;
                                string cutoffLine =
                                                    $"Top {target} | Mean: {mean:0.##} | Median: {median:0.##} | " +
                                                    $"P90: {p90:0.##} | P95: {p95:0.##}";
                                cutoffLines.Add(cutoffLine);
                                
                            }
                            string probabilityText = string.Join(Environment.NewLine, probabilityLines);
                            string cutoffText = string.Join(Environment.NewLine, cutoffLines);

                            string simulationMessage =
                                                        $"**SIMULATION PROBABILITY**{Environment.NewLine}" +
                                                        probabilityText +
                                                        Environment.NewLine + Environment.NewLine +
                                                        $"**CUTOFF STATISTICS**{Environment.NewLine}" +
                                                        cutoffText;
                            Console.WriteLine(simulationMessage);
                            Console.WriteLine($"Simulation message length: {simulationMessage.Length}");
                            
                        if (!processingDryRun)
                        {
                            var discordBot = scope.ServiceProvider
                                .GetRequiredService<DiscordBotService>();

                            channel ??= await discordBot.GetOrCreateChannelAsync(
                                tournamentId,
                                stoppingToken
                            );  
                            if (simulationMessage.Length <= 2000)
                            {
                              

                            _logger.LogInformation(
                                "Sending Simulation for Match {MatchNumber} | Channel: {ChannelName} | Length: {Length}",
                                matchResult.MatchNumber,
                                channel.Name,
                                simulationMessage.Length
                            );

                            await discordBot.SendMessageAsync(
                                channel.Id,
                                simulationMessage,
                                stoppingToken
                            );

                            _logger.LogInformation(
                                "Simulation for Match {MatchNumber} send success",
                                matchResult.MatchNumber
                            );
                            }
                            else
                            {

                            _logger.LogWarning(
                                "Simulation for Match {MatchNumber} exceeds Discord limit | Length: {Length}",
                                matchResult.MatchNumber, simulationMessage.Length
                            );
                            string probabilityMessage =
                                    $"**SIMULATION PROBABILITY**{Environment.NewLine}" +
                                    probabilityText;

                            string cutoffMessage =
                                    $"**CUTOFF STATISTICS**{Environment.NewLine}" +
                                    cutoffText;
                            

                            if(probabilityMessage.Length<=2000)
                            {
                                await discordBot.SendMessageAsync(
                                channel.Id,
                                probabilityMessage,
                                stoppingToken
                            );
                                
                            
                            }else{
                                _logger.LogWarning(
                                "probabilityMessage Simulation for Match {MatchNumber} exceeds Discord limit | Length: {Length}",
                                matchResult.MatchNumber, probabilityMessage.Length
                            );
                            
                            }
                            if(cutoffMessage.Length<=2000)
                            {
                                await discordBot.SendMessageAsync(
                                channel.Id,
                                cutoffMessage,
                                stoppingToken);
                                
                            
                            }else{
                                _logger.LogWarning(
                                "cutoffText Simulation for Match {MatchNumber} exceeds Discord limit | Length: {Length}",
                                matchResult.MatchNumber, cutoffMessage.Length
                            );
                            
                            }
                        }  
                        }                           
                            }catch (Exception ex) when (!stoppingToken.IsCancellationRequested){
                                _logger.LogError(ex, "Simulation failed for tournament {TournamentId} at match {MatchNumber}", tournamentId, matchResult.MatchNumber);
                            }
                        }
                }
                
                    
                    if (processingDryRun)
                    {
                        _logger.LogInformation(
                            "[DRY RUN FINAL STANDINGS] {TournamentId}",
                            tournamentId
                        );

                        foreach (var team in standings.Values
                            .OrderByDescending(x => x.TotalPoints)
                            .ThenByDescending(x=>x.TotalPlacementPoints)
                            .ThenByDescending(x=>x.LastMatchPoints)
                            .ThenBy(x=>x.LastMatchPlacement)
                            .ThenByDescending(x=>x.LastMatchDamage))
                        {
                            _logger.LogInformation(
                                "{Team} | MP: {MP} | Kills: {Kills} | Total: {Total}",
                                team.TeamTag,
                                team.MatchesPlayed,
                                team.TotalKills,
                                team.TotalPoints
                            );
                        }
                    }
                }
            }  
    
    private static bool IsWithinProcessingWindow(
    DateTime? createdAt,
    DateTimeOffset cutoff)

    {
    return createdAt.HasValue
        && createdAt.Value.Kind == DateTimeKind.Utc
        && createdAt.Value >= cutoff.UtcDateTime;
    }

}

        
