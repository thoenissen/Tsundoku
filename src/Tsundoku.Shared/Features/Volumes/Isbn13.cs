namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Checks ISBN-13 numbers
/// </summary>
public static class Isbn13
{
    #region Methods

    /// <summary>
    /// Checks the length, the prefix and the check digit of an ISBN
    /// </summary>
    /// <param name="isbn">ISBN without separators</param>
    /// <returns><see langword="true"/> if the text consists of 13 digits, starts with 978 or 979 and has a matching check digit</returns>
    public static bool IsValid(string isbn)
    {
        if (isbn.Length != VolumeLimits.IsbnLength
            || isbn.All(char.IsAsciiDigit) == false)
        {
            return false;
        }

        // Other article numbers have the same length and check digit, but another prefix.
        if (isbn.StartsWith("978", StringComparison.Ordinal) == false
            && isbn.StartsWith("979", StringComparison.Ordinal) == false)
        {
            return false;
        }

        // Every second digit counts three times. The check digit completes the sum to a multiple of ten.
        var sum = isbn.Select((digit, index) => (digit - '0') * (index % 2 == 0 ? 1 : 3))
                      .Sum();

        return sum % 10 == 0;
    }

    #endregion // Methods
}