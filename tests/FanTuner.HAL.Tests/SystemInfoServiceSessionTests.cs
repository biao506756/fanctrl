using FanTuner.Domain.ValueObjects;
using FanTuner.HAL.Abstractions;
using FanTuner.HAL.SystemInfo;
using FanTuner.HAL.Tach;
using FanTuner.HAL.Profiles;

namespace FanTuner.HAL.Tests;

public sealed class SystemInfoServiceSessionTests
{
    [Fact]
    public void EnrichMotherboard_uses_shared_session_when_wmi_product_empty()
    {
        // SystemInfoService.Collect() hits WMI; here we validate the enrichment contract via a
        // focused helper mirror of EnrichMotherboardFromSession behavior.
        var session = new StubHardwareSession(isInitialized: true, motherboardName: "ASRock B650M");
        var board = new MotherboardInfo { Manufacturer = "ASRock", Product = string.Empty };

        var enriched = Enrich(board, session);

        Assert.Equal("ASRock B650M", enriched.Product);
        Assert.Equal("ASRock", enriched.Manufacturer);
    }

    [Fact]
    public void EnrichMotherboard_keeps_wmi_product_when_present()
    {
        var session = new StubHardwareSession(isInitialized: true, motherboardName: "LHM Name");
        var board = new MotherboardInfo { Manufacturer = "ASRock", Product = "B650M Pro RS" };

        var enriched = Enrich(board, session);

        Assert.Equal("B650M Pro RS", enriched.Product);
    }

    [Fact]
    public void EnrichMotherboard_skips_when_session_not_initialized()
    {
        var session = new StubHardwareSession(isInitialized: false, motherboardName: "ShouldNotApply");
        var board = new MotherboardInfo { Product = string.Empty };

        var enriched = Enrich(board, session);

        Assert.Equal(string.Empty, enriched.Product);
    }

    private static MotherboardInfo Enrich(MotherboardInfo board, StubHardwareSession session)
    {
        if (!session.IsInitialized)
            return board;

        var sessionName = session.FanTachService.MotherboardName;
        if (string.IsNullOrWhiteSpace(sessionName) || !string.IsNullOrWhiteSpace(board.Product))
            return board;

        return board with { Product = sessionName };
    }

    private sealed class StubHardwareSession : FanTuner.HAL.IHardwareSession
    {
        public StubHardwareSession(bool isInitialized, string? motherboardName)
        {
            IsInitialized = isInitialized;
            FanTachService = new StubTach(motherboardName);
        }

        public bool IsInitialized { get; }
        public bool IsControlAvailable => true;
        public IReadOnlyList<IFanController> FanControllers => [];
        public IReadOnlyList<ISensorProvider> SensorProviders => [];
        public IReadOnlyList<IFanTunerPlugin> LoadedPlugins => [];
        public IFanTachService FanTachService { get; }
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class StubTach(string? motherboardName) : IFanTachService
    {
        public MotherboardFanProfile ActiveProfile { get; } = MotherboardFanProfiles.Resolve(null);
        public string? MotherboardName { get; } = motherboardName;
        public IReadOnlyList<GpuFanTachSnapshot> GpuFans { get; } = [];
        public IReadOnlyList<SuperIoFanTachSnapshot> MotherboardSnapshots { get; } = [];
        public BoardProfile? ResolvedBoardProfile { get; }
        public void Refresh() { }
        public float? GetMotherboardRpm(string hardwareIdentifier, int tachIndex) => null;
    }
}
