using GktNaturals.Api.BAL.Common;

namespace GktNaturals.Api.Controllers.Admin;

[ApiController]
[Route("api/admin")]
[Authorize]
public class AdminContentController(AdminOfferBal offers) : ControllerBase
{
    [HttpGet("banners")]
    [HasPermission("offers.view")]
    public async Task<ActionResult<BannerDto[]>> Banners(CancellationToken ct) =>
        Ok(await offers.BannersAsync(ct));

    [HttpPost("banners")]
    [HasPermission("offers.manage")]
    public async Task<ActionResult> CreateBanner(BannerRequest request, CancellationToken ct) =>
        Ok(new { id = await offers.CreateBannerAsync(request, ct) });

    [HttpPut("banners/{id:int}")]
    [HasPermission("offers.manage")]
    public async Task<IActionResult> UpdateBanner(int id, BannerRequest request, CancellationToken ct)
    {
        await offers.UpdateBannerAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("banners/{id:int}")]
    [HasPermission("offers.manage")]
    public async Task<IActionResult> DeleteBanner(int id, CancellationToken ct)
    {
        await offers.DeleteBannerAsync(id, ct);
        return NoContent();
    }

    [HttpGet("pages")]
    [HasPermission("offers.view")]
    public async Task<ActionResult> Pages(CancellationToken ct) =>
        Ok(await offers.PagesAsync(ct));

    [HttpGet("pages/{id:int}")]
    [HasPermission("offers.view")]
    public async Task<ActionResult> Page(int id, CancellationToken ct) =>
        Ok(await offers.PageAsync(id, ct));

    [HttpPost("pages")]
    [HasPermission("offers.manage")]
    public async Task<ActionResult> CreatePage(StaticPageRequest request, CancellationToken ct) =>
        Ok(new { id = await offers.CreatePageAsync(request, ct) });

    [HttpPut("pages/{id:int}")]
    [HasPermission("offers.manage")]
    public async Task<IActionResult> UpdatePage(int id, StaticPageRequest request, CancellationToken ct)
    {
        await offers.UpdatePageAsync(id, request, ct);
        return NoContent();
    }

    [HttpDelete("pages/{id:int}")]
    [HasPermission("offers.manage")]
    public async Task<IActionResult> DeletePage(int id, CancellationToken ct)
    {
        await offers.DeletePageAsync(id, ct);
        return NoContent();
    }

    [HttpGet("reviews")]
    [HasPermission("offers.view")]
    public async Task<ActionResult> Reviews([FromQuery] string? status, CancellationToken ct) =>
        Ok(await offers.ReviewsAsync(status, ct));

    [HttpPost("reviews/{id:int}/moderate")]
    [HasPermission("offers.manage")]
    public async Task<IActionResult> ModerateReview(
        int id, ReviewModerationRequest request, CancellationToken ct)
    {
        await offers.ModerateReviewAsync(id, request.Status, User.UserId(), ct);
        return NoContent();
    }

    [HttpGet("enquiries")]
    [HasPermission("offers.view")]
    public async Task<ActionResult> Enquiries([FromQuery] string? status, CancellationToken ct) =>
        Ok(await offers.EnquiriesAsync(status, ct));

    [HttpPut("enquiries/{id:int}")]
    [HasPermission("offers.view")]
    public async Task<IActionResult> UpdateEnquiry(
        int id, [FromBody] EnquiryStatusRequest request, CancellationToken ct)
    {
        await offers.UpdateEnquiryAsync(id, request.Status, ct);
        return NoContent();
    }
}

public record EnquiryStatusRequest(string Status);
