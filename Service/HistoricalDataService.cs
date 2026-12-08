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

    public HistoricalDataService(
        MatchResultService matchResultService
        )
    {
        _matchResultService = matchResultService;
    }
    public async Task<Dictionary<string, List<int>>> BuildHistoricalScoresAsync(
    List<string> matchIds,
    string tournamentId)
    {
        var historicalScores = new Dictionary<string, List<int>>(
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
                    historicalScores[team.TeamTag] = new List<int>();
                }

                historicalScores[team.TeamTag].Add(team.MatchPoints);
            }
        }

        return historicalScores;
    }
}