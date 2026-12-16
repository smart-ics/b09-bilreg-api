namespace Bilreg.Domain.Shared.EmrLabelFeature;

public enum EmrLabelTypeEnum
{
    Soap = 1,
    VitalSign = 2,
    Prescription = 3,
    Medication = 4,
    LabOrder = 5,
    LabResult = 6,
    RadOrder = 7,
    RadResult = 8,
    MedicalProcedure = 9,
    MedProcedurePlan = 10,
    PaResult = 11,
    AssesmentAwal = 12,
    Adime = 13,
    OtherDocuments = 14,
    NoteDrawing = 15,
    Letter = 16,
    Administrative = 17,
    ResumeMedis = 18,
    Sbar = 19,
    Mcu = 20,
    Ecg = 21,
    MicrobiologyResult = 22
}

public static class EmrLabelTypeEnumExtensions
{
    public static string ToCode(this EmrLabelTypeEnum labelType) => labelType switch
    {
        EmrLabelTypeEnum.Soap => "01",
        EmrLabelTypeEnum.VitalSign => "02",
        EmrLabelTypeEnum.Prescription => "03",
        EmrLabelTypeEnum.Medication => "04",
        EmrLabelTypeEnum.LabOrder => "05",
        EmrLabelTypeEnum.LabResult => "06",
        EmrLabelTypeEnum.RadOrder => "07",
        EmrLabelTypeEnum.RadResult => "08",
        EmrLabelTypeEnum.MedicalProcedure => "09",
        EmrLabelTypeEnum.MedProcedurePlan => "10",
        EmrLabelTypeEnum.PaResult => "11",
        EmrLabelTypeEnum.AssesmentAwal => "12",
        EmrLabelTypeEnum.Adime => "13",
        EmrLabelTypeEnum.OtherDocuments => "14",
        EmrLabelTypeEnum.NoteDrawing => "15",
        EmrLabelTypeEnum.Letter => "16",
        EmrLabelTypeEnum.Administrative => "17",
        EmrLabelTypeEnum.ResumeMedis => "18",
        EmrLabelTypeEnum.Sbar => "19",
        EmrLabelTypeEnum.Mcu => "20",
        EmrLabelTypeEnum.Ecg => "21",
        EmrLabelTypeEnum.MicrobiologyResult => "22",
        _ => throw new ArgumentOutOfRangeException(nameof(labelType), labelType, "Unknown EMR label type.")
    };

    public static EmrLabelTypeEnum FromCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Label type code cannot be null or whitespace.", nameof(code));

        return code.Trim() switch
        {
            "01" => EmrLabelTypeEnum.Soap,
            "02" => EmrLabelTypeEnum.VitalSign,
            "03" => EmrLabelTypeEnum.Prescription,
            "04" => EmrLabelTypeEnum.Medication,
            "05" => EmrLabelTypeEnum.LabOrder,
            "06" => EmrLabelTypeEnum.LabResult,
            "07" => EmrLabelTypeEnum.RadOrder,
            "08" => EmrLabelTypeEnum.RadResult,
            "09" => EmrLabelTypeEnum.MedicalProcedure,
            "10" => EmrLabelTypeEnum.MedProcedurePlan,
            "11" => EmrLabelTypeEnum.PaResult,
            "12" => EmrLabelTypeEnum.AssesmentAwal,
            "13" => EmrLabelTypeEnum.Adime,
            "14" => EmrLabelTypeEnum.OtherDocuments,
            "15" => EmrLabelTypeEnum.NoteDrawing,
            "16" => EmrLabelTypeEnum.Letter,
            "17" => EmrLabelTypeEnum.Administrative,
            "18" => EmrLabelTypeEnum.ResumeMedis,
            "19" => EmrLabelTypeEnum.Sbar,
            "20" => EmrLabelTypeEnum.Mcu,
            "21" => EmrLabelTypeEnum.Ecg,
            "22" => EmrLabelTypeEnum.MicrobiologyResult,
            _ => throw new ArgumentException($"Unknown EMR label type code '{code}'.", nameof(code))
        };
    }
}
