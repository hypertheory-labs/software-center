using Alba;
using Testcontainers.PostgreSql;

namespace VendorManagement.Tests;


public class VendorManagementHost : IAsyncLifetime
{
    public IAlbaHost Host { get; private set; } = null!;

    private PostgreSqlContainer _pgContainer = new PostgreSqlBuilder("postgres:17").Build();

    public async ValueTask InitializeAsync()
    {
        await _pgContainer.StartAsync();
        Host = await AlbaHost.For<Program>()
            .WithConfiguration("ConnectionStrings:software", _pgContainer.GetConnectionString());
        

    }

    public async ValueTask DisposeAsync()
    {
        if (Host is not null) await Host.DisposeAsync();
        await _pgContainer.DisposeAsync();
    }
}