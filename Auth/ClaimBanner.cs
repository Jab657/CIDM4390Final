using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace CIDM4390Final.Auth;

/// <summary>A one-time confirmation about a Claim (such as "Draft TR-1045 saved."), carried in TempData to the Dashboard.</summary>
public static class ClaimBanner
{
    private const string Key = nameof(ClaimBanner);

    /// <summary>Sets the message for the next page that asks for it.</summary>
    public static void Show(ITempDataDictionary tempData, string message) => tempData[Key] = message;

    /// <summary>The message if it was set, or <c>null</c>. Reading it clears it, so it shows only once.</summary>
    public static string? Take(ITempDataDictionary tempData) => tempData[Key] as string;
}
