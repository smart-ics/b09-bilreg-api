using System.Text.Json;
using Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Application.ApotekContext.TelaahResepFeature;
using Bilreg.Infrastructure.ApotekContext.PenjualanFeature;
using Bilreg.Infrastructure.SalesContext.ResepFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using FluentAssertions;
using Moq;
using Xunit;
using Xunit.Abstractions;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class ResepSearchCrossDateAndQueueTest
{
    private readonly ITestOutputHelper _output;

    public ResepSearchCrossDateAndQueueTest(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Search_By_RegId_And_QueueLabel_Returns_Prescription_With_Billed_Status()
    {
        var opt = ConnStringHelper.GetTestEnv();
        var resepDal = new ResepDal(opt);
        var resepBrgDal = new ResepBrgDal(opt);
        var resepRepo = new ResepRepo(resepDal, resepBrgDal);

        var penjualanDal = new PenjualanDal(opt);
        var penjualanItemDal = new PenjualanItemDal(opt);
        var penjualanRepo = new PenjualanRepo(penjualanDal, penjualanItemDal, opt);

        var mockTelaah = new Mock<ITelaahResepRepo>();
        var mockMapping = new Mock<IPharmacyQueueMappingRepo>();
        var mockClock = new Mock<Nuna.Lib.ValidationHelper.ITglJamProvider>();
        mockClock.Setup(x => x.Now).Returns(new DateTime(2026, 11, 18, 10, 0, 0));

        var handler = new PenjualanSearchResepHandler(resepRepo, penjualanRepo, mockTelaah.Object, mockMapping.Object, mockClock.Object);

        // Test 1: Search by RG01376590 with Date = null (cross-date search)
        var resNullDate = await handler.Handle(new PenjualanSearchResepQry("RG01376590"), default);
        _output.WriteLine($"With Date null (RG01376590): Count = {resNullDate.Count}");
        resNullDate.Should().NotBeEmpty();
        resNullDate[0].ResepId.Should().Be("KP0309043A");
        resNullDate[0].IsBilled.Should().BeTrue();

        // Test 2: Search by QueueLabel B002
        var resQueue = await handler.Handle(new PenjualanSearchResepQry("B002"), default);
        _output.WriteLine($"With Query B002: Count = {resQueue.Count}");
        resQueue.Should().NotBeEmpty();
        resQueue[0].ResepId.Should().BeOneOf("KP0309043A", "KP0309511A");

        // Test 3: Search with explicit Date
        var resDate = await handler.Handle(new PenjualanSearchResepQry("RG01376590", new DateOnly(2024, 6, 6)), default);
        _output.WriteLine($"With Date 2024-06-06: Count = {resDate.Count}");
        resDate.Should().NotBeEmpty();
        
        var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        var json = JsonSerializer.Serialize(resDate, jsonOptions);
        _output.WriteLine("JSON Output:");
        _output.WriteLine(json);

        resDate.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Search_By_RG01376456_Returns_KP0309511A_With_Billed_Status()
    {
        var opt = ConnStringHelper.GetTestEnv();
        var resepRepo = new ResepRepo(new ResepDal(opt), new ResepBrgDal(opt));
        var penjualanRepo = new PenjualanRepo(new PenjualanDal(opt), new PenjualanItemDal(opt), opt);

        var mockTelaah = new Mock<ITelaahResepRepo>();
        var mockMapping = new Mock<IPharmacyQueueMappingRepo>();
        var mockClock = new Mock<Nuna.Lib.ValidationHelper.ITglJamProvider>();
        mockClock.Setup(x => x.Now).Returns(new DateTime(2026, 12, 3, 12, 0, 0));

        var handler = new PenjualanSearchResepHandler(resepRepo, penjualanRepo, mockTelaah.Object, mockMapping.Object, mockClock.Object);

        var result = await handler.Handle(new PenjualanSearchResepQry("RG01376456"), default);
        result.Should().NotBeEmpty();
        result[0].RegId.Should().Be("RG01376456");
        result[0].ResepId.Should().Be("KP0309511A");
        result[0].IsBilled.Should().BeTrue();
        result[0].Items.Should().HaveCount(7);
    }
}
