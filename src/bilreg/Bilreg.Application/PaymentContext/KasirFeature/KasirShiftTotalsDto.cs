namespace Bilreg.Application.PaymentContext.KasirFeature;

public record KasirShiftTotalsDto(
    decimal TotalTerima,
    decimal TotalKeluar,
    decimal TotalDebit = 0,
    decimal TotalKredit = 0,
    decimal TotalQris = 0,
    decimal TotalTransfer = 0,
    decimal TotalNonTunai = 0);
