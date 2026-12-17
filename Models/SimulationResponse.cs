namespace ServicePractice.Models;
public class SimulationResponse

{
    public Dictionary<string, Dictionary<int,double>> Probability { get; set; } = new();
    public Dictionary<int,CutoffStatsDto> Cutoff { get; set; } = new();

}
