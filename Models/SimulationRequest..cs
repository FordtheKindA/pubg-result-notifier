namespace ServicePractice.Models;
public class SimulationRequest

{
    public Dictionary<string, List<MatchRecordDto>> HistoricalScores { get; set; } = new();
    public Dictionary<string, CurrentScoreDto> CurrentScores { get; set; } = new();
    public int RemainingMatches { get; set; }
    public List<int> Targets  { get; set; } = new();
    public int NumSimulations { get; set; }

    public int? Seed { get; set; }

    
}