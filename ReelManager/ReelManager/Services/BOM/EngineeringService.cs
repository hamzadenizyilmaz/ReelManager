using System.ComponentModel.DataAnnotations;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.BOM;

public sealed class SaveProjectRequest
{
    [Required] public string Code { get; set; } = string.Empty;
    [Required] public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = "Active";
    public string CurrentRevision { get; set; } = "Rev 1.0";
    public int? PcbLayerCount { get; set; }
    public string? PcbDimensionsMm { get; set; }
    public string? PcbThicknessMm { get; set; }
    public string? PcbSurfaceFinish { get; set; }
    public string? Notes { get; set; }
}

public sealed class CreateBomRequest
{
    [Required] public long ProjectId { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string InitialRevisionCode { get; set; } = "Rev 1.0";
    public List<BomItemInput> Items { get; set; } = new();
}

public sealed class BomItemInput
{
    public long? ComponentId { get; set; }
    [Required] public string ReferenceDesignators { get; set; } = string.Empty;
    public string? RawPartNumber { get; set; }
    public string? RawValue { get; set; }
    public string? RawFootprint { get; set; }
    [Range(1, int.MaxValue)] public int QuantityPerBoard { get; set; } = 1;
    public decimal ScrapPercentage { get; set; }
    public bool IsDnp { get; set; }
    public string? Notes { get; set; }
}

public sealed class EngineeringService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ITransactionManager _txManager;

    public EngineeringService(IDbConnectionFactory dbFactory, ITransactionManager txManager)
    {
        _dbFactory = dbFactory;
        _txManager = txManager;
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListProjectsAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT p.*, (SELECT COUNT(1) FROM Boms b WHERE b.ProjectId = p.Id) AS BomCount,
                     (SELECT COUNT(1) FROM ProductionOrders po WHERE po.ProjectId = p.Id) AS ProductionOrderCount
              FROM Projects p ORDER BY p.UpdatedAt DESC")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<long>> CreateProjectAsync(SaveProjectRequest req, long? userId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Projects (Code, Name, Description, Status, CurrentRevision, PcbLayerCount, PcbDimensionsMm, PcbThicknessMm, PcbSurfaceFinish, Notes, CreatedBy, CreatedAt, UpdatedAt)
              VALUES (@Code, @Name, @Description, @Status, @CurrentRevision, @PcbLayerCount, @PcbDimensionsMm, @PcbThicknessMm, @PcbSurfaceFinish, @Notes, @UserId, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), req.Description, req.Status, req.CurrentRevision, req.PcbLayerCount, req.PcbDimensionsMm, req.PcbThicknessMm, req.PcbSurfaceFinish, req.Notes, UserId = userId, Now = now });
        return Created(id, "Project created.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListBomsAsync(long? projectId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var where = projectId.HasValue ? "WHERE b.ProjectId = @ProjectId" : string.Empty;
        var rows = (await conn.QueryAsync(
            $@"SELECT b.Id, b.ProjectId, p.Code AS ProjectCode, p.Name AS ProjectName, b.Name, b.Description, b.ActiveRevisionId,
                      r.RevisionCode AS ActiveRevisionCode, b.UpdatedAt,
                      (SELECT COUNT(1) FROM BomItems i WHERE i.BomRevisionId = b.ActiveRevisionId) AS LineCount
               FROM Boms b
               INNER JOIN Projects p ON p.Id = b.ProjectId
               LEFT JOIN BomRevisions r ON r.Id = b.ActiveRevisionId
               {where}
               ORDER BY b.UpdatedAt DESC", new { ProjectId = projectId })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<object>> CreateBomAsync(CreateBomRequest req, long? userId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;

        var bomId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO Boms (ProjectId, Name, Description, CreatedBy, CreatedAt, UpdatedAt)
              VALUES (@ProjectId, @Name, @Description, @UserId, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { req.ProjectId, Name = req.Name.Trim(), req.Description, UserId = userId, Now = now }, scope.Transaction);

        var revId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO BomRevisions (BomId, RevisionCode, Status, ChangeNotes, CreatedBy, CreatedAt)
              VALUES (@BomId, @Rev, 'Active', 'Initial revision', @UserId, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { BomId = bomId, Rev = req.InitialRevisionCode.Trim(), UserId = userId, Now = now }, scope.Transaction);

        await scope.Connection.ExecuteAsync("UPDATE Boms SET ActiveRevisionId = @RevId WHERE Id = @BomId", new { RevId = revId, BomId = bomId }, scope.Transaction);

        foreach (var item in req.Items)
        {
            await scope.Connection.ExecuteAsync(
                @"INSERT INTO BomItems (BomRevisionId, ComponentId, ReferenceDesignators, RawPartNumber, RawValue, RawFootprint, QuantityPerBoard, ScrapPercentage, IsDnp, Notes)
                  VALUES (@RevId, @CompId, @RefDes, @RawMpn, @RawVal, @RawFp, @Qty, @Scrap, @Dnp, @Notes)",
                new { RevId = revId, CompId = item.ComponentId, RefDes = item.ReferenceDesignators.Trim(), RawMpn = item.RawPartNumber, RawVal = item.RawValue, RawFp = item.RawFootprint, Qty = item.QuantityPerBoard, Scrap = item.ScrapPercentage, Dnp = item.IsDnp ? 1 : 0, item.Notes },
                scope.Transaction);
        }

        await scope.CommitAsync(ct);
        return Created<object>(new { BomId = bomId, RevisionId = revId }, "BOM created.");
    }

    public async Task<ServiceResult<object>> CalculateBomRequirementsAsync(long bomId, int boardQuantity, CancellationToken ct)
    {
        if (boardQuantity <= 0) return Failure<object>("INVALID_QTY", "Board quantity must be greater than zero.", 422);

        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var bom = await conn.QuerySingleOrDefaultAsync<dynamic>(
            "SELECT Id, Name, ActiveRevisionId FROM Boms WHERE Id = @Id", new { Id = bomId });
        if (bom is null || bom.ActiveRevisionId is null)
            return Failure<object>("NOT_FOUND", "BOM or active revision not found.", 404);

        var items = (await conn.QueryAsync<dynamic>(
            @"SELECT bi.Id, bi.ComponentId, bi.ReferenceDesignators, bi.RawPartNumber, bi.QuantityPerBoard, bi.ScrapPercentage, bi.IsDnp,
                     c.Name AS ComponentName, c.ManufacturerPartNumber AS Mpn, c.Sku, c.UnitCost, c.Currency,
                     COALESCE(s.AvailableQuantity, 0) AS AvailableQuantity, COALESCE(s.ReservedQuantity, 0) AS ReservedQuantity
              FROM BomItems bi
              LEFT JOIN Components c ON c.Id = bi.ComponentId
              LEFT JOIN vw_ComponentStockSummary s ON s.ComponentId = bi.ComponentId
              WHERE bi.BomRevisionId = @RevId", new { RevId = (long)bom.ActiveRevisionId })).ToList();

        decimal totalCost = 0;
        var lines = new List<object>();

        foreach (var item in items)
        {
            bool dnp = Convert.ToInt32(item.IsDnp) == 1;
            int qtyPerBoard = Convert.ToInt32(item.QuantityPerBoard);
            decimal scrapPct = Convert.ToDecimal(item.ScrapPercentage);
            int required = dnp ? 0 : (int)Math.Ceiling(qtyPerBoard * boardQuantity * (1m + (scrapPct / 100m)));
            long available = Convert.ToInt64(item.AvailableQuantity);
            long missing = Math.Max(0, required - available);
            decimal unitCost = item.UnitCost is null ? 0m : Convert.ToDecimal(item.UnitCost);
            decimal lineCost = required * unitCost;
            totalCost += lineCost;

            lines.Add(new
            {
                Id = (long)item.Id,
                ComponentId = (long?)item.ComponentId,
                ReferenceDesignators = (string)item.ReferenceDesignators,
                ComponentName = (string?)item.ComponentName ?? (string?)item.RawPartNumber ?? "Unmatched",
                Mpn = (string?)item.Mpn ?? (string?)item.RawPartNumber,
                IsDnp = dnp,
                QuantityPerBoard = qtyPerBoard,
                ScrapPercentage = scrapPct,
                RequiredQuantity = required,
                AvailableQuantity = available,
                MissingQuantity = missing,
                Status = dnp ? "DNP" : item.ComponentId is null ? "Unmatched" : missing == 0 ? "Available" : available > 0 ? "Partial" : "Missing",
                UnitCost = unitCost,
                EstimatedLineCost = lineCost
            });
        }

        return Success<object>(new
        {
            BomId = bomId,
            BomName = (string)bom.Name,
            RevisionId = (long)bom.ActiveRevisionId,
            BoardQuantity = boardQuantity,
            EstimatedTotalCost = totalCost,
            CanBuild = lines.All(l => ((dynamic)l).Status is "Available" or "DNP"),
            Lines = lines
        });
    }
}
