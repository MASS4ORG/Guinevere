using System.Numerics;

namespace MASS4.Timeline;

/// <summary>A normalized rational number of seconds.</summary>
public readonly struct TimelineTime : IComparable<TimelineTime>, IEquatable<TimelineTime>
{
    readonly long denominator;
    /// <summary>Gets the numerator in seconds.</summary>
    public long Numerator { get; }
    /// <summary>Gets the positive denominator.</summary>
    public long Denominator => denominator == 0 ? 1 : denominator;
    /// <summary>Gets zero seconds.</summary>
    public static TimelineTime Zero => default;
    /// <summary>Gets an approximate number of seconds.</summary>
    public double TotalSeconds => (double)Numerator / Denominator;

    /// <summary>Creates a normalized rational time.</summary>
    public TimelineTime(long numerator, long denominator) : this((BigInteger)numerator, denominator) { }

    TimelineTime(BigInteger numerator, BigInteger denominator)
    {
        if (denominator.IsZero)
        {
            throw new DivideByZeroException();
        }

        if (denominator.Sign < 0) { numerator = -numerator; denominator = -denominator; }
        var gcd = BigInteger.GreatestCommonDivisor(BigInteger.Abs(numerator), denominator);
        Numerator = checked((long)(numerator / gcd));
        this.denominator = checked((long)(denominator / gcd));
    }

    /// <summary>Converts seconds to the nearest nanosecond.</summary>
    public static TimelineTime FromSeconds(double seconds) => !double.IsFinite(seconds)
            ? throw new ArgumentOutOfRangeException(nameof(seconds))
            : new TimelineTime(checked((long)Math.Round(seconds * 1_000_000_000, MidpointRounding.ToEven)),
                1_000_000_000);

    /// <summary>Compares two exact times.</summary>
    public int CompareTo(TimelineTime other)
        => ((Int128)Numerator * other.Denominator).CompareTo((Int128)other.Numerator * Denominator);
    /// <summary>Tests exact equality.</summary>
    public bool Equals(TimelineTime other) => Numerator == other.Numerator && Denominator == other.Denominator;
    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is TimelineTime other && Equals(other);
    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Numerator, Denominator);
    /// <summary>Adds exact times.</summary>
    public static TimelineTime operator +(TimelineTime a, TimelineTime b)
        => new((BigInteger)a.Numerator * b.Denominator + (BigInteger)b.Numerator * a.Denominator,
            (BigInteger)a.Denominator * b.Denominator);
    /// <summary>Subtracts exact times.</summary>
    public static TimelineTime operator -(TimelineTime a, TimelineTime b)
        => new((BigInteger)a.Numerator * b.Denominator - (BigInteger)b.Numerator * a.Denominator,
            (BigInteger)a.Denominator * b.Denominator);
    /// <summary>Scales a time by a rational factor.</summary>
    public TimelineTime Scale(long numerator, long denominator) => new((BigInteger)Numerator * numerator,
        (BigInteger)Denominator * denominator);
    /// <summary>Tests exact equality.</summary>
    public static bool operator ==(TimelineTime a, TimelineTime b) => a.Equals(b);
    /// <summary>Tests exact inequality.</summary>
    public static bool operator !=(TimelineTime a, TimelineTime b) => !a.Equals(b);
    /// <summary>Tests time ordering.</summary>
    public static bool operator <(TimelineTime a, TimelineTime b) => a.CompareTo(b) < 0;
    /// <summary>Tests time ordering.</summary>
    public static bool operator >(TimelineTime a, TimelineTime b) => a.CompareTo(b) > 0;
    /// <summary>Tests time ordering.</summary>
    public static bool operator <=(TimelineTime a, TimelineTime b) => a.CompareTo(b) <= 0;
    /// <summary>Tests time ordering.</summary>
    public static bool operator >=(TimelineTime a, TimelineTime b) => a.CompareTo(b) >= 0;
}

/// <summary>A half-open range of timeline time.</summary>
public readonly record struct TimelineRange
{
    /// <summary>Gets the inclusive start.</summary>
    public TimelineTime Start { get; }
    /// <summary>Gets the nonnegative duration.</summary>
    public TimelineTime Duration { get; }
    /// <summary>Gets the exclusive end.</summary>
    public TimelineTime End => Start + Duration;
    /// <summary>Creates a range from its start and duration.</summary>
    public TimelineRange(TimelineTime start, TimelineTime duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimelineTime.Zero);

        Start = start;
        Duration = duration;
        _ = End;
    }
    /// <summary>Tests whether a time is inside this range.</summary>
    public bool Contains(TimelineTime time) => time >= Start && time < End;
    /// <summary>Tests whether two ranges have a nonempty intersection.</summary>
    public bool Overlaps(TimelineRange other) => Duration > TimelineTime.Zero && other.Duration > TimelineTime.Zero
        && Start < other.End && other.Start < End;
}

/// <summary>A rational number of frames per second.</summary>
public readonly record struct TimelineFrameRate
{
    /// <summary>Gets the positive frame-rate numerator.</summary>
    public long Numerator { get; }
    /// <summary>Gets the positive frame-rate denominator.</summary>
    public long Denominator { get; }
    /// <summary>Creates a positive frame rate.</summary>
    public TimelineFrameRate(long numerator, long denominator = 1)
    {
        if (numerator <= 0 || denominator <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(numerator));
        }

        var normalized = new TimelineTime(numerator, denominator);
        Numerator = normalized.Numerator;
        Denominator = normalized.Denominator;
    }
    /// <summary>Converts a frame index to exact time.</summary>
    public TimelineTime AtFrame(long frame) => Numerator <= 0 || Denominator <= 0
        ? throw new InvalidOperationException("The frame rate is not initialized.")
        : new TimelineTime(Denominator, Numerator).Scale(frame, 1);
}
