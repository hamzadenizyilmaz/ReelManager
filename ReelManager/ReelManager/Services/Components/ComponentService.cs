using ReelManager.Contracts.Database;
using ReelManager.DTOs;

namespace ReelManager.Services.Components;

public sealed class ComponentService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ITransactionManager _txManager;

    private static readonly Dictionary<string, string> ComponentSortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = "c.Name",
        ["mpn"] = "c.ManufacturerPartNumber",
        ["sku"] = "c.Sku",
        ["unitCost"] = "c.UnitCost",
        ["updatedAt"] = "c.UpdatedAt",
        ["createdAt"] = "c.CreatedAt"
    };

    public ComponentService(IDbConnectionFactory dbFactory, ITransactionManager txManager)
    {
        _dbFactory = dbFactory;
        _txManager = txManager;
    }

    public async Task<ServiceResult<PagedResponse<ComponentListItemDto>>> ListAsync(ComponentFilterRequest filter, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);

        var where = new List<string> { "1 = 1" };
        var p = new DynamicParameters();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            where.Add(@"(c.Name LIKE @Q OR c.ManufacturerPartNumber LIKE @Q OR c.Sku LIKE @Q
                         OR c.InternalPartNumber LIKE @Q OR c.Description LIKE @Q OR c.Barcode LIKE @Q)");
            p.Add("Q", $"%{filter.Search.Trim()}%");
        }
        if (filter.CategoryId.HasValue) { where.Add("c.CategoryId = @CategoryId"); p.Add("CategoryId", filter.CategoryId.Value); }
        if (filter.ManufacturerId.HasValue) { where.Add("c.ManufacturerId = @ManufacturerId"); p.Add("ManufacturerId", filter.ManufacturerId.Value); }
        if (filter.PackageId.HasValue) { where.Add("c.PackageId = @PackageId"); p.Add("PackageId", filter.PackageId.Value); }
        if (!string.IsNullOrWhiteSpace(filter.MountingType)) { where.Add("c.MountingType = @MountingType"); p.Add("MountingType", filter.MountingType); }
        if (!string.IsNullOrWhiteSpace(filter.Status)) { where.Add("c.Status = @Status"); p.Add("Status", filter.Status); }
        else { where.Add("c.Status != 'Archived'"); }

        if (filter.LowStockOnly == true)
        {
            where.Add("c.MinimumStock > 0 AND COALESCE(s.AvailableQuantity, 0) <= c.MinimumStock");
        }

        var whereSql = string.Join(" AND ", where);
        var orderCol = !string.IsNullOrWhiteSpace(filter.SortBy) && ComponentSortColumns.TryGetValue(filter.SortBy, out var mapped)
            ? mapped : "c.UpdatedAt";
        var orderDir = filter.IsAscending ? "ASC" : "DESC";

        var total = await conn.ExecuteScalarAsync<long>(
            $@"SELECT COUNT(1)
               FROM Components c
               LEFT JOIN vw_ComponentStockSummary s ON s.ComponentId = c.Id
               WHERE {whereSql}", p);

        p.Add("Limit", filter.PageSize);
        p.Add("Offset", filter.Offset);

        var items = (await conn.QueryAsync<ComponentListItemDto>(
            $@"SELECT
                 c.Id, c.ComponentCode, c.InternalPartNumber, c.ManufacturerPartNumber, c.Sku,
                 c.Name, c.Description, c.CategoryId, cat.NameEn AS CategoryNameEn, cat.NameTr AS CategoryNameTr,
                 c.ManufacturerId, m.Name AS ManufacturerName, c.PackageId, pkg.Name AS PackageName,
                 c.MountingType, c.LifecycleStatus, c.MinimumStock, c.ReorderLevel,
                 c.UnitCost, c.Currency, c.PrimaryValue, c.PrimaryUnit,
                 COALESCE(s.TotalQuantity, 0) AS TotalQuantity,
                 COALESCE(s.AvailableQuantity, 0) AS AvailableQuantity,
                 COALESCE(s.ReservedQuantity, 0) AS ReservedQuantity,
                 COALESCE(s.ActiveReelCount, 0) AS ActiveReelCount,
                 c.Status, c.UpdatedAt
               FROM Components c
               INNER JOIN Categories cat ON cat.Id = c.CategoryId
               LEFT JOIN Manufacturers m ON m.Id = c.ManufacturerId
               LEFT JOIN Packages pkg ON pkg.Id = c.PackageId
               LEFT JOIN vw_ComponentStockSummary s ON s.ComponentId = c.Id
               WHERE {whereSql}
               ORDER BY {orderCol} {orderDir}
               OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY", p)).ToList();

        return Success(PagedResponse<ComponentListItemDto>.Create(items, filter.Page, filter.PageSize, total));
    }

    public async Task<ServiceResult<ComponentDetailDto>> GetByIdAsync(long id, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);

        var summary = await conn.QuerySingleOrDefaultAsync<ComponentListItemDto>(
            @"SELECT
                c.Id, c.ComponentCode, c.InternalPartNumber, c.ManufacturerPartNumber, c.Sku,
                c.Name, c.Description, c.CategoryId, cat.NameEn AS CategoryNameEn, cat.NameTr AS CategoryNameTr,
                c.ManufacturerId, m.Name AS ManufacturerName, c.PackageId, pkg.Name AS PackageName,
                c.MountingType, c.LifecycleStatus, c.MinimumStock, c.ReorderLevel,
                c.UnitCost, c.Currency, c.PrimaryValue, c.PrimaryUnit,
                COALESCE(s.TotalQuantity, 0) AS TotalQuantity,
                COALESCE(s.AvailableQuantity, 0) AS AvailableQuantity,
                COALESCE(s.ReservedQuantity, 0) AS ReservedQuantity,
                COALESCE(s.ActiveReelCount, 0) AS ActiveReelCount,
                c.Status, c.UpdatedAt
              FROM Components c
              INNER JOIN Categories cat ON cat.Id = c.CategoryId
              LEFT JOIN Manufacturers m ON m.Id = c.ManufacturerId
              LEFT JOIN Packages pkg ON pkg.Id = c.PackageId
              LEFT JOIN vw_ComponentStockSummary s ON s.ComponentId = c.Id
              WHERE c.Id = @Id", new { Id = id });

        if (summary is null)
            return Failure<ComponentDetailDto>("NOT_FOUND", "Component not found.", 404);

        var extra = await conn.QuerySingleAsync<(string? Footprint, string RohsStatus, string ReachStatus, int TargetStock, string? DatasheetUrl, string? ProductImageUrl, string? Barcode, string? QrCode, string TagsJson, string? Notes)>(
            @"SELECT Footprint, RohsStatus, ReachStatus, TargetStock, DatasheetUrl, ProductImageUrl, Barcode, QrCode, TagsJson, Notes
              FROM Components WHERE Id = @Id", new { Id = id });

        var attrs = (await conn.QueryAsync<ComponentAttributeDto>(
            @"SELECT AttributeKey, DisplayValue, NumericValue, Unit, NormalizedValue, BaseUnit
              FROM ComponentAttributes WHERE ComponentId = @Id ORDER BY AttributeKey", new { Id = id })).ToList();

        var datasheets = (await conn.QueryAsync<DatasheetDto>(
            @"SELECT Id, ComponentId, Title, SourceUrl, LocalFilePath, Version, IsPrimary, CreatedAt
              FROM Datasheets WHERE ComponentId = @Id ORDER BY IsPrimary DESC, CreatedAt DESC", new { Id = id })).ToList();

        var alts = (await conn.QueryAsync<AlternativeComponentDto>(
            @"SELECT a.Id, a.AlternativeComponentId, c.Sku, c.ManufacturerPartNumber, c.Name, a.MatchType, a.Notes
              FROM ComponentAlternatives a
              INNER JOIN Components c ON c.Id = a.AlternativeComponentId
              WHERE a.ComponentId = @Id", new { Id = id })).ToList();

        var tags = JsonSerializer.Deserialize<string[]>(extra.TagsJson) ?? Array.Empty<string>();
        return Success(new ComponentDetailDto(summary, extra.Footprint, extra.RohsStatus, extra.ReachStatus, extra.TargetStock,
            extra.DatasheetUrl, extra.ProductImageUrl, extra.Barcode, extra.QrCode, tags, extra.Notes, attrs, datasheets, alts));
    }

    public async Task<ServiceResult<ComponentDetailDto>> CreateAsync(SaveComponentRequest req, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;
        var sku = string.IsNullOrWhiteSpace(req.Sku) ? SecurityHelper.GenerateCode("CMP", 4) : req.Sku.Trim();
        var compCode = SecurityHelper.GenerateCode("RM", 4);
        var ipn = string.IsNullOrWhiteSpace(req.InternalPartNumber) ? sku : req.InternalPartNumber.Trim();
        var (normVal, baseUnit) = EngineeringUnitHelper.TryNormalize(req.PrimaryValue, req.PrimaryUnit);

        var id = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO Components (
                ComponentCode, InternalPartNumber, ManufacturerPartNumber, Sku, Name, Description,
                CategoryId, SubcategoryId, ManufacturerId, PackageId, Footprint, MountingType,
                LifecycleStatus, RohsStatus, ReachStatus, MinimumStock, TargetStock, ReorderLevel,
                UnitCost, Currency, PrimaryValue, PrimaryValueNormalized, PrimaryUnit,
                DatasheetUrl, ProductImageUrl, Barcode, QrCode, TagsJson, Notes, Status, CreatedAt, UpdatedAt)
              VALUES (
                @ComponentCode, @InternalPartNumber, @ManufacturerPartNumber, @Sku, @Name, @Description,
                @CategoryId, @SubcategoryId, @ManufacturerId, @PackageId, @Footprint, @MountingType,
                @LifecycleStatus, @RohsStatus, @ReachStatus, @MinimumStock, @TargetStock, @ReorderLevel,
                @UnitCost, @Currency, @PrimaryValue, @PrimaryValueNormalized, @PrimaryUnit,
                @DatasheetUrl, @ProductImageUrl, @Barcode, @QrCode, @TagsJson, @Notes, @Status, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new
            {
                ComponentCode = compCode,
                InternalPartNumber = ipn,
                ManufacturerPartNumber = req.ManufacturerPartNumber.Trim(),
                Sku = sku,
                Name = req.Name.Trim(),
                req.Description,
                req.CategoryId,
                req.SubcategoryId,
                req.ManufacturerId,
                req.PackageId,
                req.Footprint,
                req.MountingType,
                req.LifecycleStatus,
                req.RohsStatus,
                req.ReachStatus,
                req.MinimumStock,
                req.TargetStock,
                req.ReorderLevel,
                req.UnitCost,
                Currency = req.Currency.ToUpperInvariant(),
                req.PrimaryValue,
                PrimaryValueNormalized = normVal,
                PrimaryUnit = baseUnit ?? req.PrimaryUnit,
                req.DatasheetUrl,
                req.ProductImageUrl,
                req.Barcode,
                QrCode = sku,
                TagsJson = JsonSerializer.Serialize(req.Tags ?? Array.Empty<string>()),
                req.Notes,
                req.Status,
                Now = now
            }, scope.Transaction);

        if (req.Attributes is { Count: > 0 })
        {
            await SaveAttributesInternalAsync(scope.Connection, scope.Transaction, id, req.Attributes);
        }

        if (!string.IsNullOrWhiteSpace(req.DatasheetUrl))
        {
            await scope.Connection.ExecuteAsync(
                @"INSERT INTO Datasheets (ComponentId, Title, SourceUrl, IsPrimary, CreatedAt)
                  VALUES (@ComponentId, @Title, @Url, 1, @Now)",
                new { ComponentId = id, Title = $"{req.ManufacturerPartNumber} Datasheet", Url = req.DatasheetUrl.Trim(), Now = now },
                scope.Transaction);
        }

        await scope.CommitAsync(ct);
        var detail = await GetByIdAsync(id, ct);
        return detail.Succeeded ? Created(detail.Data!, "Component created.") : detail;
    }

    public async Task<ServiceResult<ComponentDetailDto>> UpdateAsync(long id, SaveComponentRequest req, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var exists = await scope.Connection.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM Components WHERE Id = @Id", new { Id = id }, scope.Transaction);
        if (exists == 0)
            return Failure<ComponentDetailDto>("NOT_FOUND", "Component not found.", 404);

        var (normVal, baseUnit) = EngineeringUnitHelper.TryNormalize(req.PrimaryValue, req.PrimaryUnit);
        await scope.Connection.ExecuteAsync(
            @"UPDATE Components SET
                ManufacturerPartNumber = @ManufacturerPartNumber, Name = @Name, Description = @Description,
                CategoryId = @CategoryId, SubcategoryId = @SubcategoryId, ManufacturerId = @ManufacturerId,
                PackageId = @PackageId, Footprint = @Footprint, MountingType = @MountingType,
                LifecycleStatus = @LifecycleStatus, RohsStatus = @RohsStatus, ReachStatus = @ReachStatus,
                MinimumStock = @MinimumStock, TargetStock = @TargetStock, ReorderLevel = @ReorderLevel,
                UnitCost = @UnitCost, Currency = @Currency, PrimaryValue = @PrimaryValue,
                PrimaryValueNormalized = @PrimaryValueNormalized, PrimaryUnit = @PrimaryUnit,
                DatasheetUrl = @DatasheetUrl, ProductImageUrl = @ProductImageUrl, Barcode = @Barcode,
                TagsJson = @TagsJson, Notes = @Notes, Status = @Status, UpdatedAt = @Now
              WHERE Id = @Id",
            new
            {
                Id = id,
                ManufacturerPartNumber = req.ManufacturerPartNumber.Trim(),
                Name = req.Name.Trim(),
                req.Description,
                req.CategoryId,
                req.SubcategoryId,
                req.ManufacturerId,
                req.PackageId,
                req.Footprint,
                req.MountingType,
                req.LifecycleStatus,
                req.RohsStatus,
                req.ReachStatus,
                req.MinimumStock,
                req.TargetStock,
                req.ReorderLevel,
                req.UnitCost,
                Currency = req.Currency.ToUpperInvariant(),
                req.PrimaryValue,
                PrimaryValueNormalized = normVal,
                PrimaryUnit = baseUnit ?? req.PrimaryUnit,
                req.DatasheetUrl,
                req.ProductImageUrl,
                req.Barcode,
                TagsJson = JsonSerializer.Serialize(req.Tags ?? Array.Empty<string>()),
                req.Notes,
                req.Status,
                Now = DateTime.UtcNow
            }, scope.Transaction);

        if (req.Attributes is not null)
        {
            await scope.Connection.ExecuteAsync("DELETE FROM ComponentAttributes WHERE ComponentId = @Id", new { Id = id }, scope.Transaction);
            await SaveAttributesInternalAsync(scope.Connection, scope.Transaction, id, req.Attributes);
        }

        await scope.CommitAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<ServiceResult> ArchiveAsync(long id, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var affected = await conn.ExecuteAsync(
            "UPDATE Components SET Status = 'Archived', UpdatedAt = @Now WHERE Id = @Id",
            new { Id = id, Now = DateTime.UtcNow });
        return affected == 0 ? Failure("NOT_FOUND", "Component not found.", 404) : Success("Component archived.");
    }

    public async Task<ServiceResult> SaveAttributesAsync(long componentId, IReadOnlyList<SaveAttributeItem> attributes, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        await scope.Connection.ExecuteAsync("DELETE FROM ComponentAttributes WHERE ComponentId = @Id", new { Id = componentId }, scope.Transaction);
        await SaveAttributesInternalAsync(scope.Connection, scope.Transaction, componentId, attributes);
        await scope.CommitAsync(ct);
        return Success("Attributes saved.");
    }

    public async Task<ServiceResult> AddAlternativeAsync(long componentId, AddAlternativeRequest req, CancellationToken ct)
    {
        if (componentId == req.AlternativeComponentId)
            return Failure("INVALID_ALTERNATIVE", "A component cannot be an alternative to itself.", 422);

        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            @"INSERT INTO ComponentAlternatives (ComponentId, AlternativeComponentId, MatchType, Notes, CreatedAt)
              VALUES (@ComponentId, @AltId, @MatchType, @Notes, @Now)",
            new { ComponentId = componentId, AltId = req.AlternativeComponentId, req.MatchType, req.Notes, Now = DateTime.UtcNow });
        return Success("Alternative component linked.");
    }

    public async Task<ServiceResult> AddDatasheetAsync(long componentId, AddDatasheetRequest req, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(req.SourceUrl))
        {
            var (safe, reason) = await SecurityHelper.ValidateExternalUrlAsync(req.SourceUrl, ct);
            if (!safe) return Failure("UNSAFE_URL", reason ?? "Invalid datasheet URL.", 422);
        }

        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            @"INSERT INTO Datasheets (ComponentId, Title, SourceUrl, Version, IsPrimary, CreatedAt)
              VALUES (@ComponentId, @Title, @SourceUrl, @Version, @IsPrimary, @Now)",
            new { ComponentId = componentId, req.Title, req.SourceUrl, req.Version, IsPrimary = req.IsPrimary ? 1 : 0, Now = DateTime.UtcNow });
        return Success("Datasheet added.");
    }

    // Master Data: Categories, Manufacturers, Packages
    public async Task<ServiceResult<IReadOnlyList<CategoryDto>>> ListCategoriesAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var list = (await conn.QueryAsync<CategoryDto>(
            @"SELECT c.Id, c.ParentId, c.Slug, c.NameEn, c.NameTr, c.DescriptionEn, c.DescriptionTr, c.SortOrder, c.IsActive,
                     (SELECT COUNT(1) FROM Components comp WHERE comp.CategoryId = c.Id AND comp.Status != 'Archived') AS ComponentCount
              FROM Categories c ORDER BY c.SortOrder, c.NameEn")).ToList();
        return Success<IReadOnlyList<CategoryDto>>(list);
    }

    public async Task<ServiceResult<long>> CreateCategoryAsync(SaveCategoryRequest req, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var slug = string.IsNullOrWhiteSpace(req.Slug)
            ? req.NameEn.Trim().ToLowerInvariant().Replace(' ', '-')
            : req.Slug.Trim().ToLowerInvariant();
        var now = DateTime.UtcNow;
        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Categories (ParentId, Slug, NameEn, NameTr, DescriptionEn, DescriptionTr, SortOrder, IsActive, CreatedAt, UpdatedAt)
              VALUES (@ParentId, @Slug, @NameEn, @NameTr, @DescriptionEn, @DescriptionTr, @SortOrder, @IsActive, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { req.ParentId, Slug = slug, req.NameEn, req.NameTr, req.DescriptionEn, req.DescriptionTr, req.SortOrder, IsActive = req.IsActive ? 1 : 0, Now = now });
        return Created(id, "Category created.");
    }

    public async Task<ServiceResult<IReadOnlyList<ManufacturerDto>>> ListManufacturersAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var list = (await conn.QueryAsync<ManufacturerDto>(
            @"SELECT m.Id, m.Name, m.Website, m.Country, m.Notes, m.IsActive,
                     (SELECT COUNT(1) FROM Components c WHERE c.ManufacturerId = m.Id AND c.Status != 'Archived') AS ComponentCount
              FROM Manufacturers m ORDER BY m.Name")).ToList();
        return Success<IReadOnlyList<ManufacturerDto>>(list);
    }

    public async Task<ServiceResult<long>> CreateManufacturerAsync(SaveManufacturerRequest req, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Manufacturers (Name, Website, Country, Notes, IsActive, CreatedAt, UpdatedAt)
              VALUES (@Name, @Website, @Country, @Notes, @IsActive, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Name = req.Name.Trim(), req.Website, req.Country, req.Notes, IsActive = req.IsActive ? 1 : 0, Now = now });
        return Created(id, "Manufacturer created.");
    }

    public async Task<ServiceResult<IReadOnlyList<PackageDto>>> ListPackagesAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var list = (await conn.QueryAsync<PackageDto>(
            "SELECT Id, Name, Footprint, MountingType, PinCount, DimensionsMm, Description, IsActive FROM Packages ORDER BY Name")).ToList();
        return Success<IReadOnlyList<PackageDto>>(list);
    }

    public async Task<ServiceResult<long>> CreatePackageAsync(SavePackageRequest req, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var now = DateTime.UtcNow;
        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO Packages (Name, Footprint, MountingType, PinCount, DimensionsMm, Description, IsActive, CreatedAt, UpdatedAt)
              VALUES (@Name, @Footprint, @MountingType, @PinCount, @DimensionsMm, @Description, @IsActive, @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Name = req.Name.Trim(), req.Footprint, req.MountingType, req.PinCount, req.DimensionsMm, req.Description, IsActive = req.IsActive ? 1 : 0, Now = now });
        return Created(id, "Package created.");
    }

    private static async Task SaveAttributesInternalAsync(IDbConnection conn, IDbTransaction tx, long componentId, IEnumerable<SaveAttributeItem> attributes)
    {
        foreach (var attr in attributes)
        {
            if (string.IsNullOrWhiteSpace(attr.AttributeKey)) continue;
            var (normVal, baseUnit) = EngineeringUnitHelper.TryNormalize(attr.DisplayValue, attr.Unit);
            await conn.ExecuteAsync(
                @"INSERT INTO ComponentAttributes (ComponentId, AttributeKey, DisplayValue, NumericValue, Unit, NormalizedValue, BaseUnit)
                  VALUES (@ComponentId, @Key, @Val, @Num, @Unit, @Norm, @BaseUnit)",
                new
                {
                    ComponentId = componentId,
                    Key = attr.AttributeKey.Trim().ToLowerInvariant(),
                    Val = attr.DisplayValue.Trim(),
                    Num = normVal,
                    attr.Unit,
                    Norm = normVal,
                    BaseUnit = baseUnit
                }, tx);
        }
    }
}
