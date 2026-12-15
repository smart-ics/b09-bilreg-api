using FluentValidation;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public class ReopenKasirShiftValidator : AbstractValidator<ReopenKasirShiftCommand>
{
    public ReopenKasirShiftValidator()
    {
        RuleFor(x => x.ShiftId)
            .NotEmpty().WithMessage("ShiftId wajib diisi.");

        RuleFor(x => x.SupervisorId)
            .NotEmpty().WithMessage("SupervisorId wajib diisi.");

        RuleFor(x => x.SupervisorPassword)
            .NotEmpty().WithMessage("SupervisorPassword wajib diisi.");

        RuleFor(x => x.AlasanVoid)
            .NotEmpty().WithMessage("AlasanVoid wajib diisi.");
    }
}
