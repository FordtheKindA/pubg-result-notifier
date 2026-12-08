
using Microsoft.EntityFrameworkCore;
using ServicePractice.Data;
using ServicePractice.Models;
using System.Text;

namespace ServicePractice.Services;

public static class SurvivalStandingsCalculator
{
    public static async Task<string?> BuildAsync(
        AppDbContext dbContext,
        IConfiguration configuration,
        string tournamentId,
        IReadOnlyDictionary<string, TeamStanding> standings,
        MatchResult matchResult,
        int processedMatches,
        CancellationToken stoppingToken)
    {
        string? SurvivalFinalId = configuration["Pubg:SurvivalDays:Final"];
        bool isSurvivalFinal = false;
        if (SurvivalFinalId == tournamentId)
        {
            isSurvivalFinal = true;
        }
        int currentDay = 0;
        int totalDays =  configuration.GetValue<int>("Pubg:SurvivalRules:TotalDays");
        int matchesPerDay = configuration.GetValue<int>("Pubg:SurvivalRules:MatchesPerDay");
        int finalTeamCount =  configuration.GetValue<int>("Pubg:SurvivalRules:FinalTeamCount");
        int finalMatches = configuration.GetValue<int>("Pubg:SurvivalRules:FinalMatches");
        int finalQualifiedSlots = configuration.GetValue<int>("Pubg:SurvivalRules:FinalQualifiedSlots");
        for (int day = 1; day <= totalDays; day++)
        {
            string? id =
                configuration[$"Pubg:SurvivalDays:Day{day}"];

            if (string.Equals(
                id, tournamentId,
                StringComparison.OrdinalIgnoreCase))
            {
                currentDay = day;
                break;
            }
        }

        if (currentDay == 0 && isSurvivalFinal==false)
            return null;

        
        if (!isSurvivalFinal &&matchResult.MatchNumber > matchesPerDay)
            return null;

        var cumulative = new Dictionary<string, int>(
            StringComparer.OrdinalIgnoreCase);
        var cumulativePlacement = new Dictionary<string, int>(
            StringComparer.OrdinalIgnoreCase);

        var qualified = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var notes = new List<string>();

        void AddScores(Dictionary<string, int> scores)
        {
            foreach (var team in scores)
            {
                cumulative[team.Key] =
                    cumulative.GetValueOrDefault(team.Key)
                    + team.Value;
            }
        }

        void Qualify(
            Dictionary<string, int> scores,
            int day)
        {
            if (scores.Count == 0)
                return;

            int highest = scores.Values.Max();

            var winners = scores
                .Where(x => x.Value == highest)
                .Select(x => x.Key)
                .ToList();

            if (winners.Count == 1)
            {
                qualified.Add(winners[0]);
            }
            else
            {
                notes.Add(
                    $"Day {day}: Tie-break pending");
            }
        }

        int lastPreviousDay = 0;
        if (isSurvivalFinal)
        {
            lastPreviousDay = totalDays ;
        }
        else
        {
            lastPreviousDay = currentDay-1;
        }
        for (int day = 1; day <= lastPreviousDay; day++)
        {
            string? previousId =
                configuration[$"Pubg:SurvivalDays:Day{day}"];

            if (string.IsNullOrWhiteSpace(previousId))
            {
                notes.Add($"Day {day}: Missing tournament");
                continue;
            }

            var rows = await dbContext.TeamStandings
                .AsNoTracking()
                .Where(x => x.TournamentId == previousId)
                .ToListAsync(stoppingToken);

            var dailyScores = rows.ToDictionary(
                x => x.TeamTag,
                x => x.TotalPoints,
                StringComparer.OrdinalIgnoreCase);

            AddScores(dailyScores);

            foreach (var row in rows)
            {
                if (cumulativePlacement.ContainsKey(row.TeamTag))
                {
                    cumulativePlacement[row.TeamTag]+=row.TotalPlacementPoints;
                }
                else
                {
                    cumulativePlacement[row.TeamTag]=row.TotalPlacementPoints;
                }
            }

            int matchCount = await dbContext.SentMatches
                .CountAsync(
                    x => x.TournamentId == previousId,
                    stoppingToken);

            if (matchCount == matchesPerDay && dailyScores.Count > 0)
            {
                Qualify(dailyScores, day);
            }
            else
            {
                notes.Add($"Day {day}: Results incomplete");
            }
        }

        
        var today = standings.Values.ToDictionary(
            x => x.TeamTag,
            x => x.TotalPoints,
            StringComparer.OrdinalIgnoreCase);

        foreach (var standing in standings.Values)
            {
                if (cumulativePlacement.ContainsKey(standing.TeamTag))
                {
                    cumulativePlacement[standing.TeamTag]+=standing.TotalPlacementPoints;
                }
                else
                {
                    cumulativePlacement[standing.TeamTag]=standing.TotalPlacementPoints;
                }
            }

        HashSet<string> survivalFinalTeams =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var team in matchResult.Teams)
        {
            today[team.TeamTag] =
                today.GetValueOrDefault(team.TeamTag)
                + team.MatchPoints;

            survivalFinalTeams.Add(team.TeamTag);

            if(cumulativePlacement.ContainsKey(team.TeamTag))
            {
                cumulativePlacement[team.TeamTag]+=team.PlacementPoints;
            }
            else
            {
                cumulativePlacement[team.TeamTag]=team.PlacementPoints;
            }
        }
        if (isSurvivalFinal && survivalFinalTeams.Count != finalTeamCount)
        {
            notes.Add(
                $"SF: Expected {finalTeamCount} teams, " +
                $"found {survivalFinalTeams.Count}");
        }
        AddScores(today);

        int completedMatches = processedMatches + 1;

        // ตัด Daily Winner เมื่อประมวลผลครบ 5 เกม
        if (completedMatches == matchesPerDay &&
            matchResult.MatchNumber == matchesPerDay &&!isSurvivalFinal)
        {
            Qualify(today, currentDay);
        }

        if (completedMatches != matchResult.MatchNumber)
        {
            notes.Add("Match sequence incomplete");
        }

        

        var latestMatchTeams = matchResult.Teams.ToDictionary(
        x => x.TeamTag,
        StringComparer.OrdinalIgnoreCase);
        var remaining = cumulative.Where(x => isSurvivalFinal
        ? survivalFinalTeams.Contains(x.Key)
        : !qualified.Contains(x.Key))
        .OrderByDescending(x => x.Value)
        .ThenByDescending(x =>
            cumulativePlacement.GetValueOrDefault(x.Key))
        .ThenByDescending(x =>
            latestMatchTeams.GetValueOrDefault(x.Key)?.MatchPoints ?? 0)
        .ThenByDescending(x =>
            latestMatchTeams.GetValueOrDefault(x.Key)?.PlacementPoints ?? 0)
        .ThenBy(x => x.Key)
        .ToList();

        var sb = new StringBuilder();

        if (isSurvivalFinal)
        {
            sb.AppendLine(
                $"**SURVIVAL FINAL | MATCH {matchResult.MatchNumber}**");
        }
        else
        {
            sb.AppendLine(
                $"**SURVIVAL DAY {currentDay} | MATCH {matchResult.MatchNumber}**");
        }

        if (qualified.Count > 0)
        {
            sb.AppendLine(
                $"Qualified: {string.Join(", ", qualified)}");
        }

        sb.AppendLine("```");
        sb.AppendLine("TEAM      DAY  TOTAL");

        foreach (var team in remaining)
        {
            string daily = today.TryGetValue(
                team.Key, out int points)
                ? points.ToString()
                : "-";

            sb.AppendLine(
                $"{team.Key,-10}{daily,4}{team.Value,7}");
        }

        sb.AppendLine("```");
        if (isSurvivalFinal &&
            completedMatches == finalMatches &&
            matchResult.MatchNumber == finalMatches)
        {
            if (notes.Count == 0 &&
                finalQualifiedSlots > 0 &&
                remaining.Count > finalQualifiedSlots &&
                qualified.Count == totalDays &&
                !survivalFinalTeams.Overlaps(qualified))
            {
                var lastQualified = remaining[finalQualifiedSlots - 1];
                var firstEliminated = remaining[finalQualifiedSlots];

                bool cutoffTied =
                    lastQualified.Value == firstEliminated.Value &&
                    cumulativePlacement[lastQualified.Key] ==
                        cumulativePlacement[firstEliminated.Key] &&
                    latestMatchTeams[lastQualified.Key].MatchPoints ==
                        latestMatchTeams[firstEliminated.Key].MatchPoints &&
                    latestMatchTeams[lastQualified.Key].PlacementPoints ==
                        latestMatchTeams[firstEliminated.Key].PlacementPoints;

                if (!cutoffTied)
                {
                    var finalQualified = remaining
                        .Take(finalQualifiedSlots)
                        .Select(x => x.Key);

                    sb.AppendLine(
                        $"**SF Qualified: {string.Join(", ", finalQualified)}**");
                }
                else
                {
                    notes.Add("SF: Qualification tie-break pending");
                }
            }
            else
            {
                notes.Add("SF: Qualification verification pending");
            }
        }

        if (notes.Count > 0)
        {
            sb.AppendLine("Provisional standings");
            sb.AppendLine(string.Join(" | ", notes));
        }

        return sb.ToString();
    }
}
