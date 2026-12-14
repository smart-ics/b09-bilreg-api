using Bilreg.Application.LabContext.LabResultFeature.UseCases;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace Bilreg.Infrastructure.LabContext.LabResultFeature;

public interface ILabPdfImageFetcher
{
    byte[]? Fetch(string? url);
}

public sealed class HttpLabPdfImageFetcher : ILabPdfImageFetcher
{
    private const int MaxImageBytes = 5 * 1024 * 1024;
    private static readonly TimeSpan FetchTimeout = TimeSpan.FromSeconds(5);

    private static readonly HttpClient SharedClient = new()
    {
        Timeout = FetchTimeout
    };

    public byte[]? Fetch(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            return null;

        if (!uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            using var cts = new CancellationTokenSource(FetchTimeout);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = SharedClient.Send(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (!response.IsSuccessStatusCode)
                return null;

            if (response.Content.Headers.ContentLength is > MaxImageBytes)
                return null;

            using var stream = response.Content.ReadAsStream(cts.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            int read;
            var total = 0;
            while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
            {
                total += read;
                if (total > MaxImageBytes)
                    return null;
                buffer.Write(chunk, 0, read);
            }

            return buffer.Length > 0 ? buffer.ToArray() : null;
        }
        catch
        {
            return null;
        }
    }
}

public sealed class LoadedPdfImage : IDisposable
{
    private readonly MemoryStream _stream;

    public XImage Image { get; }

    public LoadedPdfImage(XImage image, MemoryStream stream)
    {
        Image = image;
        _stream = stream;
    }

    public void Dispose()
    {
        Image.Dispose();
        _stream.Dispose();
    }
}

internal static class LabResultPdfBrandingHelper
{
    public const double MaxHeaderHeight = 200.0;
    public const double MaxFooterHeight = 120.0;

    public static LoadedPdfImage? TryLoadImage(string? url, ILabPdfImageFetcher fetcher)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        byte[]? bytes;
        try
        {
            bytes = fetcher.Fetch(url);
        }
        catch
        {
            return null;
        }

        if (bytes is null || bytes.Length == 0)
            return null;

        var stream = new MemoryStream(bytes);
        try
        {
            var image = XImage.FromStream(stream);
            if (image.PointWidth <= 0 || image.PointHeight <= 0)
            {
                image.Dispose();
                stream.Dispose();
                return null;
            }

            return new LoadedPdfImage(image, stream);
        }
        catch
        {
            stream.Dispose();
            return null;
        }
    }

    public static void DrawHeader(
        XGraphics gfx,
        PdfPage page,
        LabResultPdfView view,
        LoadedPdfImage? headerImage,
        XFont fontHospital,
        XFont fontSmall,
        double margin,
        double lineHeight,
        ref double y)
    {
        var maxWidth = page.Width.Point - margin * 2;

        if (headerImage is not null)
        {
            var (drawWidth, drawHeight) = CalculateProportionalSize(
                headerImage.Image.PointWidth,
                headerImage.Image.PointHeight,
                maxWidth,
                MaxHeaderHeight);

            if (drawWidth > 0 && drawHeight > 0)
            {
                gfx.DrawImage(headerImage.Image, margin, y, drawWidth, drawHeight);
                y += drawHeight + lineHeight * 0.9;
                return;
            }
        }

        // Fallback to existing text kop header
        gfx.DrawString(view.HospitalName, fontHospital, XBrushes.Black, new XPoint(margin, y));
        y += lineHeight * 1.1;

        var addressText = string.Join(", ", new[] { view.HospitalAddress, view.HospitalCity }.Where(s => !string.IsNullOrWhiteSpace(s)));
        if (!string.IsNullOrWhiteSpace(addressText))
        {
            gfx.DrawString(addressText, fontSmall, new XSolidBrush(XColor.FromArgb(71, 85, 105)), new XPoint(margin, y));
            y += lineHeight * 0.9;
        }

        var contactParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(view.HospitalPhone)) contactParts.Add($"Telp: {view.HospitalPhone}");
        if (!string.IsNullOrWhiteSpace(view.HospitalEmail)) contactParts.Add($"Email: {view.HospitalEmail}");
        var contactText = string.Join(" | ", contactParts);
        if (!string.IsNullOrWhiteSpace(contactText))
        {
            gfx.DrawString(contactText, fontSmall, new XSolidBrush(XColor.FromArgb(71, 85, 105)), new XPoint(margin, y));
            y += lineHeight * 0.9;
        }

        if (!string.IsNullOrWhiteSpace(addressText) || !string.IsNullOrWhiteSpace(contactText))
        {
            y += 2;
            gfx.DrawLine(new XPen(XColor.FromArgb(203, 213, 225), 0.75), margin, y, margin + maxWidth, y);
            y += lineHeight * 0.9;
        }
        else
        {
            y += lineHeight * 0.5;
        }
    }

    public static double GetFooterImageHeight(PdfPage page, LoadedPdfImage? footerImage, double margin)
    {
        if (footerImage is null)
            return 0;

        var maxWidth = page.Width.Point - margin * 2;
        var (_, drawHeight) = CalculateProportionalSize(
            footerImage.Image.PointWidth,
            footerImage.Image.PointHeight,
            maxWidth,
            MaxFooterHeight);
        return drawHeight;
    }

    public static void DrawFooterImage(
        XGraphics gfx,
        PdfPage page,
        LoadedPdfImage? footerImage,
        double margin,
        double lineHeight,
        ref double y)
    {
        if (footerImage is null)
            return;

        var maxWidth = page.Width.Point - margin * 2;
        var (drawWidth, drawHeight) = CalculateProportionalSize(
            footerImage.Image.PointWidth,
            footerImage.Image.PointHeight,
            maxWidth,
            MaxFooterHeight);

        if (drawWidth <= 0 || drawHeight <= 0)
            return;

        gfx.DrawImage(footerImage.Image, margin, y, drawWidth, drawHeight);
        y += drawHeight + lineHeight * 0.5;
    }

    public static void DrawBottomFooter(
        PdfDocument document,
        ref PdfPage page,
        ref XGraphics gfx,
        string generatedText,
        LoadedPdfImage? footerImage,
        XFont fontSmall,
        double margin,
        double lineHeight,
        double currentY,
        Func<(PdfPage Page, XGraphics Gfx)> createPage)
    {
        var footerHeight = GetFooterImageHeight(page, footerImage, margin);
        var reservedHeight = footerHeight > 0
            ? footerHeight + lineHeight * 1.6
            : lineHeight * 1.2;

        if (currentY + lineHeight * 0.5 + reservedHeight > page.Height.Point - margin)
        {
            (page, gfx) = createPage();
            footerHeight = GetFooterImageHeight(page, footerImage, margin);
        }

        var bottomEdge = page.Height.Point - margin;
        if (footerImage is not null && footerHeight > 0)
        {
            var textY = bottomEdge - footerHeight - lineHeight * 0.5;
            gfx.DrawString(generatedText, fontSmall, XBrushes.Gray, new XPoint(margin, textY));

            var imageY = bottomEdge - footerHeight;
            DrawFooterImage(gfx, page, footerImage, margin, lineHeight, ref imageY);
        }
        else
        {
            var textY = bottomEdge - lineHeight * 0.2;
            gfx.DrawString(generatedText, fontSmall, XBrushes.Gray, new XPoint(margin, textY));
        }
    }

    internal static (double Width, double Height) CalculateProportionalSize(
        double sourceWidth,
        double sourceHeight,
        double maxWidth,
        double maxHeight)
    {
        if (sourceWidth <= 0 || sourceHeight <= 0 || maxWidth <= 0 || maxHeight <= 0)
            return (0, 0);

        var scale = Math.Min(maxWidth / sourceWidth, maxHeight / sourceHeight);
        return (sourceWidth * scale, sourceHeight * scale);
    }

    public static (string RoleLabel, string SignerName) ResolveSignerInfo(
        LabResultPdfView view,
        string doctorRoleLabel,
        string doctorPlaceholder,
        string lisPrefixLabel)
    {
        if (string.Equals(view.SigneeType, "petugas-entry", StringComparison.OrdinalIgnoreCase))
        {
            var signerName = !string.IsNullOrWhiteSpace(view.RecordedUserId)
                ? FormatUserId(view.RecordedUserId, lisPrefixLabel)
                : !string.IsNullOrWhiteSpace(view.VerifiedUserId)
                    ? FormatUserId(view.VerifiedUserId, lisPrefixLabel)
                    : "(Petugas Laboratorium)";

            return ("Petugas Laboratorium:", signerName);
        }

        var doctorName = !string.IsNullOrWhiteSpace(view.VerifiedUserId)
            ? FormatUserId(view.VerifiedUserId, lisPrefixLabel)
            : !string.IsNullOrWhiteSpace(view.DefaultDokterLabName)
                ? view.DefaultDokterLabName.Trim()
                : doctorPlaceholder;

        return (doctorRoleLabel, doctorName);
    }

    private static string FormatUserId(string userId, string lisPrefixLabel)
    {
        var trimmed = userId.Trim();
        return trimmed.StartsWith("lis:", StringComparison.OrdinalIgnoreCase)
            ? $"{lisPrefixLabel}: {trimmed[4..].Trim()}"
            : trimmed;
    }
}
