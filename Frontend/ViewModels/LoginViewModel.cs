using System.ComponentModel.DataAnnotations;

namespace Frontend.ViewModels;

public sealed class LoginViewModel
{
    public bool IsAdminLogin { get; init; }
    public string? Notice { get; set; }
    public string? BlacklistReason { get; init; }
    public LoginInput Credentials { get; init; } = new();
}

public sealed class LoginInput
{
    public string AccountType { get; set; } = "customer";

    [Required, StringLength(30)]
    public string Username { get; set; } = "";

    [Required, StringLength(30), DataType(DataType.Password)]
    public string Password { get; set; } = "";
}
