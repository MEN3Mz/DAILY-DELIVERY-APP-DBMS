namespace Frontend.ViewModels;

public sealed record BusinessImageModel(string? Path, string CssClass, string Icon = "utensils");

public sealed record FavoriteButtonModel(int Id, string Name, bool IsFavorite,
    int? BusinessId = null, bool FromBusiness = false, bool OnFavoritesPage = false);

public static class CustomerImages
{
    public static string? Cover(string business, string? type = null, string? category = null) =>
        (business.ToLowerInvariant(), type, category?.ToLowerInvariant()) switch
        {
            ("koshary el tahrir", _, _) => Image("koshary"),
            ("pizza roma", _, _) or (_, _, "pizza") => Image("pizza"),
            ("sushi zen", _, _) => Image("sushi"),
            ("cairo grill", _, _) or (_, _, "grills") => Image("grill"),
            (_, _, "desserts") => Image("desserts"),
            (_, "Pharmacy", _) => Image("pharmacy"),
            _ => null
        };

    public static string? Product(string name) => name.ToLowerInvariant() switch
    {
        "koshary large" or "koshary small" => Image("koshary"),
        "margherita pizza" => Image("pizza"),
        "salmon roll" => Image("sushi"),
        "mixed grill" => Image("grill"),
        "konafa" => Image("desserts"),
        "rice pudding" => Image("ricepudding"),
        "tiramisu" => Image("tiramisu"),
        "hawawshi" => Image("hawawshi"),
        _ => null
    };

    public static string LogoSlug(string name) => string.Join("-", name.ToLowerInvariant()
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(word => new string(word.Where(char.IsLetterOrDigit).ToArray()))
        .Where(word => word.Length > 0));

    private static string Image(string file) => $"~/images/market/{file}.webp";
}
