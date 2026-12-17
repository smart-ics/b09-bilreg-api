using Ardalis.GuardClauses;
using Bilreg.Application.AccountingContext.JurnalFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Application.PaymentContext.RegOutFeature.RegOutAgg;
using Bilreg.Application.PaymentContext.TataRekeningFeature;
using Bilreg.Application.PaymentContext.TataRekeningFeature.Dtos;
using Bilreg.Application.PaymentContext.TrsBillingFeature;
using Bilreg.Application.Shared;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.PaymentContext.TataRekeningFeature;
using Bilreg.Domain.Shared;
using MediatR;
using Nuna.Lib.ValidationHelper;

namespace Bilreg.Application.PaymentContext.AlokasiPembayaranFeature;

public record FinalizeFinancialResponsibilityCommand(
    string RegId, string UserId,
    DateTime? FinalizationDate) : IRequest<FinalizeFinancialResponsibilityResponse>, IRegKey;

public record FinalizeFinancialResponsibilityResponse(TataRekeningSummaryDto Summary);

public class FinalizeFinancialResponsibilityHandler
    : IRequestHandler<FinalizeFinancialResponsibilityCommand, FinalizeFinancialResponsibilityResponse>
{
    private readonly ITataRekeningRepo _tataRekeningRepo;
    private readonly ITrsBillingRepo _trsBillingRepo;
    private readonly IRegRepo? _regRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserContext _currentUser;
    private readonly ITglJamProvider _tglJamProvider;
    private readonly IFinancialVerificationDomainService? _financialVerificationService;
    private readonly IRegAktifRepo? _regAktifRepo;
    private readonly IRegBiayaRepo? _regBiayaRepo;
    private readonly ITrsDirectDal? _trsDirectDal;
    private readonly IJurnalDal? _jurnalDal;
    private readonly IJurnalRoService? _jurnalRoService;

    public FinalizeFinancialResponsibilityHandler(
        ITataRekeningRepo tataRekeningRepo,
        ITrsBillingRepo trsBillingRepo,
        IRegRepo regRepo,
        IUnitOfWork unitOfWork,
        ICurrentUserContext currentUser,
        ITglJamProvider tglJamProvider,
        IFinancialVerificationDomainService? financialVerificationService = null,
        IRegAktifRepo? regAktifRepo = null,
        IRegBiayaRepo? regBiayaRepo = null,
        ITrsDirectDal? trsDirectDal = null,
        IJurnalDal? jurnalDal = null,
        IJurnalRoService? jurnalRoService = null)
    {
        _tataRekeningRepo = tataRekeningRepo;
        _trsBillingRepo = trsBillingRepo;
        _regRepo = regRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _tglJamProvider = tglJamProvider;
        _financialVerificationService = financialVerificationService;
        _regAktifRepo = regAktifRepo;
        _regBiayaRepo = regBiayaRepo;
        _trsDirectDal = trsDirectDal;
        _jurnalDal = jurnalDal;
        _jurnalRoService = jurnalRoService;
    }

    public FinalizeFinancialResponsibilityHandler(
        ITataRekeningRepo tataRekeningRepo,
        ITrsBillingRepo trsBillingRepo,
        IUnitOfWork unitOfWork,
        ICurrentUserContext currentUser,
        ITglJamProvider tglJamProvider,
        IFinancialVerificationDomainService financialVerificationService)
        : this(tataRekeningRepo, trsBillingRepo, null!, unitOfWork, currentUser, tglJamProvider, financialVerificationService, null)
    {
    }

    public Task<FinalizeFinancialResponsibilityResponse> Handle(
        FinalizeFinancialResponsibilityCommand request,
        CancellationToken cancellationToken)
    {
        Guard.Against.NullOrWhiteSpace(request.RegId);
        Guard.Against.NullOrWhiteSpace(request.UserId);

        var petugasVerif = request.UserId;
        Guard.Against.NullOrWhiteSpace(petugasVerif);

        using var scope = _unitOfWork.Begin();

        var tataRekening = _tataRekeningRepo.LoadEntity(request)
            .GetValueOrThrow($"Tata Rekening '{request.RegId}' tidak ditemukan.");

        // Hard Blocking Guard: seluruh hari rawat inap wajib sudah dibebankan sewa kamar
        // (Room Charge) sebelum tagihan episode dapat difinalisasi.
        if (_financialVerificationService is not null)
        {
            var completeness = _financialVerificationService.ValidateRoomChargeCompleteness(request.RegId);
            if (!completeness.IsComplete)
                throw new BusinessValidationException(
                    "Tagihan episode rawat inap tidak dapat difinalisasi. Terdapat hari rawat inap yang belum dibebankan sewa kamar (Room Charge). Pastikan pembebanan harian telah diproses sampai dengan pelepasan bed riil.");
        }

        var occurredAt = request.FinalizationDate ?? _tglJamProvider.Now;

        if (tataRekening.Status == TataRekeningStatusEnum.Closed &&
            tataRekening.FinancialVerificationStatus == FinancialVerificationStatusEnum.NotVerified)
        {
            tataRekening.CompleteFinancialVerification(petugasVerif, occurredAt);
        }

        var adminTrsIds = _regBiayaRepo?.ListData(request)?
            .Where(x => !string.IsNullOrWhiteSpace(x.ReffBlId))
            .Select(x => x.ReffBlId)
            .Distinct()
            .ToList() ?? [];

        tataRekening.FinalizeFinancialResponsibility(petugasVerif, occurredAt, adminTrsIds);

        _tataRekeningRepo.SaveChanges(tataRekening);
        foreach (var bill in tataRekening.ListTrsBill)
            _trsBillingRepo.SaveChanges(bill);

        if (_trsDirectDal is not null && _jurnalDal is not null)
        {
            foreach (var trsId in adminTrsIds)
            {
                _trsDirectDal.UpdateTimestamp(trsId, occurredAt, 5m);
                _jurnalDal.UpdateTimestamp(trsId, occurredAt);
            }
        }

        if (_regRepo is not null)
        {
            var reg = _regRepo.LoadEntity(request)
                .GetValueOrThrow($"Registrasi '{request.RegId}' tidak ditemukan.");
            reg.SetKeluar(petugasVerif, occurredAt);
            _regRepo.SaveChanges(reg);
            _regAktifRepo?.Delete(request);
        }

        _jurnalRoService?.Generate(request.RegId, petugasVerif);

        scope.Complete();

        return Task.FromResult(
            new FinalizeFinancialResponsibilityResponse(TataRekeningApplicationMapper.ToSummaryDto(tataRekening)));
    }
}
