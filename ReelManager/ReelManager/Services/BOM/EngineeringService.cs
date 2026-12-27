using System.ComponentModel.DataAnnotations;
using System.Globalization;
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

public sealed class CreateRevisionRequest
{
    [Required, MaxLength(191)] public string RevisionCode { get; set; } = string.Empty;
    public string? ChangeNotes { get; set; }
    public List<BomItemInput> Items { get; set; } = new();
}

public sealed class BomLine
{
    public long Id { get; set; }
    public long? ComponentId { get; set; }
    public string? Sku { get; set; }
    public string? PartNumber { get; set; }
    public string? Name { get; set; }
    public string ReferenceDesignators { get; set; } = string.Empty;
    public int QuantityPerBoard { get; set; }
    public decimal ScrapPercentage { get; set; }
    public bool IsDnp { get; set; }
    public string? Notes { get; set; }
}

public sealed class BomItemInput
{
    public long? ComponentId { get; set; }
    [Required] public string ReferenceDesignators { get; set; } = string.Empty;
    public string? RawPartNumber { get; set; }
    public string? RawValue { get; set; }
    public string? RawFootprint { get; set; }
    [Range(1, int.MaxValue)] public int QuantityPerBoard { get; set; } = 1;
    [Range(0, 100)] public decimal ScrapPercentage { get; set; }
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

    public async Task<ServiceResult<object>> ImportBomAsync(IFormFile file, long projectId, string name, long? userId, CancellationToken ct)
    {
        var rows = SpreadsheetReader.Read(file, ["SKU","ReferenceDesignators","QuantityPerBoard","ScrapPercentage","IsDnp"]);
        if (rows is null) return Failure<object>("IMPORT_FORMAT", "Invalid BOM file.", 400);
        var request = new CreateBomRequest { ProjectId = projectId, Name = name };
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < rows.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var fields = rows[i].Select(f => f.Trim()).ToArray();
            var invalid = Failure<object>("IMPORT_ROW", "Invalid BOM row.", 422, [(i + 1).ToString(CultureInfo.InvariantCulture)]);
            if (fields.Length != 5 || fields[0].Length is 0 or > 191 ||
                !CheckReferences(fields[1], seen) ||
                !int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var quantity) || quantity < 1 ||
                !decimal.TryParse(fields[3], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var scrap) ||
                scrap is < 0 or > 100 || decimal.Round(scrap,4) != scrap ||
                !bool.TryParse(fields[4], out var dnp)) return invalid;
            var id = await scope.Connection.ExecuteScalarAsync<long?>(
                "SELECT Id FROM Components WITH (HOLDLOCK) WHERE Sku=@sku AND Status <> 'Archived'",
                new { sku=fields[0] }, scope.Transaction);
            if (!id.HasValue) return invalid;
            request.Items.Add(new BomItemInput
            {
                ComponentId=id, ReferenceDesignators=fields[1], QuantityPerBoard=quantity, ScrapPercentage=scrap, IsDnp=dnp
            });
        }
        return await InsertBomAsync(scope, request, userId, ct);
    }

    private static bool CheckReferences(string? value, HashSet<string> seen)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var tokens = value.Split([',',';',' ','\n','\r','\t'], StringSplitOptions.RemoveEmptyEntries);
        return tokens.Length != 0 && tokens.All(seen.Add);
    }

    public async Task<ServiceResult<object>> CreateBomAsync(CreateBomRequest req, long? userId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        return await InsertBomAsync(scope, req, userId, ct);
    }

    private static async Task<ServiceResult?> CheckLinesAsync(IDbTransactionScope scope, string revision, List<BomItemInput> items)
    {
        if (items.Count == 0) return Failure("EMPTY_ITEMS", "Add BOM lines.", 422);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(revision) || revision.Length > 191 || items.Any(line => line is null || line.QuantityPerBoard < 1 ||
                line.ScrapPercentage is < 0 or > 100 || !CheckReferences(line.ReferenceDesignators, seen) || decimal.Round(line.ScrapPercentage, 4) != line.ScrapPercentage))
            return Failure("VALIDATION_ERROR", "Check revision, precision and duplicate references.", 422);
        var ids = items.Where(item => item.ComponentId.HasValue).Select(item => item.ComponentId.GetValueOrDefault()).Distinct().ToArray();
        foreach (var batch in ids.Chunk(500))
        {
            if (await scope.Connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM Components WITH (HOLDLOCK) WHERE Id IN @batch AND Status <> 'Archived'",
                new {batch}, scope.Transaction) != batch.Length)
                return Failure("NOT_FOUND", "Unknown or archived component.", 404);
        }
        return null;
    }

    private static async Task<long> InsertRevisionAsync(IDbTransactionScope scope, long bomId, string code, string notes, List<BomItemInput> items, long? userId)
    {
        var revId = await scope.Connection.ExecuteScalarAsync<long>(
            @"UPDATE BomRevisions SET Status = N'Superseded' WHERE BomId = @bomId AND Status = N'Active';
              INSERT INTO BomRevisions (BomId, RevisionCode, Status, ChangeNotes, CreatedBy, CreatedAt) OUTPUT INSERTED.Id
              VALUES (@bomId, @code, N'Active', @notes, @userId, SYSUTCDATETIME())",
            new { bomId, code = code.Trim(), notes, userId }, scope.Transaction);
        await scope.Connection.ExecuteAsync(
            @"INSERT INTO BomItems (BomRevisionId, ComponentId, ReferenceDesignators, RawPartNumber, RawValue, RawFootprint, QuantityPerBoard, ScrapPercentage, IsDnp, Notes)
              VALUES (@revId, @ComponentId, @ReferenceDesignators, @RawPartNumber, @RawValue, @RawFootprint, @QuantityPerBoard, @ScrapPercentage, @IsDnp, @Notes)",
            items.Select(i => new { revId, i.ComponentId, ReferenceDesignators = i.ReferenceDesignators.Trim(), i.RawPartNumber, i.RawValue, i.RawFootprint, i.QuantityPerBoard, i.ScrapPercentage, i.IsDnp, i.Notes }),
            scope.Transaction);
        await scope.Connection.ExecuteAsync("UPDATE Boms SET ActiveRevisionId = @revId, UpdatedAt = SYSUTCDATETIME() WHERE Id = @bomId", new { revId, bomId }, scope.Transaction);
        return revId;
    }

    private static async Task<ServiceResult<object>> InsertBomAsync(IDbTransactionScope scope, CreateBomRequest req, long? userId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length > 191) return Failure<object>("VALIDATION_ERROR", "Check BOM name.", 422);
        if (await CheckLinesAsync(scope, req.InitialRevisionCode, req.Items) is { } problem)
            return Failure<object>(problem.Code!, problem.Message!, problem.StatusCode);
        if (await scope.Connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Projects WITH (HOLDLOCK) WHERE Id=@ProjectId", new {req.ProjectId}, scope.Transaction) != 1)
            return Failure<object>("NOT_FOUND", "Unknown project.", 404);
        var bomId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO Boms (ProjectId, Name, Description, CreatedBy, CreatedAt, UpdatedAt) OUTPUT INSERTED.Id
              VALUES (@ProjectId, @Name, @Description, @userId, SYSUTCDATETIME(), SYSUTCDATETIME())",
            new { req.ProjectId, Name = req.Name.Trim(), req.Description, userId }, scope.Transaction);
        var revId = await InsertRevisionAsync(scope, bomId, req.InitialRevisionCode, "Initial revision", req.Items, userId);
        await scope.CommitAsync(ct);
        return Created<object>(new { BomId = bomId, RevisionId = revId }, "BOM created.");
    }

    /// <summary>Adds a revision and makes it active. Existing production orders keep the revision they were created with.</summary>
    public async Task<ServiceResult<object>> CreateRevisionAsync(long bomId, CreateRevisionRequest req, long? userId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (await scope.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Boms WITH (UPDLOCK, HOLDLOCK) WHERE Id = @bomId", new { bomId }, scope.Transaction) == 0)
            return Failure<object>("NOT_FOUND", "BOM not found.", 404);
        if (await CheckLinesAsync(scope, req.RevisionCode, req.Items) is { } problem)
            return Failure<object>(problem.Code!, problem.Message!, problem.StatusCode);
        if (await scope.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM BomRevisions WHERE BomId = @bomId AND RevisionCode = @code",
            new { bomId, code = req.RevisionCode.Trim() }, scope.Transaction) > 0)
            return Failure<object>("REVISION_EXISTS", "Revision code already used.", 409);
        var revId = await InsertRevisionAsync(scope, bomId, req.RevisionCode, req.ChangeNotes ?? string.Empty, req.Items, userId);
        await scope.CommitAsync(ct);
        return Created<object>(new { BomId = bomId, RevisionId = revId }, "Revision created.");
    }

    public async Task<ServiceResult> ActivateRevisionAsync(long bomId, long revisionId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (await scope.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM BomRevisions WITH (UPDLOCK, HOLDLOCK) WHERE Id = @revisionId AND BomId = @bomId",
            new { bomId, revisionId }, scope.Transaction) == 0) return Failure("NOT_FOUND", "Revision not found.", 404);
        await scope.Connection.ExecuteAsync(
            @"UPDATE BomRevisions SET Status = CASE WHEN Id = @revisionId THEN N'Active' ELSE N'Superseded' END WHERE BomId = @bomId;
              UPDATE Boms SET ActiveRevisionId = @revisionId, UpdatedAt = SYSUTCDATETIME() WHERE Id = @bomId;", new { bomId, revisionId }, scope.Transaction);
        await scope.CommitAsync(ct);
        return Success("Revision activated.");
    }

    public async Task<ServiceResult<object>> GetBomAsync(long bomId, long? revisionId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var bom = await conn.QuerySingleOrDefaultAsync(new CommandDefinition(
            @"SELECT b.Id, b.Name, b.Description, b.ProjectId, p.Code AS ProjectCode, b.ActiveRevisionId, r.Id AS RevisionId, r.RevisionCode
              FROM Boms b JOIN Projects p ON p.Id = b.ProjectId LEFT JOIN BomRevisions r ON r.BomId = b.Id AND r.Id = COALESCE(@revisionId, b.ActiveRevisionId)
              WHERE b.Id = @bomId", new { bomId, revisionId }, cancellationToken: ct));
        if (bom is null || bom.RevisionId is null) return Failure<object>("NOT_FOUND", "BOM or revision not found.", 404);
        var revisions = await conn.QueryAsync(
            @"SELECT r.Id, r.RevisionCode, r.Status, r.ChangeNotes, r.CreatedAt, u.Username AS CreatedByUsername,
                     (SELECT COUNT(*) FROM BomItems i WHERE i.BomRevisionId = r.Id) AS LineCount,
                     (SELECT COUNT(*) FROM ProductionOrders o WHERE o.BomRevisionId = r.Id) AS OrderCount
              FROM BomRevisions r LEFT JOIN Users u ON u.Id = r.CreatedBy WHERE r.BomId = @bomId ORDER BY r.Id DESC", new { bomId });
        return Success<object>(new { Bom = bom, Revisions = revisions.ToList(), Items = await LinesAsync(conn, (long)bom.RevisionId) });
    }

    private static async Task<List<BomLine>> LinesAsync(IDbConnection conn, long revisionId) => (await conn.QueryAsync<BomLine>(
        @"SELECT i.Id, i.ComponentId, c.Sku, COALESCE(c.ManufacturerPartNumber, i.RawPartNumber) AS PartNumber, c.Name, i.ReferenceDesignators,
                 i.QuantityPerBoard, i.ScrapPercentage, i.IsDnp, i.Notes
          FROM BomItems i LEFT JOIN Components c ON c.Id = i.ComponentId WHERE i.BomRevisionId = @revisionId ORDER BY i.Id", new { revisionId })).ToList();

    /// <summary>Differences by component. Each side sums the lines that use the same part.</summary>
    public async Task<ServiceResult<object>> CompareRevisionsAsync(long bomId, long from, long to, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        if (await conn.ExecuteScalarAsync<int>("SELECT COUNT(DISTINCT Id) FROM BomRevisions WHERE BomId = @bomId AND Id IN (@from, @to)", new { bomId, from, to }) != (from == to ? 1 : 2))
            return Failure<object>("NOT_FOUND", "Revision not found.", 404);
        static Dictionary<string, (string Part, int Quantity, string References)> Sum(List<BomLine> lines) => lines
            .GroupBy(l => (l.ComponentId?.ToString() ?? "raw:" + l.PartNumber) + (l.IsDnp ? ":dnp" : ""))
            .ToDictionary(g => g.Key, g => ((g.First().PartNumber ?? "?") + (g.First().IsDnp ? " (DNP)" : ""), g.Sum(l => l.QuantityPerBoard),
                string.Join(", ", g.SelectMany(l => l.ReferenceDesignators.Split([',', ';', ' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)).Order(StringComparer.OrdinalIgnoreCase))));
        var (old, @new) = (Sum(await LinesAsync(conn, from)), Sum(await LinesAsync(conn, to)));
        var changes = old.Keys.Union(@new.Keys).Select(key =>
        {
            var (hadIt, has) = (old.TryGetValue(key, out var before), @new.TryGetValue(key, out var after));
            return new
            {
                PartNumber = has ? after.Part : before.Part,
                Change = !hadIt ? "Added" : !has ? "Removed" : before.Quantity != after.Quantity || before.References != after.References ? "Changed" : "Same",
                FromQuantity = before.Quantity, ToQuantity = after.Quantity, FromReferences = before.References, ToReferences = after.References
            };
        }).Where(c => c.Change != "Same").OrderBy(c => c.PartNumber, StringComparer.OrdinalIgnoreCase).ToList();
        return Success<object>(new { From = from, To = to, Changes = changes });
    }

    /// <summary>CSV in the import format, so an exported BOM can be edited and imported again.</summary>
    public async Task<ServiceResult<(byte[] Bytes, string FileName)>> ExportBomAsync(long bomId, long? revisionId, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var revision = await conn.QuerySingleOrDefaultAsync<(long Id, string Code)>(
            "SELECT r.Id, r.RevisionCode FROM Boms b JOIN BomRevisions r ON r.BomId = b.Id AND r.Id = COALESCE(@revisionId, b.ActiveRevisionId) WHERE b.Id = @bomId", new { bomId, revisionId });
        if (revision.Id == 0) return Failure<(byte[], string)>("NOT_FOUND", "BOM or revision not found.", 404);
        var rows = (await LinesAsync(conn, revision.Id)).Select(l => new string?[]
        { l.Sku ?? l.PartNumber, l.ReferenceDesignators, l.QuantityPerBoard.ToString(CultureInfo.InvariantCulture), l.ScrapPercentage.ToString("0.####", CultureInfo.InvariantCulture), l.IsDnp ? "true" : "false" });
        return Success((Csv.Write(["SKU", "ReferenceDesignators", "QuantityPerBoard", "ScrapPercentage", "IsDnp"], rows), $"bom-{bomId}-{revision.Id}.csv"));
    }

    public async Task<ServiceResult> UpdateProjectAsync(long id, SaveProjectRequest req, CancellationToken ct)
    {
        if (req.Status is not ("Active" or "OnHold" or "Completed" or "Archived")) return Failure("VALIDATION_ERROR", "Unknown project status.", 422);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var changed = await conn.ExecuteAsync(
            @"UPDATE Projects SET Code = @Code, Name = @Name, Description = @Description, Status = @Status, CurrentRevision = @CurrentRevision, PcbLayerCount = @PcbLayerCount,
                  PcbDimensionsMm = @PcbDimensionsMm, PcbThicknessMm = @PcbThicknessMm, PcbSurfaceFinish = @PcbSurfaceFinish, Notes = @Notes, UpdatedAt = SYSUTCDATETIME() WHERE Id = @id",
            new { id, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), req.Description, req.Status, req.CurrentRevision, req.PcbLayerCount, req.PcbDimensionsMm, req.PcbThicknessMm, req.PcbSurfaceFinish, req.Notes });
        return changed == 1 ? Success("Project updated.") : Failure("NOT_FOUND", "Project not found.", 404);
    }

    public static int? RequiredQuantity(int units, int boards, decimal scrap)
    {
        if (units < 1 || boards < 1 || scrap is < 0 or > 100) return null;
        var amount = decimal.Ceiling((decimal)units * boards * (1 + scrap / 100));
        return amount <= int.MaxValue ? (int)amount : null;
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
              WHERE bi.BomRevisionId = @RevId ORDER BY bi.Id", new { RevId = (long)bom.ActiveRevisionId })).ToList();

        var substitutes = (await conn.QueryAsync<(long ComponentId, string PartNumber, string MatchType, long Available)>(
            @"SELECT a.ComponentId, c.ManufacturerPartNumber, a.MatchType, COALESCE(s.AvailableQuantity, 0)
              FROM ComponentAlternatives a JOIN Components c ON c.Id = a.AlternativeComponentId AND c.Status <> N'Archived'
              LEFT JOIN vw_ComponentStockSummary s ON s.ComponentId = c.Id
              WHERE a.ComponentId IN (SELECT ComponentId FROM BomItems WHERE BomRevisionId = @RevId)
              ORDER BY s.AvailableQuantity DESC", new { RevId = (long)bom.ActiveRevisionId })).ToLookup(a => a.ComponentId);

        var currencies = items.Where(item => !(bool)item.IsDnp && item.ComponentId is not null)
            .Select(item => (string)item.Currency).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (currencies.Length > 1)
            return Failure<object>("CURRENCY_MISMATCH", "BOM costs have different currencies.", 422);
        decimal totalCost = 0;
        var lines = new List<object>();
        var allocated = new Dictionary<long, long>();

        foreach (var item in items)
        {
            bool dnp = Convert.ToInt32(item.IsDnp) == 1;
            int qtyPerBoard = Convert.ToInt32(item.QuantityPerBoard);
            decimal scrapPct = Convert.ToDecimal(item.ScrapPercentage);
            var quantity = dnp ? 0 : RequiredQuantity(qtyPerBoard, boardQuantity, scrapPct);
            if (quantity is not int required)
                return Failure<object>("INVALID_QTY", "BOM quantity outside supported range.", 422);
            long available = Convert.ToInt64(item.AvailableQuantity);
            if (item.ComponentId is long id)
            {
                available -= allocated.GetValueOrDefault(id);
                allocated[id] = allocated.GetValueOrDefault(id) + Math.Min(available, required);
            }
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
                Alternatives = item.ComponentId is long part && missing > 0
                    ? substitutes[part].Select(a => new { a.PartNumber, a.MatchType, a.Available }).ToList() : null,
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
            Currency = currencies.FirstOrDefault(),
            CanBuild = items.Any(i => !(bool)i.IsDnp) && lines.All(l => ((dynamic)l).Status is "Available" or "DNP"),
            Lines = lines
        });
    }
}
