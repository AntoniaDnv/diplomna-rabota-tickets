namespace QueuEase.Web;

// Names of the rate limiting policies, shared by Program.cs and the [EnableRateLimiting] attributes.
public static class RateLimitPolicies
{
    public const string Kiosk = "kiosk";
    public const string Signup = "signup";
}
