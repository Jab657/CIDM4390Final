using System.ComponentModel.DataAnnotations;
using CIDM4390Final.Models;

namespace CIDM4390Final.Pages.UserPortal.Claims;

/// <summary>
/// The fields of the Claim form, with the rules that apply whenever it is saved (Draft or Submit).
/// Everything is optional here: a Draft may be saved part-filled.
/// </summary>
public sealed class ClaimForm
{
    [Display(Name = "Institution")]
    [StringLength(200)]
    public string? Institution { get; set; }

    [Display(Name = "Term name")]
    [StringLength(100)]
    public string? TermName { get; set; }

    [Display(Name = "Term start")]
    [DataType(DataType.Date)]
    public DateOnly? TermStart { get; set; }

    [Display(Name = "Term end")]
    [DataType(DataType.Date)]
    [NotBefore(nameof(TermStart), ErrorMessage = "Term end cannot be before term start.")]
    public DateOnly? TermEnd { get; set; }

    [Display(Name = "How the coursework relates to your job")]
    [StringLength(2000)]
    public string? WorkPurpose { get; set; }

    public List<CourseForm> Courses { get; set; } = [new()];

    /// <summary>The form filled in with a saved Claim's values, with one blank course row if it has no courses.</summary>
    public static ClaimForm FromClaim(TuitionClaim claim) => new()
    {
        Institution = claim.School,
        TermName = claim.AcademicTerm,
        TermStart = claim.TermStart,
        TermEnd = claim.TermEnd,
        WorkPurpose = claim.WorkPurpose,
        Courses = claim.Courses.Count == 0 ? [new()] : claim.Courses.Select(CourseForm.FromCharge).ToList(),
    };

    /// <summary>A Draft from these fields, with no Id: give it one to update an existing Draft. Blank course rows are left out; blank amounts count as zero.</summary>
    public TuitionClaim ToClaim() => new()
    {
        School = Institution?.Trim() ?? "",
        AcademicTerm = TermName?.Trim() ?? "",
        TermStart = TermStart,
        TermEnd = TermEnd,
        WorkPurpose = WorkPurpose?.Trim() ?? "",
        Courses = Courses.Where(course => !course.IsBlank).Select(course => course.ToCharge()).ToList(),
    };
}

/// <summary>One course row on the Claim form.</summary>
public sealed class CourseForm
{
    // decimal.MaxValue: [Range] needs its bounds as constants, and only the lower bound matters here.
    private const string NoUpperLimit = "79228162514264337593543950335";

    [Display(Name = "Course code")]
    [StringLength(30)]
    public string? CourseCode { get; set; }

    [Display(Name = "Course name")]
    [StringLength(200)]
    public string? CourseName { get; set; }

    [Display(Name = "Tuition paid")]
    [Range(typeof(decimal), "0", NoUpperLimit, ErrorMessage = "Tuition paid cannot be negative.")]
    public decimal? TuitionPaid { get; set; }

    [Display(Name = "Mandatory fees")]
    [Range(typeof(decimal), "0", NoUpperLimit, ErrorMessage = "Mandatory fees cannot be negative.")]
    public decimal? MandatoryFees { get; set; }

    [Display(Name = "Scholarships and discounts")]
    [Range(typeof(decimal), "0", NoUpperLimit, ErrorMessage = "Scholarships and discounts cannot be negative.")]
    public decimal? ScholarshipsAndDiscounts { get; set; }

    public bool IsBlank =>
        string.IsNullOrWhiteSpace(CourseCode) &&
        string.IsNullOrWhiteSpace(CourseName) &&
        TuitionPaid is null &&
        MandatoryFees is null &&
        ScholarshipsAndDiscounts is null;

    /// <summary>A course row filled in with a saved course's values.</summary>
    public static CourseForm FromCharge(CourseCharge charge) => new()
    {
        CourseCode = charge.CourseCode,
        CourseName = charge.Title,
        TuitionPaid = charge.TuitionPaid,
        MandatoryFees = charge.MandatoryFeesPaid,
        ScholarshipsAndDiscounts = charge.ScholarshipsAndDiscounts,
    };

    public CourseCharge ToCharge() => new()
    {
        CourseCode = CourseCode?.Trim() ?? "",
        Title = CourseName?.Trim() ?? "",
        TuitionPaid = TuitionPaid ?? 0,
        MandatoryFeesPaid = MandatoryFees ?? 0,
        ScholarshipsAndDiscounts = ScholarshipsAndDiscounts ?? 0,
    };
}
