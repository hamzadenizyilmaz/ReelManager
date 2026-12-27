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
            // "100 nF" also finds parts entered as "0.1 uF".
            var (value, unit) = EngineeringUnitHelper.TryNormalize(filter.Search);
            var byValue = value is not null && unit is not null && EngineeringUnitHelper.SpellingsOf(unit).Count > 1;
            where.Add($@"c.Id IN (SELECT x.Id FROM Components x WHERE {SqlText.Matches("x", "@Q")}
                         {(byValue ? @"UNION ALL SELECT x.Id FROM Components x WHERE x.PrimaryValueNormalized = @Value AND x.PrimaryUnit IN @Units
                         UNION ALL SELECT ca.ComponentId FROM ComponentAttributes ca WHERE ca.NormalizedValue = @Value AND ca.BaseUnit = @Unit" : "")})");
            p.Add("Q", SqlText.Contains(filter.Search));
            if (byValue)
            {
                p.Add("Value", value, DbType.Decimal, precision: 32, scale: 18);
                p.Add("Unit", unit);
                p.Add("Units", EngineeringUnitHelper.SpellingsOf(unit!));
            }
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

        // A text search or a stock filter reads every row, so the matching ids are collected once for the count and the page.
        var narrowed = filter.LowStockOnly == true || !string.IsNullOrWhiteSpace(filter.Search);
        var filterJoin = filter.LowStockOnly == true ? "LEFT JOIN vw_ComponentStockSummary s ON s.ComponentId = c.Id" : string.Empty;
        p.Add("Limit", filter.PageSize);
        p.Add("Offset", filter.Offset);

        await using var result = await conn.QueryMultipleAsync(new CommandDefinition(
            $@"{(narrowed ? $@"SELECT c.Id INTO #hits FROM Components c {filterJoin} WHERE {whereSql};
               SELECT COUNT_BIG(*) FROM #hits;" : $"SELECT COUNT_BIG(*) FROM Components c WHERE {whereSql};")}
               WITH PageIds AS (
                 SELECT c.Id FROM Components c {(narrowed ? "INNER JOIN #hits h ON h.Id = c.Id" : $"WHERE {whereSql}")}
                 ORDER BY {orderCol} {orderDir}, c.Id {orderDir}
                 OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY
               )
               SELECT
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
               INNER JOIN PageIds page ON page.Id = c.Id
               ORDER BY {orderCol} {orderDir}, c.Id {orderDir}", p, cancellationToken: ct));
        var total = await result.ReadSingleAsync<long>();
        var items = (await result.ReadAsync<ComponentListItemDto>()).ToList();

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
        if (Check(req) is { } problem) return Failure<ComponentDetailDto>(problem.Code!, problem.Message!, problem.StatusCode);
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (await IsDuplicateAsync(scope, req, null)) return Failure<ComponentDetailDto>("DUPLICATE_PART", "MPN already registered for this manufacturer.", 409);
        var id = await InsertAsync(scope, req);
        await scope.CommitAsync(ct);
        var detail = await GetByIdAsync(id, ct);
        return detail.Succeeded ? Created(detail.Data!, "Component created.") : detail;
    }

    // The same number may exist at another manufacturer. Without a manufacturer it cannot be judged.
    internal static async Task<bool> IsDuplicateAsync(IDbTransactionScope scope, SaveComponentRequest req, long? id) =>
        req.ManufacturerId.HasValue && await scope.Connection.ExecuteScalarAsync<int>(
            @"SELECT COUNT(*) FROM Components WITH (UPDLOCK, HOLDLOCK) WHERE ManufacturerPartNumber = @mpn AND ManufacturerId = @ManufacturerId
              AND Status <> N'Archived' AND (@id IS NULL OR Id <> @id)", new { mpn = req.ManufacturerPartNumber.Trim(), req.ManufacturerId, id }, scope.Transaction) > 0;

    private static ServiceResult? Check(SaveComponentRequest req)
    {
        if (!(string.IsNullOrWhiteSpace(req.DatasheetUrl) || SecurityHelper.IsWebLink(req.DatasheetUrl)) ||
            !(string.IsNullOrWhiteSpace(req.ProductImageUrl) || SecurityHelper.IsWebLink(req.ProductImageUrl)))
            return Failure("UNSAFE_URL", "Use a plain http or https address.", 422);
        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.ManufacturerPartNumber) || req.Currency.Length != 3 ||
            req.MinimumStock < 0 || req.TargetStock < 0 || req.UnitCost < 0 || req.ReorderLevel < 0 || decimal.Round(req.UnitCost, 4) != req.UnitCost ||
            req.Status is not ("Active" or "Inactive" or "Archived"))
            return Failure("VALIDATION_ERROR", "Check names, currency, stock limits and price.", 422);
        return null;
    }

    internal static async Task<long> InsertAsync(IDbTransactionScope scope, SaveComponentRequest req)
    {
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
                PrimaryUnit = req.PrimaryUnit ?? baseUnit,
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

        return id;
    }

    public async Task<ServiceResult<ComponentDetailDto>> UpdateAsync(long id, SaveComponentRequest req, CancellationToken ct)
    {
        if (Check(req) is { } problem) return Failure<ComponentDetailDto>(problem.Code!, problem.Message!, problem.StatusCode);
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (req.Status.Trim().Equals("Archived", StringComparison.OrdinalIgnoreCase) &&
            await scope.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Reels WITH (HOLDLOCK) WHERE ComponentId = @id AND CurrentQuantity > 0", new { id }, scope.Transaction) > 0)
            return Failure<ComponentDetailDto>("CONFLICT", "Component has stock.", 409);
        var exists = await scope.Connection.ExecuteScalarAsync<long>("SELECT COUNT(1) FROM Components WHERE Id = @Id", new { Id = id }, scope.Transaction);
        if (exists == 0)
            return Failure<ComponentDetailDto>("NOT_FOUND", "Component not found.", 404);
        if (await IsDuplicateAsync(scope, req, id)) return Failure<ComponentDetailDto>("DUPLICATE_PART", "MPN already registered for this manufacturer.", 409);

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
                PrimaryUnit = req.PrimaryUnit ?? baseUnit,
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
            @"UPDATE Components SET Status = 'Archived', UpdatedAt = @Now WHERE Id = @Id
              AND NOT EXISTS (SELECT 1 FROM Reels WITH (HOLDLOCK) WHERE ComponentId = @Id AND CurrentQuantity > 0)",
            new { Id = id, Now = DateTime.UtcNow });
        if (affected == 0 && await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Components WHERE Id = @id", new { id }) > 0)
            return Failure("CONFLICT", "Component has stock.", 409);
        return affected == 0 ? Failure("NOT_FOUND", "Component not found.", 404) : Success("Component archived.");
    }

    public async Task<ServiceResult> SaveAttributesAsync(long componentId, IReadOnlyList<SaveAttributeItem> attributes, CancellationToken ct)
    {
        if (attributes.Any(a => a is null)) return Failure("BAD_REQUEST", "Empty attribute.", 400);
        if (attributes.GroupBy(a => a.AttributeKey.Trim(), StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            return Failure("VALIDATION_ERROR", "Attribute names must be unique.", 422);
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (await scope.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Components WITH (UPDLOCK) WHERE Id = @componentId", new { componentId }, scope.Transaction) == 0)
            return Failure("NOT_FOUND", "Component not found.", 404);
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
        if (await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Components WHERE Id IN (@componentId, @alt)", new { componentId, alt = req.AlternativeComponentId }) != 2)
            return Failure("NOT_FOUND", "Component not found.", 404);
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
            if (!SecurityHelper.IsWebLink(req.SourceUrl)) return Failure("UNSAFE_URL", "Use a plain http or https address.", 422);
        }

        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        if (await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Components WHERE Id = @componentId", new { componentId }) == 0)
            return Failure("NOT_FOUND", "Component not found.", 404);
        await conn.ExecuteAsync(
            @"INSERT INTO Datasheets (ComponentId, Title, SourceUrl, Version, IsPrimary, CreatedAt)
              VALUES (@ComponentId, @Title, @SourceUrl, @Version, @IsPrimary, @Now)",
            new { ComponentId = componentId, req.Title, req.SourceUrl, req.Version, IsPrimary = req.IsPrimary ? 1 : 0, Now = DateTime.UtcNow });
        return Success("Datasheet added.");
    }

    public async Task<ServiceResult> RemoveLinkAsync(long componentId, long linkId, bool datasheet, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var removed = await conn.ExecuteAsync(datasheet
            ? "DELETE FROM Datasheets WHERE Id = @linkId AND ComponentId = @componentId"
            : "DELETE FROM ComponentAlternatives WHERE Id = @linkId AND ComponentId = @componentId", new { componentId, linkId });
        return removed == 1 ? Success("Removed.") : Failure("NOT_FOUND", "Link not found.", 404);
    }

    public async Task<ServiceResult> UpdateCategoryAsync(long id, SaveCategoryRequest req, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        if (req.ParentId is not null && await scope.Connection.ExecuteScalarAsync<int>(
            @"WITH up AS (SELECT Id, ParentId FROM Categories WHERE Id = @ParentId UNION ALL SELECT c.Id, c.ParentId FROM Categories c JOIN up ON c.Id = up.ParentId)
              SELECT COUNT(*) FROM up WHERE Id = @id", new { id, req.ParentId }, scope.Transaction) > 0)
            return Failure("VALIDATION_ERROR", "A category cannot be its own parent.", 422);
        var changed = await scope.Connection.ExecuteAsync(
            @"UPDATE Categories SET ParentId = @ParentId, Slug = COALESCE(@Slug, Slug), NameEn = @NameEn, NameTr = @NameTr, DescriptionEn = @DescriptionEn, DescriptionTr = @DescriptionTr,
                  SortOrder = @SortOrder, IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME() WHERE Id = @id",
            new { id, req.ParentId, Slug = string.IsNullOrWhiteSpace(req.Slug) ? null : req.Slug.Trim().ToLowerInvariant(), NameEn = req.NameEn.Trim(), NameTr = req.NameTr.Trim(),
                req.DescriptionEn, req.DescriptionTr, req.SortOrder, req.IsActive }, scope.Transaction);
        if (changed != 1) return Failure("NOT_FOUND", "Category not found.", 404);
        await scope.CommitAsync(ct);
        return Success("Category updated.");
    }

    public async Task<ServiceResult> UpdateManufacturerAsync(long id, SaveManufacturerRequest req, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(
            "UPDATE Manufacturers SET Name = @Name, Website = @Website, Country = @Country, Notes = @Notes, IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME() WHERE Id = @id",
            new { id, Name = req.Name.Trim(), req.Website, req.Country, req.Notes, req.IsActive }) == 1 ? Success("Manufacturer updated.") : Failure("NOT_FOUND", "Manufacturer not found.", 404);
    }

    public async Task<ServiceResult> UpdatePackageAsync(long id, SavePackageRequest req, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(
            @"UPDATE Packages SET Name = @Name, Footprint = @Footprint, MountingType = @MountingType, PinCount = @PinCount, DimensionsMm = @DimensionsMm,
                  Description = @Description, IsActive = @IsActive, UpdatedAt = SYSUTCDATETIME() WHERE Id = @id",
            new { id, Name = req.Name.Trim(), req.Footprint, req.MountingType, req.PinCount, req.DimensionsMm, req.Description, req.IsActive }) == 1
            ? Success("Package updated.") : Failure("NOT_FOUND", "Package not found.", 404);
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
                    Num = EngineeringUnitHelper.TryNormalize(attr.DisplayValue.Split(' ')[0]).NormalizedValue,
                    attr.Unit,
                    Norm = normVal,
                    BaseUnit = baseUnit
                }, tx);
        }
    }
}
