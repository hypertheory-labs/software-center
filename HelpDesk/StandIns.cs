/// <summary>Which versions of other people's servers we run, in the app and in the tests. They should be whatever production has.</summary>
internal static class StandIns
{
    // SQL Server 2025, because Polecat needs its JSON type. Only built for amd64: on an arm64 Mac it runs in emulation.
    public const string SqlServer = "2025-CU11-ubuntu-24.04";
    public const string Nats = "2.15";
}
