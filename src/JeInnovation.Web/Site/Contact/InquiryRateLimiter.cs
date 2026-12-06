using System.Threading.RateLimiting;

namespace JeInnovation.Web.Site.Contact;

/// <summary>
///     How many henvendelser one IP address may send in a window: ASP.NET's own fixed-window rate
///     limiter, partitioned by address. Used by the contact form's controller rather than as
///     middleware, so a visitor who hits the limit gets the form back with a Danish explanation instead
///     of a bare 429.
///     <para>
///         The addresses live only in this limiter's memory, for as long as their window lasts. They are
///         never written to the database or the log, and a restart forgets them.
///     </para>
/// </summary>
public sealed class InquiryRateLimiter : IDisposable
{
    /// <summary>Five henvendelser per address per quarter of an hour: plenty for a person, little for a script.</summary>
    public const int DefaultPermits = 5;

    public static readonly TimeSpan DefaultWindow = TimeSpan.FromMinutes(15);

    private readonly PartitionedRateLimiter<string> _limiter;

    public InquiryRateLimiter()
        : this(DefaultPermits, DefaultWindow)
    {
    }

    public InquiryRateLimiter(int permits, TimeSpan window)
        => _limiter = PartitionedRateLimiter.Create<string, string>(address =>
            RateLimitPartition.GetFixedWindowLimiter(address, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permits,
                Window = window,
                QueueLimit = 0,
                AutoReplenishment = true,
            }));

    /// <summary>Takes one permit for <paramref name="address" />; false when its window is used up.</summary>
    public bool TryAcquire(string? address)
    {
        using var lease = _limiter.AttemptAcquire(string.IsNullOrEmpty(address) ? "ukendt" : address);
        return lease.IsAcquired;
    }

    public void Dispose() => _limiter.Dispose();
}
