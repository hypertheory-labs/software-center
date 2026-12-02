using Microsoft.Extensions.DependencyInjection;
using Wolverine.Runtime;

namespace Bff.Yarp.Tests;

public class Crashes(BffHost app)
{
    [Fact]
    public void Lose_no_messages_because_each_is_saved_first() =>
        Assert.Empty(NatsEndpoints.ThatCouldLoseMessages(app.Host.Services.GetRequiredService<IWolverineRuntime>()));
}
