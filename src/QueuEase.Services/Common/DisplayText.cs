using QueuEase.Data.Enums;

namespace QueuEase.Services.Common;

// The Bulgarian names of the enum values, in one place for the pages and the CSV file.
public static class DisplayText
{
    public static string Of(TicketStatus status) => status switch
    {
        TicketStatus.Waiting => "Чака",
        TicketStatus.Called => "Извикан",
        TicketStatus.InService => "Обслужва се",
        TicketStatus.Completed => "Приключен",
        TicketStatus.NoShow => "Неявил се",
        TicketStatus.Expired => "Неприключен",
        _ => status.ToString(),
    };

    public static string Of(TicketEventType type) => type switch
    {
        TicketEventType.Issued => "Издаден",
        TicketEventType.Called => "Извикан",
        TicketEventType.ServiceStarted => "Начало на обслужване",
        TicketEventType.Completed => "Приключен",
        TicketEventType.NoShow => "Неявил се",
        TicketEventType.Redirected => "Пренасочен",
        TicketEventType.ReturnedToQueue => "Върнат в опашката",
        TicketEventType.Expired => "Неприключен (изтекъл срок)",
        _ => type.ToString(),
    };

    public static string Of(OrganizationStatus status) => status switch
    {
        OrganizationStatus.Pending => "Чака одобрение",
        OrganizationStatus.Active => "Активна",
        OrganizationStatus.Suspended => "Спряна",
        _ => status.ToString(),
    };

    public static string Of(CallingMode mode) => mode switch
    {
        CallingMode.ArrivalOrder => "По ред на пристигане",
        CallingMode.ServicePriority => "По приоритет на услугата",
        _ => mode.ToString(),
    };

    public static string Minutes(double? minutes) => minutes == null ? "няма данни" : $"{minutes:0.0} мин";
}
