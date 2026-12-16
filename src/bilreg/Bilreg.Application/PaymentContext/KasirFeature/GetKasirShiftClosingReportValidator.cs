using FluentValidation;

namespace Bilreg.Application.PaymentContext.KasirFeature;

public class GetKasirShiftClosingReportValidator : AbstractValidator<GetKasirShiftClosingReportQuery>
{
    public GetKasirShiftClosingReportValidator()
    {
        RuleFor(x => x.ShiftId)
            .NotEmpty().WithMessage("ShiftId wajib diisi.");
    }
}
