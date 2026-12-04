using System.ComponentModel.DataAnnotations;

namespace ReelManager.DTOs;

public sealed class CategoryDto
{
    public long Id { get; set; }
    public long? ParentId { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameTr { get; set; } = string.Empty;
    public string? DescriptionEn { get; set; }
    public string? DescriptionTr { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
    public long ComponentCount { get; set; }
}

public sealed class SaveCategoryRequest
{
    public long? ParentId { get; set; }
    [Required] public string NameEn { get; set; } = string.Empty;
    [Required] public string NameTr { get; set; } = string.Empty;
    public string? Slug { get; set; }
    public string? DescriptionEn { get; set; }
    public string? DescriptionTr { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class ManufacturerDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Website { get; set; }
    public string? Country { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
    public long ComponentCount { get; set; }
}

public sealed class SaveManufacturerRequest
{
    [Required] public string Name { get; set; } = string.Empty;
    public string? Website { get; set; }
    public string? Country { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class PackageDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Footprint { get; set; }
    public string MountingType { get; set; } = "SMD";
    public int? PinCount { get; set; }
    public string? DimensionsMm { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}

public sealed class SavePackageRequest
{
    [Required] public string Name { get; set; } = string.Empty;
    public string? Footprint { get; set; }
    public string MountingType { get; set; } = "SMD";
    public int? PinCount { get; set; }
    public string? DimensionsMm { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class ComponentAttributeDto
{
    public string AttributeKey { get; set; } = string.Empty;
    public string DisplayValue { get; set; } = string.Empty;
    public decimal? NumericValue { get; set; }
    public string? Unit { get; set; }
    public decimal? NormalizedValue { get; set; }
    public string? BaseUnit { get; set; }
}

public sealed class ComponentListItemDto
{
    public long Id { get; set; }
    public string ComponentCode { get; set; } = string.Empty;
    public string InternalPartNumber { get; set; } = string.Empty;
    public string ManufacturerPartNumber { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public long CategoryId { get; set; }
    public string CategoryNameEn { get; set; } = string.Empty;
    public string CategoryNameTr { get; set; } = string.Empty;
    public long? ManufacturerId { get; set; }
    public string? ManufacturerName { get; set; }
    public long? PackageId { get; set; }
    public string? PackageName { get; set; }
    public string MountingType { get; set; } = "SMD";
    public string LifecycleStatus { get; set; } = "Active";
    public int MinimumStock { get; set; }
    public int ReorderLevel { get; set; }
    public decimal UnitCost { get; set; }
    public string Currency { get; set; } = "USD";
    public string? PrimaryValue { get; set; }
    public string? PrimaryUnit { get; set; }
    public long TotalQuantity { get; set; }
    public long AvailableQuantity { get; set; }
    public long ReservedQuantity { get; set; }
    public long ActiveReelCount { get; set; }
    public string Status { get; set; } = "Active";
    public DateTime UpdatedAt { get; set; }
}

public sealed record ComponentDetailDto(
    ComponentListItemDto Summary,
    string? Footprint, string RohsStatus, string ReachStatus, int TargetStock,
    string? DatasheetUrl, string? ProductImageUrl, string? Barcode, string? QrCode,
    string[] Tags, string? Notes,
    IReadOnlyList<ComponentAttributeDto> Attributes,
    IReadOnlyList<DatasheetDto> Datasheets,
    IReadOnlyList<AlternativeComponentDto> Alternatives);

public sealed class DatasheetDto
{
    public long Id { get; set; }
    public long ComponentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }
    public string? LocalFilePath { get; set; }
    public string? Version { get; set; }
    public bool IsPrimary { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class AlternativeComponentDto
{
    public long Id { get; set; }
    public long AlternativeComponentId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string ManufacturerPartNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string MatchType { get; set; } = "DropIn";
    public string? Notes { get; set; }
}

public sealed class SaveComponentRequest
{
    public string? InternalPartNumber { get; set; }
    [Required] public string ManufacturerPartNumber { get; set; } = string.Empty;
    public string? Sku { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    [Required] public long CategoryId { get; set; }
    public long? SubcategoryId { get; set; }
    public long? ManufacturerId { get; set; }
    public long? PackageId { get; set; }
    public string? Footprint { get; set; }
    public string MountingType { get; set; } = "SMD";
    public string LifecycleStatus { get; set; } = "Active";
    public string RohsStatus { get; set; } = "Compliant";
    public string ReachStatus { get; set; } = "Compliant";
    public int MinimumStock { get; set; }
    public int TargetStock { get; set; }
    public int ReorderLevel { get; set; }
    public decimal UnitCost { get; set; }
    public string Currency { get; set; } = "USD";
    public string? PrimaryValue { get; set; }
    public string? PrimaryUnit { get; set; }
    public string? DatasheetUrl { get; set; }
    public string? ProductImageUrl { get; set; }
    public string? Barcode { get; set; }
    public string[]? Tags { get; set; }
    public string? Notes { get; set; }
    public string Status { get; set; } = "Active";
    public List<SaveAttributeItem>? Attributes { get; set; }
}

public sealed class SaveAttributeItem
{
    [Required] public string AttributeKey { get; set; } = string.Empty;
    [Required] public string DisplayValue { get; set; } = string.Empty;
    public string? Unit { get; set; }
}

public sealed class AddDatasheetRequest
{
    [Required] public string Title { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }
    public string? Version { get; set; }
    public bool IsPrimary { get; set; }
}

public sealed class AddAlternativeRequest
{
    [Required] public long AlternativeComponentId { get; set; }
    public string MatchType { get; set; } = "DropIn";
    public string? Notes { get; set; }
}

public sealed class ComponentFilterRequest : PagedRequest
{
    public long? CategoryId { get; set; }
    public long? ManufacturerId { get; set; }
    public long? PackageId { get; set; }
    public string? MountingType { get; set; }
    public string? Status { get; set; }
    public bool? LowStockOnly { get; set; }
}
