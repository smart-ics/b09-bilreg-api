using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using MediatR;

namespace Bilreg.Application.BedUsageContext.KamarOperasiFeature.UseCases;

public record OkPreOpEmergencyOverriddenEvent(PreOpClearanceModel Clearance, DateTime OccurredAt)
    : INotification;
