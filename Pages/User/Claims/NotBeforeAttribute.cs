using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace CIDM4390Final.Pages.UserPortal.Claims;

/// <summary>
/// A date that must not be before another date property on the same object, when both are given.
/// Also checked in the browser by the "notbefore" adapter in <c>wwwroot/js/claim-form.js</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotBeforeAttribute(string otherProperty) : ValidationAttribute, IClientModelValidator
{
    public string OtherProperty { get; } = otherProperty;

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var other = context.ObjectType.GetProperty(OtherProperty)?.GetValue(context.ObjectInstance);
        return value is DateOnly date && other is DateOnly otherDate && date < otherDate
            ? new ValidationResult(FormatErrorMessage(context.DisplayName), [context.MemberName!])
            : ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.TryAdd("data-val", "true");
        context.Attributes.TryAdd("data-val-notbefore", FormatErrorMessage(context.ModelMetadata.GetDisplayName()));
        context.Attributes.TryAdd("data-val-notbefore-other", OtherProperty);
    }
}
