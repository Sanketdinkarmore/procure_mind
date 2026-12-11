using System.Text.Json;

namespace ProcureMind.Domain.Common;

/// <summary>
/// Maps enum values to the wire names used by the API and database
/// (e.g. <c>PendingApproval</c> becomes <c>PENDING_APPROVAL</c>).
/// </summary>
public static class EnumWire
{
    public static string ToWire<TEnum>(TEnum value) where TEnum : struct, Enum
        => JsonNamingPolicy.SnakeCaseUpper.ConvertName(value.ToString())!;

    public static TEnum FromWire<TEnum>(string value) where TEnum : struct, Enum
    {
        var name = string.Concat(value
            .Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant()));

        return Enum.Parse<TEnum>(name, ignoreCase: true);
    }
}
