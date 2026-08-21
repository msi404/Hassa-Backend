namespace Hassa_Backend.Helpers;

public static class IraqiPhoneNumber
{
    public static string? Normalize(string? phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber))
            return null;

        var value = phoneNumber.Trim()
            .Replace(" ", string.Empty)
            .Replace("-", string.Empty)
            .Replace("(", string.Empty)
            .Replace(")", string.Empty);

        if (value.StartsWith('+'))
            value = value[1..];
        if (value.StartsWith("00964", StringComparison.Ordinal))
            value = value[2..];
        else if (value.Length == 11 && value.StartsWith('0'))
            value = "964" + value[1..];
        else if (value.Length == 10 && value.StartsWith('7'))
            value = "964" + value;

        return value.Length == 13 &&
               value.StartsWith("9647", StringComparison.Ordinal) &&
               value.All(character => character is >= '0' and <= '9')
            ? value
            : null;
    }
}
