namespace ServicePractice.Models;
public class SimulationResponse

{
    public Dictionary<string, double> Probability { get; set; } = new();
    public CutoffStatistics Cutoff { get; set; } = new();

}
public class CutoffStatistics

{

    public double Mean { get; set; }
    public double Median { get; set; }
    public double P90   { get; set; }
    
    
}