/// <summary>Which versions of other people's servers we run, in the app and in the tests. They should be whatever production has.</summary>
internal static class StandIns
{
    public const string Postgres = "18.6";
    public const string Nats = "2.15";
}
