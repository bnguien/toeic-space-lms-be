using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace ToeicSpace.Identity.Infrastructure.Services.Email;

public sealed class EmailTemplateRenderer
{
    private const string VerificationTemplatePath =
        "Services/Email/Templates/EmailVerification.html";

    public Task<string> RenderVerificationEmailAsync(
        string fullName,
        string otp,
        int expirationMinutes,
        string supportEmail,
        CancellationToken cancellationToken = default)
        => RenderAsync(VerificationTemplatePath, fullName, otp, expirationMinutes, supportEmail, cancellationToken);

    public Task<string> RenderPasswordResetEmailAsync(
        string fullName, string otp, int expirationMinutes, string supportEmail,
        CancellationToken cancellationToken = default)
        => RenderAsync("Services/Email/Templates/PasswordReset.html", fullName, otp,
            expirationMinutes, supportEmail, cancellationToken);

    public Task<string> RenderPasswordChangeEmailAsync(
        string fullName, string otp, int expirationMinutes, string supportEmail,
        CancellationToken cancellationToken = default)
        => RenderAsync("Services/Email/Templates/PasswordChange.html", fullName, otp,
            expirationMinutes, supportEmail, cancellationToken);

    public async Task<string> RenderAccountActivationEmailAsync(
        string fullName, string temporaryPassword, int expirationHours, string loginUrl, string supportEmail,
        CancellationToken cancellationToken = default)
    {
        var template = await ReadTemplateAsync("Services/Email/Templates/AccountActivation.html", cancellationToken);
        return Regex.Replace(template, @"\{\{([A-Za-z]+)\}\}", match => match.Groups[1].Value switch
        {
            "FullName" => WebUtility.HtmlEncode(fullName),
            "TemporaryPassword" => WebUtility.HtmlEncode(temporaryPassword),
            "ExpirationHours" => expirationHours.ToString(CultureInfo.InvariantCulture),
            "LoginUrl" => WebUtility.HtmlEncode(loginUrl),
            "SupportEmail" => WebUtility.HtmlEncode(supportEmail),
            "CurrentYear" => DateTime.UtcNow.Year.ToString(CultureInfo.InvariantCulture),
            _ => match.Value
        });
    }

    private static Task<string> ReadTemplateAsync(string relativePath, CancellationToken cancellationToken)
        => File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, relativePath), cancellationToken);

    private static async Task<string> RenderAsync(
        string relativePath, string fullName, string otp, int expirationMinutes, string supportEmail,
        CancellationToken cancellationToken)
    {
        var template = await ReadTemplateAsync(relativePath, cancellationToken);

        return template
            .Replace(
                "{{FullName}}",
                WebUtility.HtmlEncode(fullName),
                StringComparison.Ordinal)
            .Replace(
                "{{Otp}}",
                WebUtility.HtmlEncode(otp),
                StringComparison.Ordinal)
            .Replace(
                "{{ExpirationMinutes}}",
                expirationMinutes.ToString(CultureInfo.InvariantCulture),
                StringComparison.Ordinal)
            .Replace(
                "{{SupportEmail}}",
                WebUtility.HtmlEncode(supportEmail),
                StringComparison.Ordinal)
            .Replace(
                "{{CurrentYear}}",
                DateTime.UtcNow.Year.ToString(CultureInfo.InvariantCulture),
                StringComparison.Ordinal);
    }
}
