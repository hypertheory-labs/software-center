// One app, one vendor list: a test that starts the list over would pull it out from under another.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]
