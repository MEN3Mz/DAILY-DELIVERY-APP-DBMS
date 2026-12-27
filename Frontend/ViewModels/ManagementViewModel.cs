namespace Frontend.ViewModels;

public sealed record ManagementMetric(string Label, string Value);
public sealed record ManagementPanel(string Title, string[] Columns, IReadOnlyList<object?[]> Rows, string? Actions = null);
public sealed record RiderAccountProfile(string Name, string Zone, string Vehicle, string Status, IReadOnlyList<string> Phones);
public sealed record AdminRevenueDay(DateTime Day, int Suborders, decimal GrossSales, decimal DeliveryFees, decimal Commission);
public sealed record AdminRevenueFilter(int? ZoneId, string? BusinessType);
public sealed record AdminTableModel(ManagementViewModel Page, int Index, bool ShowTitle = true, ManagementPanel? Report = null)
{
    public ManagementPanel Panel => Report ?? Page.Panels[Index];
}
public sealed record AdminToolbarModel(int Index, IReadOnlyList<object?[]> Rows, bool Searchable,
    IReadOnlyList<(string Label, int Column)> Filters);
public sealed record AdminModalModel(ManagementViewModel Page, string Action, string Title, string Confirm,
    string? Description = null, object?[]? Row = null, bool Destructive = false, int? PanelIndex = null)
{
    public string ErrorKey => $"admin-{Action}-{Row?[0] ?? "new"}";
    public string Id => PanelIndex is int index ? $"{ErrorKey}-{index}" : ErrorKey;
}
public sealed record AdminChartModel(string Title, string Unit, IReadOnlyList<AdminChartRow> Rows, bool Currency = false,
    string? ComparisonLabel = null);
public sealed record AdminChartRow(string Label, decimal Value, decimal? Comparison = null);
public sealed record ManagementViewModel(string Role, string Name, string Subtitle, DateOnly From, DateOnly To,
    IReadOnlyList<ManagementMetric> Metrics, IReadOnlyList<ManagementPanel> Panels, int WarningCount = 0,
    bool? Available = null, string? Notice = null)
{
    public IReadOnlyList<Frontend.Data.AccountZone> Zones { get; init; } = [];
    public RiderAccountProfile? RiderAccount { get; init; }
    public ManagementPanel? AdminLowFeedback { get; init; }
    public IReadOnlyList<AdminRevenueDay> AdminRevenueDays { get; init; } = [];
    public AdminRevenueFilter? RevenueFilter { get; init; }
    public int AdminCompletedDeliveries { get; init; }
    public int AdminRidersWithDeliveries { get; init; }
    public bool IsSuperAdmin => Role == "admin" && Subtitle == "Super Admin";
}

public sealed class ManagementOptions
{
    public int? ZoneId { get; set; }
    public int? DeliveryMinutes { get; set; }
    public DateOnly? Expiry { get; set; }
    public string? Type { get; set; }
    public string? FoodCategory { get; set; }
    public string? FirstName { get; set; }
    public string? MiddleName { get; set; }
    public string? LastName { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? Email { get; set; }
}
