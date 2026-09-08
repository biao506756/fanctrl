using FanTuner.Domain.Enums;
using FanTuner.Domain.Services;
using FanTuner.Domain.ValueObjects;

namespace FanTuner.Application.Policies;

public sealed class ChannelPolicyResolver
{
    public FanChannelPolicy Resolve(ControlProfile profile, FanTelemetry fan)
    {
        var channelId = FanChannelIds.Format(fan.ControllerId, fan.Index);
        var existing = profile.ChannelPolicies.FirstOrDefault(p =>
            p.ChannelId.Equals(channelId, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            if (fan.IsPump || fan.Role == FanRole.Pump)
                existing.Role = FanRole.Pump;

            DefaultFanPolicyFactory.Normalize(existing);
            return existing;
        }

        var role = fan.Role;
        if (role == FanRole.Other && fan.IsPump)
            role = FanRole.Pump;

        var created = DefaultFanPolicyFactory.CreateForRole(
            fan.ControllerId,
            fan.Index,
            fan.DisplayName,
            role,
            profile);

        DefaultFanPolicyFactory.Normalize(created);
        return created;
    }
}
