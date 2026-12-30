/// <summary>A live line that hangs over somebody's door. Nobody comes out past it until the power company has cut it.</summary>
public class DownedLine : Obstacle
{
    public LiveWireZone zone;

    public override VehicleKind ClearedBy => VehicleKind.None;
    public override string Task => "have the power cut";
    public override string Hint => LoadoutState.Has(RescueItemId.Radio) ? "Live line over this door - have the power cut first" : "Live line over this door - no Radyo packed to have the power cut";

    void Update() { if (!Cleared && zone != null && !zone.IsLive) Clear(); }
}
