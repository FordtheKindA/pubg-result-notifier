public class TeamResult
{
    public string TeamTag { get; set; } = "";
    public int Placement { get; set; }
    public int Kills { get; set; }

    public int PlacementPoints { get; set; }
    public int KillPoints { get; set; }
    public int MatchPoints { get; set; }
    public double TotalDamage { get; set; }
}