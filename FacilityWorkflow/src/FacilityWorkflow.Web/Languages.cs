using System.Globalization;
using FacilityWorkflow.Core;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Localization;

/// <summary>Marker type for Resources/Text.resx and Resources/Text.it.resx.</summary>
public sealed class Text;

public static class Languages
{
    private static readonly string[] Cultures = ["en-US", "it-IT"];

    public static RequestLocalizationOptions Options => new RequestLocalizationOptions()
        .SetDefaultCulture(Cultures[0]).AddSupportedCultures(Cultures).AddSupportedUICultures(Cultures);

    public static string Current => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    /// <summary>Stores the choice in a cookie. The page then reloads, because a Blazor circuit keeps one culture.</summary>
    public static IResult Switch(string culture, string? returnUrl, HttpContext context)
    {
        if (!Cultures.Contains(culture)) return Results.BadRequest();
        context.Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions { MaxAge = TimeSpan.FromDays(365), IsEssential = true, SameSite = SameSiteMode.Lax });
        return Results.LocalRedirect(returnUrl is ['/', ..] and not ['/', '/' or '\\', ..] ? returnUrl : "/");
    }

    /// <summary>yes, no, pass and fail are stored as keys and shown in the current language.</summary>
    public static string Condition(this IStringLocalizer<Text> text, string? condition) =>
        condition is not null && Conditions.Known.Contains(condition) ? text["Condition_" + condition] : condition ?? "";

    public static string? ParseCondition(this IStringLocalizer<Text> text, string? shown)
    {
        shown = shown?.Trim();
        return string.IsNullOrEmpty(shown) ? null
            : Conditions.Known.FirstOrDefault(k => string.Equals(shown, text["Condition_" + k], StringComparison.OrdinalIgnoreCase)
                                                   || string.Equals(shown, k, StringComparison.OrdinalIgnoreCase)) ?? shown;
    }
}
