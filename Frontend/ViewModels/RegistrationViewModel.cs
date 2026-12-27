using System.ComponentModel.DataAnnotations;
using Frontend.Data;

namespace Frontend.ViewModels;

public sealed class RegistrationViewModel
{
    public string Role { get; init; } = "customer";
    public string? Notice { get; set; }
    public RegistrationInput Input { get; init; } = new();
    public IReadOnlyList<AccountZone> Zones { get; init; } = [];
    public string? ZoneHint { get; init; }
}

public sealed class RegistrationInput
{
    [Required, StringLength(30)]
    public string FirstName { get; set; } = "";

    [StringLength(30)]
    public string? MiddleName { get; set; }

    [Required, StringLength(30)]
    public string LastName { get; set; } = "";

    [Required, StringLength(30)]
    public string Username { get; set; } = "";

    [Required, EmailAddress, StringLength(100)]
    public string Email { get; set; } = "";

    [Display(Name = "Phone number")]
    [Required(ErrorMessage = "Enter your phone number.")]
    [RegularExpression("[0-9]{11}", ErrorMessage = "Enter an 11-digit phone number.")]
    public string Phone { get; set; } = "";

    [Display(Name = "Date of birth")]
    [Required(ErrorMessage = "Enter your date of birth.")]
    public DateOnly? DateOfBirth { get; set; }

    [Required, StringLength(30), DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required, Compare(nameof(Password)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";

    [StringLength(30)]
    public string? VehicleType { get; set; }

    [StringLength(15)]
    public string? PlateNumber { get; set; }

    [StringLength(20)]
    public string? LicenseNumber { get; set; }

    public int? Zone { get; set; }
}
