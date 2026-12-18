using System.ComponentModel.DataAnnotations;
using QueuEase.Data.Common;

namespace QueuEase.Web.ViewModels;

// Name, e-mail and password: the same fields and rules in every form that creates an account.
// The stricter password rules (digit, upper case...) are checked by Identity on the server.
public abstract class NewUserViewModel
{
    [Required(ErrorMessage = "Въведете име и фамилия.")]
    [StringLength(DataConstants.NameMaxLength, ErrorMessage = "Най-много {1} символа.")]
    [Display(Name = "Име и фамилия")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете имейл.")]
    [EmailAddress(ErrorMessage = "Невалиден имейл.")]
    [StringLength(256, ErrorMessage = "Най-много {1} символа.")]
    [Display(Name = "Имейл")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете парола.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Паролата трябва да е поне {2} символа.")]
    [DataType(DataType.Password)]
    [Display(Name = "Парола")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Повторете паролата.")]
    [Compare(nameof(Password), ErrorMessage = "Двете пароли не съвпадат.")]
    [DataType(DataType.Password)]
    [Display(Name = "Повторете паролата")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class RegisterOrganizationViewModel : NewUserViewModel
{
    [Required(ErrorMessage = "Въведете име на организацията.")]
    [StringLength(DataConstants.NameMaxLength, ErrorMessage = "Най-много {1} символа.")]
    [Display(Name = "Име на организацията")]
    public string OrganizationName { get; set; } = string.Empty;
}

public class RegisterEmployeeViewModel : NewUserViewModel
{
    [Required(ErrorMessage = "Въведете кода от управителя.")]
    [StringLength(DataConstants.JoinCodeLength, MinimumLength = DataConstants.JoinCodeLength, ErrorMessage = "Кодът е от {1} символа.")]
    [Display(Name = "Код за присъединяване")]
    public string JoinCode { get; set; } = string.Empty;
}

public class ManagerFormViewModel : NewUserViewModel
{
    [Required(ErrorMessage = "Изберете обект.")]
    [Display(Name = "Обект")]
    public int? LocationId { get; set; }

    // For the drop-down list; not sent back by the form.
    public IReadOnlyList<Services.Models.LocationRowDto> Locations { get; set; } = [];
}

public class ResetPasswordViewModel
{
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете временна парола.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Паролата трябва да е поне {2} символа.")]
    [DataType(DataType.Password)]
    [Display(Name = "Временна парола")]
    public string Password { get; set; } = string.Empty;
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Въведете текущата парола.")]
    [DataType(DataType.Password)]
    [Display(Name = "Текуща парола")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете нова парола.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Паролата трябва да е поне {2} символа.")]
    [DataType(DataType.Password)]
    [Display(Name = "Нова парола")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Повторете новата парола.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Двете пароли не съвпадат.")]
    [DataType(DataType.Password)]
    [Display(Name = "Повторете новата парола")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ProfileViewModel
{
    [Required(ErrorMessage = "Въведете име и фамилия.")]
    [StringLength(DataConstants.NameMaxLength, ErrorMessage = "Най-много {1} символа.")]
    [Display(Name = "Име и фамилия")]
    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
}
