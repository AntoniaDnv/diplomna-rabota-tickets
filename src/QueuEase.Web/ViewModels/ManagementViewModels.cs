using System.ComponentModel.DataAnnotations;
using QueuEase.Data.Common;
using QueuEase.Data.Enums;
using QueuEase.Services.Models;

namespace QueuEase.Web.ViewModels;

public class OrganizationsViewModel
{
    public OrganizationStatus? Status { get; set; }
    public string? Search { get; set; }
    public IReadOnlyList<OrganizationRowDto> Organizations { get; set; } = [];
}

public class StaffListViewModel
{
    public string? Search { get; set; }
    public IReadOnlyList<StaffRowDto> Staff { get; set; } = [];
}

// Id is null in the "create" form. The controllers take it from the URL, not from the form.
public class LocationFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Въведете име на обекта.")]
    [StringLength(DataConstants.NameMaxLength, ErrorMessage = "Най-много {1} символа.")]
    [Display(Name = "Име")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Въведете адрес.")]
    [StringLength(DataConstants.AddressMaxLength, ErrorMessage = "Най-много {1} символа.")]
    [Display(Name = "Адрес")]
    public string Address { get; set; } = string.Empty;
}

public class LocationSettingsViewModel
{
    public bool AutoPrint { get; set; }
    public int TicketExpiryHours { get; set; }
}

public class ServiceFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Въведете име на услугата.")]
    [StringLength(DataConstants.NameMaxLength, ErrorMessage = "Най-много {1} символа.")]
    [Display(Name = "Име")]
    public string Name { get; set; } = string.Empty;

    [StringLength(DataConstants.NameMaxLength, ErrorMessage = "Най-много {1} символа.")]
    [Display(Name = "Име на английски (по желание)")]
    public string? NameEn { get; set; }

    [Required(ErrorMessage = "Въведете префикс.")]
    [RegularExpression("^[A-Za-zА-Яа-я]{1,3}$", ErrorMessage = "От 1 до 3 букви.")]
    [Display(Name = "Префикс")]
    public string Prefix { get; set; } = string.Empty;

    // Tickets with this prefix already exist, so the field is read-only.
    public bool PrefixIsLocked { get; set; }
}

public class CounterFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Въведете име на гишето.")]
    [StringLength(DataConstants.CounterNameMaxLength, ErrorMessage = "Най-много {1} символа.")]
    [Display(Name = "Име")]
    public string Name { get; set; } = string.Empty;

    [EnumDataType(typeof(CallingMode), ErrorMessage = "Изберете режим.")]
    public CallingMode CallingMode { get; set; }

    public List<CounterServiceChoice> Services { get; set; } = [];
}

public class CounterServiceChoice
{
    public int ServiceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsSelected { get; set; }

    [Range(1, 99, ErrorMessage = "Приоритетът е от 1 до 99.")]
    public int Priority { get; set; } = 1;
}
