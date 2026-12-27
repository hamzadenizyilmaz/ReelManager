using ReelManager.DTOs;
using ReelManager.Infrastructure.Authorization;
using ReelManager.Services.Reels;

namespace ReelManager.Controllers.API;

[Route("api/reels")]
public sealed class ReelsController : BaseApiController
{
    private readonly ReelService _reels;
    public ReelsController(ReelService reels) => _reels = reels;

    [HttpGet]
    [RequirePermission(Permissions.ReelsView)]
    public async Task<IActionResult> List([FromQuery] ReelFilterRequest filter, CancellationToken ct) =>
        FromResult(await _reels.ListAsync(filter, ct));

    [HttpGet("{id:long}")]
    [RequirePermission(Permissions.ReelsView)]
    public async Task<IActionResult> GetById(long id, CancellationToken ct) =>
        FromResult(await _reels.GetByIdAsync(id, ct));

    [HttpPost]
    [RequirePermission(Permissions.ReelsManage)]
    public async Task<IActionResult> Create([FromBody] CreateReelRequest request, CancellationToken ct) =>
        FromResult(await _reels.CreateAsync(request, CurrentUserId, ct));

    [HttpPost("{id:long}/split")]
    [RequirePermission(Permissions.ReelsSplit)]
    public async Task<IActionResult> Split(long id, [FromBody] SplitReelRequest request, CancellationToken ct) =>
        FromResult(await _reels.SplitAsync(id, request, CurrentUserId, ct));

    [HttpPost("{id:long}/transfer")]
    [RequirePermission(Permissions.ReelsManage)]
    public async Task<IActionResult> Transfer(long id, [FromBody] TransferReelRequest request, CancellationToken ct) =>
        FromResult(await _reels.TransferAsync(id, request, CurrentUserId, ct));

    [HttpPost("{id:long}/status")]
    [RequirePermission(Permissions.ReelsManage)]
    public async Task<IActionResult> ChangeStatus(long id, [FromQuery] string status, [FromQuery] string? notes, CancellationToken ct) =>
        FromResult(await _reels.ChangeStatusAsync(id, status, notes, CurrentUserId, ct));

    [HttpPost("{id:long}/exposure")]
    [RequirePermission(Permissions.ReelsManage)]
    public async Task<IActionResult> Exposure(long id, [FromBody] ReelExposureRequest request, CancellationToken ct) =>
        FromResult(await _reels.RecordExposureAsync(id, request, CurrentUserId, ct));

    [HttpGet("{id:long}/genealogy")]
    [RequirePermission(Permissions.ReelsView)]
    public async Task<IActionResult> Genealogy(long id, CancellationToken ct) =>
        FromResult(await _reels.GetGenealogyAsync(id, ct));

    [HttpGet("{id:long}/history")]
    [RequirePermission(Permissions.ReelsView)]
    public async Task<IActionResult> History(long id, CancellationToken ct) =>
        FromResult(await _reels.GetHistoryAsync(id, ct));
}
