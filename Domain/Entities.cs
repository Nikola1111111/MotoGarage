using System.ComponentModel.DataAnnotations;

namespace MotoGarage.Domain;

public enum GuideLevel
{
    [Display(Name = "Начинаещи")] Beginner = 1,
    [Display(Name = "Средно ниво")] Intermediate,
    [Display(Name = "Напреднали")] Advanced
}
public enum MaintenanceStatus
{
    [Display(Name = "Планирана")] Planned = 1,
    [Display(Name = "В процес")] InProgress,
    [Display(Name = "Завършена")] Completed,
    [Display(Name = "Чака потвърждение")] Requested
}

public class Category
{
    public int Id { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
    [MaxLength(300)] public string Description { get; set; } = "";
}

public class Workshop
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(300)] public string Description { get; set; } = "";
}

public class Guide
{
    public int Id { get; set; }
    [MaxLength(120)] public string Title { get; set; } = "";
    [MaxLength(2000)] public string Description { get; set; } = "";
    public int Minutes { get; set; }
    public decimal Cost { get; set; }
    public GuideLevel Level { get; set; }
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public int WorkshopId { get; set; }
    public Workshop Workshop { get; set; } = null!;
}

public class MaintenanceEntry
{
    public string UserId { get; set; } = "";
    public int GuideId { get; set; }
    public Guide Guide { get; set; } = null!;
    public MaintenanceStatus Status { get; set; }
    public int? OdometerKm { get; set; }
    [MaxLength(100)] public string? Motorcycle { get; set; }
    public DateOnly? PreferredDate { get; set; }
    public DateTime? ScheduledAt { get; set; }
    public bool CanReview => Status == MaintenanceStatus.Completed && ScheduledAt.HasValue;
}

public class Review
{
    public string UserId { get; set; } = "";
    public int GuideId { get; set; }
    public Guide Guide { get; set; } = null!;
    public int Rating { get; set; }
    [MaxLength(500)] public string Comment { get; set; } = "";
}
