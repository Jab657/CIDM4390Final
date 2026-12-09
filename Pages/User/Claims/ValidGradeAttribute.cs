using System.ComponentModel.DataAnnotations;
using CIDM4390Final.Models;

namespace CIDM4390Final.Pages.UserPortal.Claims;

/// <summary>
/// Validates that a non-empty grade string is one of <see cref="CourseCharge.ValidGrades"/>.
/// Blank values pass so a Draft may be saved part-filled; Submit checks for presence separately.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ValidGradeAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is not string text || string.IsNullOrWhiteSpace(text))
        {
            return ValidationResult.Success;
        }

        return CourseCharge.IsValidGrade(text)
            ? ValidationResult.Success
            : new ValidationResult(FormatErrorMessage(context.DisplayName), [context.MemberName!]);
    }
}
