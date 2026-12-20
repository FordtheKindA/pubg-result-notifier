using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using ServicePractice.Data;
using ServicePractice.Models;
using System.Text.RegularExpressions;
using System.Text.Json;



namespace ServicePractice.Services;

public class MatchResultService
{
    private readonly ScoringCalculator _scoringCalculator;
    private readonly ExternalApiService _externalApiService;

    public MatchResultService(
        ScoringCalculator scoringCalculator,
        ExternalApiService externalApiService)
    {
        _scoringCalculator = scoringCalculator;
        _externalApiService = externalApiService;
    }
    public async Task<MatchResult?> BuildMatchResultAsync(
    string matchId,
    int matchNumber,
    string tournamentId
    ){
            var match =
                await _externalApiService.GetPubgMatchAsync(matchId);

            if (match == null)
            {
                return null;
            }

            var rosters = match.Included
                .Where(x => x.Type == "roster")
                .ToList();

            var participants = match.Included
                .Where(x => x.Type == "participant")
                .ToList();

            List<TeamResult> teamResults = new();

            foreach (var roster in rosters)
            {
                var participantIds =
                    roster.Relationships?
                        .Participants?
                        .Data;

                if (participantIds == null)
                {
                    continue;
                }

                string teamTag = "";
                int totalKills = 0;
                double totalDamage = 0;

                foreach (var p in participantIds)
                {
                    var player = participants
                        .FirstOrDefault(x => x.Id == p.Id);

                    if (player == null)
                    {
                        continue;
                    }

                    totalKills +=
                        player.Attributes?
                            .Stats?
                            .Kills ?? 0;
                    totalDamage +=player.Attributes?
                            .Stats?
                            .DamageDealt ?? 0;

                    if (string.IsNullOrEmpty(teamTag))
                    {
                        string name =
                            player.Attributes?
                                .Stats?
                                .Name ?? "";

                        if (name.Contains('_'))
                        {
                            teamTag = name.Split('_')[0];
                        }
                    }
                }

                int placement =
                    roster.Attributes?
                        .Stats?
                        .Rank ?? 0;

                int killPoints =
                    _scoringCalculator.GetKillPoints(totalKills);

                int placementPoints =
                    _scoringCalculator.GetPlacementPoints(placement);

                var teamResult = new TeamResult
                {
                    TeamTag = teamTag,
                    Placement = placement,
                    Kills = totalKills,
                    KillPoints = killPoints,
                    PlacementPoints = placementPoints,
                    MatchPoints = killPoints + placementPoints,
                    TotalDamage = totalDamage
                };

                teamResults.Add(teamResult);
            }

            return new MatchResult
            {
                MatchId = match.Data.Id,
                TournamentId = tournamentId,
                CreatedAt = match.Data.Attributes.CreatedAt,
                MapName = match.Data.Attributes.MapName,
                MatchNumber = matchNumber,
                Teams = teamResults
            };
        }
}