using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using ServicePractice.Data;
using ServicePractice.Models;
using System.Text.RegularExpressions;
using System.Text.Json;



namespace ServicePractice.Services;

public class HistoricalDataService
{
    
    private readonly MatchResultService _matchResultService;
        private readonly ScoringCalculator _scoringCalculator;
    public HistoricalDataService(
        MatchResultService matchResultService,
        ScoringCalculator scoringCalculator
        )
    {
        _matchResultService = matchResultService;
        _scoringCalculator = scoringCalculator;
    }
    public async Task<Dictionary<string, List<MatchRecordDto>>> BuildHistoricalScoresAsync(
    List<string> matchIds,
    string tournamentId)
    {
        var historicalScores = new Dictionary<string, List<MatchRecordDto>>(
            StringComparer.OrdinalIgnoreCase);

        int matchNumber = 0;

        foreach (var matchId in matchIds)
        {
            matchNumber++;

            var match = await _matchResultService.BuildMatchResultAsync(
                matchId,
                matchNumber,
                tournamentId);

            if (match == null)
            {
                throw new InvalidOperationException(
                    $"Cannot load match {matchId}");
            }

            foreach (var team in match.Teams)
            {
                if (string.IsNullOrWhiteSpace(team.TeamTag))
                {
                    throw new InvalidOperationException(
                        $"Missing team tag in match {matchId}");
                }

                if (!historicalScores.ContainsKey(team.TeamTag))
                {
                    historicalScores[team.TeamTag] = new List<MatchRecordDto>();
                }

                var matchRecord = new MatchRecordDto();
                matchRecord.Placement = team.Placement;
                matchRecord.Kills =  team.Kills;
                matchRecord.Damage = team.TotalDamage;


                historicalScores[team.TeamTag].Add(matchRecord);
            }
        }
        

        return historicalScores;
    }
    public Dictionary<string, CurrentScoreDto>BuildCurrentScores(
    Dictionary<string, List<MatchRecordDto>> historicalScores)
    
    {
        var currentScores = new Dictionary<string,CurrentScoreDto>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in historicalScores)
        {
            var teamTag = item.Key;
            var matches = item.Value;
            if (matches.Count == 0)
            {
                throw new InvalidOperationException($"No historical matches for team {teamTag}");
            }
            int totalPoints = 0;
            int placementPoints = 0;
            foreach(var match in matches)
            {
                int matchPlacementPoints = _scoringCalculator.GetPlacementPoints(match.Placement);
                int matchKillPoints = _scoringCalculator.GetKillPoints(match.Kills);
                int totalpts = matchKillPoints+matchPlacementPoints;
                totalPoints += totalpts;
                placementPoints+=matchPlacementPoints;
            }
            var lastMatch = matches[matches.Count-1];
            var LastMatchPlacementPoints = _scoringCalculator.GetPlacementPoints(lastMatch.Placement);
            var LastMatchPoints = LastMatchPlacementPoints+_scoringCalculator.GetKillPoints(lastMatch.Kills);
            var LastMatchDamage = lastMatch.Damage;
            
            var currentScore = new CurrentScoreDto();
            currentScore.TotalPoints = totalPoints;
            currentScore.PlacementPoints = placementPoints;
            currentScore.LastMatchPoints= LastMatchPoints;
            //currentScore.LastMatchPlacementPoints =	LastMatchPlacementPoints;
            currentScore.LastMatchPlacement = lastMatch.Placement;
            currentScore.LastMatchDamage	= LastMatchDamage;
         
            currentScores[teamTag] = currentScore;

        }
        
        return currentScores;
    }
}