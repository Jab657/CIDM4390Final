using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace CIDM4390Final.Auth;

/// <summary>The one-time "Access denied." message, carried in TempData to the Dashboard that shows it.</summary>
public static class AccessDeniedBanner
{
    public const string Message = "Access denied.";

    private const string Key = nameof(AccessDeniedBanner);

    /// <summary>Sets the message for the next page that asks for it.</summary>
    public static void Show(ITempDataDictionary tempData) => tempData[Key] = Message;

    /// <summary>The message if it was set, or <c>null</c>. Reading it clears it, so it shows only once.</summary>
    public static string? Take(ITempDataDictionary tempData) => tempData[Key] as string;
}
