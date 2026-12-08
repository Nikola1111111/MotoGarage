using System.ComponentModel.DataAnnotations;
using MotoGarage.Domain;

namespace MotoGarage.Services;

public record GarageHome(IReadOnlyList<Category> Categories, IReadOnlyList<Guide> Featured);

public record GuideFilter(string? Query = null, int? CategoryId = null, GuideLevel? Level = null, int Page = 1);
public record CatalogPage(IReadOnlyList<Guide> Items, GuideFilter Filter, int Total, int PageCount);
public record GuideDetails(Guide Guide, IReadOnlyList<Review> Reviews);

public class GuideInput
{
    [Required, StringLength(120)] public string Title { get; set; } = "";
    [Required, StringLength(2000)] public string Description { get; set; } = "";
    [Range(1, 1000)] public int Minutes { get; set; }
    [Range(typeof(decimal), "0", "100000")] public decimal Cost { get; set; }
    [EnumDataType(typeof(GuideLevel))] public GuideLevel Level { get; set; }
    [Range(1, int.MaxValue)] public int CategoryId { get; set; }
    [Range(1, int.MaxValue)] public int WorkshopId { get; set; }
}

public class ReviewInput
{
    [Range(1, 5)] public int Rating { get; set; }
    [Required, StringLength(500)] public string Comment { get; set; } = "";
}

public enum SaveResult { Saved, NotFound, Invalid }


public record WorkshopBooking(MaintenanceEntry Entry, string Email);

public class ScheduleInput
{
    public MaintenanceStatus Status { get; set; }
    public DateTime? ScheduledAt { get; set; }
}
