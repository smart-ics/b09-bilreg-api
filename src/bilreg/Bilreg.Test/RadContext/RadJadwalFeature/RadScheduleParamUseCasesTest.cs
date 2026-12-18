using Bilreg.Application.RadContext.RadJadwalFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.RadContext.RadJadwalFeature;

public class RadScheduleParamUseCasesTest
{
    private static RadScheduleParamDto MakeDto(
        string id = "RSP001",
        string modality = "CT",
        string tarifId = "",
        string tarifName = "",
        int duration = 20,
        int buffer = 10,
        string prep = "Puasa",
        string lab = "Kreatinin",
        bool isActive = true) =>
        new(
            id,
            modality,
            tarifId,
            tarifName,
            duration,
            buffer,
            prep,
            lab,
            isActive,
            "USR01",
            new DateTime(2026, 12, 18, 8, 0, 0),
            "USR01",
            new DateTime(2026, 12, 18, 8, 0, 0));

    public class CreateHandlerTest
    {
        private readonly Mock<IRadScheduleParamDal> _dalMock = new();
        private readonly Mock<ITglJamProvider> _clockMock = new();
        private readonly RadScheduleParamCreateHandler _sut;

        public CreateHandlerTest()
        {
            _clockMock.Setup(x => x.Now).Returns(new DateTime(2026, 12, 18, 9, 0, 0));
            _sut = new RadScheduleParamCreateHandler(_dalMock.Object, _clockMock.Object);
        }

        [Fact]
        public async Task Handle_WhenUnique_InsertsAndReturnsDto()
        {
            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "")).Returns((RadScheduleParamDto?)null);

            var cmd = new RadScheduleParamCreateCmd(
                "ct", null, null, 25, 10, "Puasa 4 jam", "Ureum", true, "USR01");

            var result = await _sut.Handle(cmd, CancellationToken.None);

            result.Modality.Should().Be("CT");
            result.TarifId.Should().BeEmpty();
            result.DurationMinutes.Should().Be(25);
            result.TurnaroundBufferMinutes.Should().Be(10);
            _dalMock.Verify(x => x.Insert(It.Is<RadScheduleParamDto>(d => d.ScheduleParamId == result.ScheduleParamId)), Times.Once);
        }

        [Fact]
        public async Task Handle_WhenModalityAndTarifAlreadyExist_ThrowsInvalidOperationException()
        {
            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "TRF01"))
                .Returns(MakeDto(tarifId: "TRF01", tarifName: "CT Kepala"));

            var cmd = new RadScheduleParamCreateCmd(
                "CT", "TRF01", "CT Kepala", 30, 15, "", "", true, "USR01");

            var act = () => _sut.Handle(cmd, CancellationToken.None);

            await act.Should().ThrowAsync<InvalidOperationException>();
            _dalMock.Verify(x => x.Insert(It.IsAny<RadScheduleParamDto>()), Times.Never);
        }
    }

    public class UpdateHandlerTest
    {
        private readonly Mock<IRadScheduleParamDal> _dalMock = new();
        private readonly Mock<ITglJamProvider> _clockMock = new();
        private readonly RadScheduleParamUpdateHandler _sut;

        public UpdateHandlerTest()
        {
            _clockMock.Setup(x => x.Now).Returns(new DateTime(2026, 12, 18, 10, 0, 0));
            _sut = new RadScheduleParamUpdateHandler(_dalMock.Object, _clockMock.Object);
        }

        [Fact]
        public async Task Handle_WhenExistsAndNoDuplicate_UpdatesAndReturnsDto()
        {
            var existing = MakeDto("RSP001", "CT", "", "");
            _dalMock.Setup(x => x.GetData("RSP001")).Returns(existing);
            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "")).Returns(existing);

            var cmd = new RadScheduleParamUpdateCmd(
                "RSP001", "CT", "", "", 35, 15, "Puasa 6 jam", "eGFR", false, "USR02");

            var result = await _sut.Handle(cmd, CancellationToken.None);

            result.DurationMinutes.Should().Be(35);
            result.TurnaroundBufferMinutes.Should().Be(15);
            result.IsActive.Should().BeFalse();
            result.UpdUser.Should().Be("USR02");
            _dalMock.Verify(x => x.Update(It.Is<RadScheduleParamDto>(d => d.ScheduleParamId == "RSP001")), Times.Once);
        }

        [Fact]
        public async Task Handle_WhenNotFound_ThrowsKeyNotFoundException()
        {
            _dalMock.Setup(x => x.GetData("RSP-404")).Returns((RadScheduleParamDto?)null);

            var cmd = new RadScheduleParamUpdateCmd(
                "RSP-404", "CT", "", "", 20, 10, "", "", true, "USR01");

            var act = () => _sut.Handle(cmd, CancellationToken.None);

            await act.Should().ThrowAsync<KeyNotFoundException>();
        }

        [Fact]
        public async Task Handle_WhenDuplicateOwnedByAnotherRecord_ThrowsInvalidOperationException()
        {
            var existing = MakeDto("RSP001", "CT", "", "");
            var other = MakeDto("RSP002", "CT", "TRF01", "CT Kepala");
            _dalMock.Setup(x => x.GetData("RSP001")).Returns(existing);
            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "TRF01")).Returns(other);

            var cmd = new RadScheduleParamUpdateCmd(
                "RSP001", "CT", "TRF01", "CT Kepala", 30, 10, "", "", true, "USR01");

            var act = () => _sut.Handle(cmd, CancellationToken.None);

            await act.Should().ThrowAsync<InvalidOperationException>();
            _dalMock.Verify(x => x.Update(It.IsAny<RadScheduleParamDto>()), Times.Never);
        }
    }

    public class DeleteHandlerTest
    {
        private readonly Mock<IRadScheduleParamDal> _dalMock = new();
        private readonly RadScheduleParamDeleteHandler _sut;

        public DeleteHandlerTest()
        {
            _sut = new RadScheduleParamDeleteHandler(_dalMock.Object);
        }

        [Fact]
        public async Task Handle_WhenExists_DeletesRecord()
        {
            _dalMock.Setup(x => x.GetData("RSP001")).Returns(MakeDto("RSP001"));

            await _sut.Handle(new RadScheduleParamDeleteCmd("RSP001"), CancellationToken.None);

            _dalMock.Verify(x => x.Delete("RSP001"), Times.Once);
        }

        [Fact]
        public async Task Handle_WhenNotFound_ThrowsKeyNotFoundException()
        {
            _dalMock.Setup(x => x.GetData("RSP-404")).Returns((RadScheduleParamDto?)null);

            var act = () => _sut.Handle(new RadScheduleParamDeleteCmd("RSP-404"), CancellationToken.None);

            await act.Should().ThrowAsync<KeyNotFoundException>();
            _dalMock.Verify(x => x.Delete(It.IsAny<string>()), Times.Never);
        }
    }

    public class QueryHandlersTest
    {
        private readonly Mock<IRadScheduleParamDal> _dalMock = new();

        [Fact]
        public async Task GetHandler_ReturnsDtoFromDal()
        {
            var expected = MakeDto("RSP001");
            _dalMock.Setup(x => x.GetData("RSP001")).Returns(expected);

            var sut = new RadScheduleParamGetHandler(_dalMock.Object);
            var result = await sut.Handle(new RadScheduleParamGetQuery("RSP001"), CancellationToken.None);

            result.Should().Be(expected);
        }

        [Fact]
        public async Task ListHandler_NormalizesModalityAndReturnsList()
        {
            var list = new List<RadScheduleParamDto> { MakeDto("RSP001", "CT") };
            _dalMock.Setup(x => x.ListData("CT", false)).Returns(list);

            var sut = new RadScheduleParamListHandler(_dalMock.Object);
            var result = await sut.Handle(new RadScheduleParamListQuery(" ct ", false), CancellationToken.None);

            result.Should().HaveCount(1);
        }
    }

    public class ResolveHandlerTest
    {
        private readonly Mock<IRadScheduleParamDal> _dalMock = new();
        private readonly RadScheduleParamResolveHandler _sut;

        public ResolveHandlerTest()
        {
            _sut = new RadScheduleParamResolveHandler(_dalMock.Object);
        }

        [Fact]
        public async Task Handle_WhenActiveTarifOverrideExists_PrioritizesTarifOverride()
        {
            var tarifOverride = MakeDto("RSP-TRF", "CT", "TRF01", "CT Kontras", duration: 45, buffer: 15, isActive: true);
            var modalityDefault = MakeDto("RSP-DEF", "CT", "", "", duration: 20, buffer: 10, isActive: true);

            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "TRF01")).Returns(tarifOverride);
            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "")).Returns(modalityDefault);

            var result = await _sut.Handle(new RadScheduleParamResolveQuery("ct", "TRF01"), CancellationToken.None);

            result.Should().Be(tarifOverride);
        }

        [Fact]
        public async Task Handle_WhenTarifOverrideMissing_FallsBackToModalityDefault()
        {
            var modalityDefault = MakeDto("RSP-DEF", "CT", "", "", duration: 20, buffer: 10, isActive: true);

            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "TRF99")).Returns((RadScheduleParamDto?)null);
            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "")).Returns(modalityDefault);

            var result = await _sut.Handle(new RadScheduleParamResolveQuery("CT", "TRF99"), CancellationToken.None);

            result.Should().Be(modalityDefault);
        }

        [Fact]
        public async Task Handle_WhenTarifOverrideInactive_FallsBackToActiveModalityDefault()
        {
            var inactiveOverride = MakeDto("RSP-TRF", "CT", "TRF01", "CT Kontras", duration: 45, buffer: 15, isActive: false);
            var modalityDefault = MakeDto("RSP-DEF", "CT", "", "", duration: 20, buffer: 10, isActive: true);

            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "TRF01")).Returns(inactiveOverride);
            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "")).Returns(modalityDefault);

            var result = await _sut.Handle(new RadScheduleParamResolveQuery("CT", "TRF01"), CancellationToken.None);

            result.Should().Be(modalityDefault);
        }

        [Fact]
        public async Task Handle_WhenNeitherActiveOverrideNorActiveDefaultExists_ReturnsNull()
        {
            var inactiveDefault = MakeDto("RSP-DEF", "CT", "", "", duration: 20, buffer: 10, isActive: false);

            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "TRF01")).Returns((RadScheduleParamDto?)null);
            _dalMock.Setup(x => x.GetByModalityAndTarif("CT", "")).Returns(inactiveDefault);

            var result = await _sut.Handle(new RadScheduleParamResolveQuery("CT", "TRF01"), CancellationToken.None);

            result.Should().BeNull();
        }

        [Fact]
        public async Task Handle_WhenTarifIdIsNull_ReturnsActiveModalityDefault()
        {
            var modalityDefault = MakeDto("RSP-DEF", "MRI", "", "", duration: 45, buffer: 15, isActive: true);
            _dalMock.Setup(x => x.GetByModalityAndTarif("MRI", "")).Returns(modalityDefault);

            var result = await _sut.Handle(new RadScheduleParamResolveQuery("MRI", null), CancellationToken.None);

            result.Should().Be(modalityDefault);
            _dalMock.Verify(x => x.GetByModalityAndTarif("MRI", ""), Times.Once);
        }
    }
}
