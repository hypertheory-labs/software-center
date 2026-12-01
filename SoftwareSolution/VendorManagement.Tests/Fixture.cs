
using Alba;
using Testcontainers.PostgreSql;

// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract

namespace VendorManagement.Tests;



public  class VendorManagementHost : IAsyncLifetime
{
    public IAlbaHost Host { get; private set; } = null!;

    public string? WhyNoAsyncBoundary => null;
    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder("postgres:17").Build();
   
   

    public async ValueTask InitializeAsync()
    {
        await _postgresContainer.StartAsync(TestContext.Current.CancellationToken);
        
        Host = await AlbaHost.For<Program>().WithConfiguration("ConnectionStrings:software", _postgresContainer.GetConnectionString()).StartAsync();
       
    }

    public async ValueTask DisposeAsync()
    {
        if (Host is null) return;
        await Host.StopAsync();
        await _postgresContainer.StopAsync();
        Host.Dispose();
    }


}
