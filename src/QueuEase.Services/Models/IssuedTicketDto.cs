namespace QueuEase.Services.Models;

// The printed ticket. IssuedAtLocal is already in Sofia time, ready to show.
public record IssuedTicketDto(int Id, string DisplayNumber, string ServiceName, DateTime IssuedAtLocal);
