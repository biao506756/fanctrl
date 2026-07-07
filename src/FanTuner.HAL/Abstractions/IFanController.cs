namespace FanTuner.HAL.Abstractions;



public interface IFanController : IAsyncDisposable

{

    string Id { get; }

    string ChipName { get; }

    IReadOnlyList<FanChannelInfo> DetectFans();

    Task<float> GetSpeedAsync(int fanIndex, CancellationToken cancellationToken = default);

    Task<FanTachReading> GetTachReadingAsync(int fanIndex, CancellationToken cancellationToken = default);

    Task<byte> GetDutyAsync(int fanIndex, CancellationToken cancellationToken = default);

    Task SetDutyAsync(int fanIndex, byte dutyPercent, CancellationToken cancellationToken = default);

}



public sealed record FanChannelInfo(int Index, string Name, Domain.Enums.FanRole Role = Domain.Enums.FanRole.Other);


