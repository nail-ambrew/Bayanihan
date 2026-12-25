/// <summary>What the crew decided on a land mission, for the report and never for the score. Null in <see cref="ReportInput"/> on the water.</summary>
public class CrewDecisions
{
    /// <summary>Whose wall was lifted step by step and held on blocks, or null.</summary>
    public string liftedOff;
    /// <summary>Times it was held past the mark and slipped.</summary>
    public int liftSlips;
    /// <summary>Who was found by calling and listening, by first name.</summary>
    public readonly System.Collections.Generic.List<string> heard = new System.Collections.Generic.List<string>();
    /// <summary>What the neighbours did when they were asked, a sentence each.</summary>
    public readonly System.Collections.Generic.List<string> helped = new System.Collections.Generic.List<string>();
    public Shelter shelter;
    /// <summary>How the aftershock found the crew.</summary>
    public enum Shelter { None, Covered, StayedInVehicle, NotCovered, UnderSomething }
}
