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

    /// <summary>The most courses one Claim can list. The Claim store enforces the same limit.</summary>
    public const int MaxCourses = TuitionClaim.MaxCourses;

    [MaxLength(MaxCourses, ErrorMessage = TuitionClaim.TooManyCoursesMessage)]
    public List<CourseForm> Courses { get; set; } = [new()];

    /// <summary>Proof of payment files chosen for upload. They are attached when the Draft is saved, and are never shown again.</summary>
    [Display(Name = "Proof of payment")]
    public List<IFormFile> PaymentFiles { get; set; } = [];

    /// <summary>Completion record files chosen for upload. They are attached when the Draft is saved, and are never shown again.</summary>
    [Display(Name = "Completion record")]
    public List<IFormFile> CompletionFiles { get; set; } = [];

    /// <summary>Each upload field with the document type its files are attached as.</summary>
    public IEnumerable<(string Kind, string Field, List<IFormFile> Files)> Uploads =>
    [
        (ClaimDocument.ProofOfPayment, nameof(PaymentFiles), PaymentFiles),
        (ClaimDocument.CompletionRecord, nameof(CompletionFiles), CompletionFiles),
    ];

    /// <summary>The value of the button that removes the attached document <paramref name="documentId"/>.</summary>
    public static string RemoveDocumentAction(string documentId) => $"{RemoveDocumentPrefix}{documentId}";

    /// <summary>The document <paramref name="action"/> asks to remove, or <c>null</c> when it is not a remove-document button.</summary>
    public static string? DocumentToRemove(string? action) =>
        action?.StartsWith(RemoveDocumentPrefix, StringComparison.Ordinal) == true
            ? action[RemoveDocumentPrefix.Length..]
            : null;

    private const string RemoveDocumentPrefix = "remove-document-";

    /// <summary>The value of the Save draft button.</summary>
    public const string SaveAction = "save";

    /// <summary>The value of the Submit button: save the Draft as Save draft does, then Submit it.</summary>
    public const string SubmitAction = "submit";

    /// <summary>Whether there is room for another course row.</summary>
    public bool CanAddCourse => Courses.Count < MaxCourses;

    /// <summary>The value of the button that adds a course row.</summary>
    public const string AddCourseAction = "add-course";

    /// <summary>The value of the button that removes course row <paramref name="index"/>.</summary>
    public static string RemoveCourseAction(int index) => $"{RemoveCoursePrefix}{index}";

    private const string RemoveCoursePrefix = "remove-course-";

    /// <summary>
    /// Adds or removes a course row when <paramref name="action"/> names one of those buttons, and says whether it did.
    /// There are never more than <see cref="MaxCourses"/> rows, nor fewer than one.
    /// </summary>
    public bool ApplyRowAction(string? action)
    {
        if (action == AddCourseAction)
        {
            if (CanAddCourse)
            {
                Courses.Add(new());
            }
            return true;
        }

        if (action?.StartsWith(RemoveCoursePrefix, StringComparison.Ordinal) == true)
        {
            if (int.TryParse(action.AsSpan(RemoveCoursePrefix.Length), out var index) &&
                index >= 0 && index < Courses.Count)
            {
                Courses.RemoveAt(index);
            }
            if (Courses.Count == 0)
            {
                Courses.Add(new());
            }
            return true;
        }

        return false;
    }

    /// <summary>
    /// The fields Submit needs that are missing or not filled in enough, each with why, keyed by the field's name
    /// within the form (such as <c>Courses[0].CourseName</c>). Save draft does not check these. Blank course rows are
    /// ignored, but a Claim must list at least one course, so with none the first row is asked for.
    /// </summary>
    public IEnumerable<(string Field, string Message)> SubmitErrors()
    {
        if (string.IsNullOrWhiteSpace(Institution)) yield return (nameof(Institution), "Enter the institution.");
        if (string.IsNullOrWhiteSpace(TermName)) yield return (nameof(TermName), "Enter the term name.");
        if (TermStart is null) yield return (nameof(TermStart), "Enter the term start date.");
        if (TermEnd is null) yield return (nameof(TermEnd), "Enter the term end date.");
        if (string.IsNullOrWhiteSpace(WorkPurpose)) yield return (nameof(WorkPurpose), "Explain how the coursework relates to your job.");

        var listed = Courses.Index().Where(row => !row.Item.IsBlank).ToList();
        // With no course listed, ask for one on the first row, as if it were filled in but empty.
        var toCheck = listed.Count > 0 ? listed : [(0, new CourseForm())];
        foreach (var (index, course) in toCheck)
        {
            var row = $"{nameof(Courses)}[{index}]";
            if (string.IsNullOrWhiteSpace(course.CourseName))
            {
                yield return ($"{row}.{nameof(CourseForm.CourseName)}", "Enter the course name.");
            }
            if (string.IsNullOrWhiteSpace(course.Grade))
            {
                yield return ($"{row}.{nameof(CourseForm.Grade)}", "Select a grade.");
            }
            if (course.TuitionPaid is not > 0)
            {
                yield return ($"{row}.{nameof(CourseForm.TuitionPaid)}", "Tuition paid must be more than zero.");
            }
        }
    }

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

    [Display(Name = "Grade")]
    [ValidGrade(ErrorMessage = "Select a valid grade (A through F, Pass, or Fail).")]
    public string? Grade { get; set; }

    [Display(Name = "Tuition paid")]
    [Range(typeof(decimal), "0", NoUpperLimit, ErrorMessage = "Tuition paid cannot be negative.")]
    public decimal? TuitionPaid { get; set; }

    [Display(Name = "Mandatory fees")]
    [Range(typeof(decimal), "0", NoUpperLimit, ErrorMessage = "Mandatory fees cannot be negative.")]
    public decimal? MandatoryFees { get; set; }

    [Display(Name = "Excluded costs")]
    [Range(typeof(decimal), "0", NoUpperLimit, ErrorMessage = "Excluded costs cannot be negative.")]
    public decimal? ExcludedCosts { get; set; }

    [Display(Name = "Scholarships and discounts")]
    [Range(typeof(decimal), "0", NoUpperLimit, ErrorMessage = "Scholarships and discounts cannot be negative.")]
    public decimal? ScholarshipsAndDiscounts { get; set; }

    public bool IsBlank =>
        string.IsNullOrWhiteSpace(CourseCode) &&
        string.IsNullOrWhiteSpace(CourseName) &&
        string.IsNullOrWhiteSpace(Grade) &&
        TuitionPaid is null &&
        MandatoryFees is null &&
        ExcludedCosts is null &&
        ScholarshipsAndDiscounts is null;

    /// <summary>A course row filled in with a saved course's values.</summary>
    public static CourseForm FromCharge(CourseCharge charge) => new()
    {
        CourseCode = charge.CourseCode,
        CourseName = charge.Title,
        Grade = string.IsNullOrWhiteSpace(charge.Grade) ? null : CourseCharge.NormalizeGrade(charge.Grade),
        TuitionPaid = charge.TuitionPaid,
        MandatoryFees = charge.MandatoryFeesPaid,
        ExcludedCosts = charge.ExcludedCosts,
        ScholarshipsAndDiscounts = charge.ScholarshipsAndDiscounts,
    };

    public CourseCharge ToCharge() => new()
    {
        CourseCode = CourseCode?.Trim() ?? "",
        Title = CourseName?.Trim() ?? "",
        Grade = CourseCharge.NormalizeGrade(Grade),
        TuitionPaid = TuitionPaid ?? 0,
        MandatoryFeesPaid = MandatoryFees ?? 0,
        ExcludedCosts = ExcludedCosts ?? 0,
        ScholarshipsAndDiscounts = ScholarshipsAndDiscounts ?? 0,
    };
}
