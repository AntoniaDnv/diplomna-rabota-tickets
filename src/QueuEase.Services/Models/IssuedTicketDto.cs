namespace QueuEase.Services.Models;

// The printed ticket. IssuedAtLocal is already in Sofia time, ready to show.
// AutoPrint: the location prints every ticket without pressing a button (spec 10.3).
public record IssuedTicketDto(int Id, string DisplayNumber, string ServiceName, DateTime IssuedAtLocal, bool AutoPrint);
