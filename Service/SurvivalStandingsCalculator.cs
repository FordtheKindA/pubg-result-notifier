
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
        int currentDay = 0;

        for (int day = 1; day <= 4; day++)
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

        if (currentDay == 0)
            return null;

        
        if (matchResult.MatchNumber > 5)
            return null;

        var cumulative = new Dictionary<string, int>(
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

        
        for (int day = 1; day < currentDay; day++)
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

            int matchCount = await dbContext.SentMatches
                .CountAsync(
                    x => x.TournamentId == previousId,
                    stoppingToken);

            if (matchCount == 5 && dailyScores.Count > 0)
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

       
        foreach (var team in matchResult.Teams)
        {
            today[team.TeamTag] =
                today.GetValueOrDefault(team.TeamTag)
                + team.MatchPoints;
        }

        AddScores(today);

        int completedMatches = processedMatches + 1;

        // ตัด Daily Winner เมื่อประมวลผลครบ 5 เกม
        if (completedMatches == 5 &&
            matchResult.MatchNumber == 5)
        {
            Qualify(today, currentDay);
        }

        if (completedMatches != matchResult.MatchNumber)
        {
            notes.Add("Match sequence incomplete");
        }

        var remaining = cumulative
            .Where(x => !qualified.Contains(x.Key))
            .OrderByDescending(x => x.Value)
            .ThenBy(x => x.Key)
            .ToList();

        var sb = new StringBuilder();

        sb.AppendLine(
            $"**SURVIVAL DAY {currentDay} | " +
            $"MATCH {matchResult.MatchNumber}**");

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

        if (notes.Count > 0)
        {
            sb.AppendLine("Provisional standings");
            sb.AppendLine(string.Join(" | ", notes));
        }

        return sb.ToString();
    }
}
