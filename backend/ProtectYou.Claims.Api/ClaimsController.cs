using Microsoft.AspNetCore.Mvc;
using ProtectYou.Claims.Application;
using ProtectYou.Claims.Domain;

namespace ProtectYou.Claims.Api;

[ApiController]
[Route("api/claims")]
public sealed class ClaimsController(ClaimsService service) : ControllerBase
{
    [HttpGet]
    public Task<PageResult<ClaimRow>> List([FromQuery] ClaimQuery query, CancellationToken cancellation) =>
        service.ListAsync(query, cancellation);

    [HttpGet("{id:guid}")]
    public Task<ClaimDetails> Details(Guid id, CancellationToken cancellation) =>
        service.DetailsAsync(id, cancellation);

    [HttpPost]
    public async Task<ActionResult<ClaimDetails>> Create(CreateClaim request, CancellationToken cancellation)
    {
        var claim = await service.SubmitAsync(request, cancellation);
        return CreatedAtAction(nameof(Details), new { id = claim.Claim.Id }, claim);
    }

    [HttpPatch("{id:guid}/status")]
    public Task<ClaimDetails> Status(Guid id, StatusChange request, CancellationToken cancellation) =>
        service.UpdateAsync(id, request, cancellation);

    [HttpPost("{id:guid}/payments")]
    public Task<ClaimDetails> Pay(Guid id, Payment request, CancellationToken cancellation) =>
        service.PayAsync(id, request, cancellation);

    [HttpGet("{id:guid}/history")]
    public Task<IReadOnlyList<HistoryItem>> History(Guid id, CancellationToken cancellation) =>
        service.HistoryAsync(id, cancellation);

    [HttpGet("{id:guid}/documents")]
    public Task<IReadOnlyList<DocumentItem>> Documents(Guid id, CancellationToken cancellation) =>
        service.DocumentsAsync(id, cancellation);

    [HttpPost("{id:guid}/documents")]
    [RequestSizeLimit(MaxDocumentBytes + 64 * 1024)]
    public async Task<ActionResult<DocumentItem>> Attach(Guid id, IFormFile file, CancellationToken cancellation)
    {
        if (file.Length is <= 0 or > MaxDocumentBytes)
            throw new ClaimRuleException("Select a non-empty document up to 5 MB.");
        using var stream = new MemoryStream((int)file.Length);
        await file.CopyToAsync(stream, cancellation);
        var bytes = stream.ToArray();
        var contentType = DetectContentType(bytes);
        var basename = Path.GetFileName(file.FileName.Replace('\\', '/'));
        var name = new string(basename.Where(character => !char.IsControl(character)).Take(160).ToArray()).Trim();
        var document = await service.UploadAsync(id, string.IsNullOrEmpty(name) || name is "." or ".." ? "document" : name,
            contentType, bytes, cancellation);
        return CreatedAtAction(nameof(Download), new { id, documentId = document.Id }, document);
    }

    [HttpGet("{id:guid}/documents/{documentId:long}")]
    public async Task<IActionResult> Download(Guid id, long documentId, CancellationToken cancellation)
    {
        var document = await service.DownloadAsync(id, documentId, cancellation);
        return File(document.Contents, document.ContentType, document.Name);
    }

    [HttpGet("{id:guid}/messages")]
    public Task<IReadOnlyList<MessageItem>> Messages(Guid id, CancellationToken cancellation) =>
        service.MessagesAsync(id, cancellation);

    [HttpPost("{id:guid}/messages")]
    public async Task<ActionResult<MessageItem>> Queue(Guid id, MessageDraft request, CancellationToken cancellation) =>
        StatusCode(201, await service.QueueAsync(id, request, cancellation));

    private const int MaxDocumentBytes = 5 * 1024 * 1024;

    private static string DetectContentType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith("%PDF-"u8)) return "application/pdf";
        ReadOnlySpan<byte> png = [137, 80, 78, 71, 13, 10, 26, 10];
        if (bytes.StartsWith(png)) return "image/png";
        ReadOnlySpan<byte> jpeg = [255, 216, 255];
        if (bytes.StartsWith(jpeg)) return "image/jpeg";
        throw new ClaimRuleException("Use a PDF, PNG, or JPEG document.");
    }
}

[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(ClaimsService service) : ControllerBase
{
    [HttpGet("summary")]
    public Task<DashboardSummary> Summary([FromQuery] string? market, CancellationToken cancellation) =>
        service.SummaryAsync(market, cancellation);

    [HttpGet("/api/markets")]
    public IReadOnlyList<Market> Markets() => Market.All;

    [HttpGet("/api/policies")]
    public Task<IReadOnlyList<PolicyOption>> Policies(CancellationToken cancellation) =>
        service.PoliciesAsync(cancellation);
}
