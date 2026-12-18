namespace Bilreg.Domain.ApotekContext.QueueFeature;

public sealed record ServicePointWorkstationModel
{
    private ServicePointWorkstationModel(
        string servicePointId,
        string workstationId,
        int sortOrder,
        string crtUser,
        DateTime crtDate)
    {
        ServicePointId = servicePointId;
        WorkstationId = workstationId;
        SortOrder = sortOrder;
        CrtUser = crtUser;
        CrtDate = crtDate;
    }

    public string ServicePointId { get; }
    public string WorkstationId { get; }
    public int SortOrder { get; }
    public string CrtUser { get; }
    public DateTime CrtDate { get; }

    public static ServicePointWorkstationModel Create(
        string servicePointId,
        string workstationId,
        int sortOrder,
        string crtUser,
        DateTime crtDate)
    {
        if (string.IsNullOrWhiteSpace(servicePointId))
            throw new ArgumentException("servicePointId is required.", nameof(servicePointId));
        if (string.IsNullOrWhiteSpace(workstationId))
            throw new ArgumentException("workstationId is required.", nameof(workstationId));
        if (sortOrder < 0)
            throw new ArgumentException("sortOrder must be >= 0.", nameof(sortOrder));

        return new ServicePointWorkstationModel(
            servicePointId.Trim(),
            workstationId.Trim(),
            sortOrder,
            string.IsNullOrWhiteSpace(crtUser) ? string.Empty : crtUser.Trim(),
            crtDate);
    }

    public static ServicePointWorkstationModel Rehydrate(
        string servicePointId,
        string workstationId,
        int sortOrder,
        string crtUser,
        DateTime crtDate)
        => Create(servicePointId, workstationId, sortOrder, crtUser, crtDate);
}
