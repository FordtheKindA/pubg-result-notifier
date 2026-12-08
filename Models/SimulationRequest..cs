namespace ServicePractice.Models;
public class SimulationRequest

{
    public 	Dictionary<string, List<int>> HistoricalScores { get; set; } = new();
    public Dictionary<string, int> CurrentScores { get; set; } = new();
    public int RemainingMatches { get; set; }
    public int QualifiedSlots { get; set; }
    public int NumSimulations { get; set; }
    
    
}