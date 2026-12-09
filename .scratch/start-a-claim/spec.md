# PBI #4: Input Info and Start a Claim

Status: ready-for-agent

## Problem Statement

An Employee who has finished a term of coursework has no way to ask for reimbursement. The User Portal shows the Employee's existing Claims (PBI #1), but there is nowhere to start a new one, enter the courses and costs, or attach Proof of payment and a Completion record. The Claim rules (submission window, eligibility, duplicate expenses) already exist behind the scenes, but no Employee can reach them. The employee data those rules depend on (hire date, active and full-time status) is also not recorded anywhere a new Claim could get it from.

## Solution

From the User Portal Dashboard, an Employee opens a new Claim form. They enter the institution, the term, the dates the term ran, how the coursework relates to their job, and one to four courses with what they paid. They attach at least one Proof of payment and at least one Completion record. They can **Save draft** to finish later, or **Submit**. Field problems appear next to the field. Rule problems such as a missed deadline, a duplicate expense or failed eligibility appear in a summary at the top of the form. A failed Submit never loses work: the Draft and its documents are kept. A successful Submit returns the Employee to the Dashboard with a confirmation naming the Claim's Reference, and the Claim appears in their history as Pending (awaiting manager review). A Draft in the history opens the same form so the Employee can finish it.

## User Stories

1. As an Employee, I want a "Start a claim" link on my User Portal Dashboard, so that I can begin a reimbursement request from where I land after signing in.
2. As an Employee, I want the new Claim form to show my name and employee ID, so that I know the Claim will be filed under me.
3. As an Employee, I want to enter the institution I attended, so that reviewers know where I studied.
4. As an Employee, I want to enter the term name (for example "Fall 2026"), so that the Claim is tied to one academic term.
5. As an Employee, I want to enter the term's start and end dates, so that the submission window and eligibility can be checked.
6. As an Employee, I want to be told inline if the term end date is before the start date, so that I can correct it right away.
7. As an Employee, I want to explain how the coursework relates to my job, so that my manager can judge whether it qualifies.
8. As an Employee, I want to add a course with an optional course code, a course name, the tuition paid, the mandatory fees paid and any scholarships or discounts, so that the reimbursable amount is accurate.
9. As an Employee, I want to add up to four courses to one Claim, so that I can claim a whole term at once.
10. As an Employee, I want the "Add course" control to disappear once I have four courses, so that I am not invited to do something that will fail.
11. As an Employee, I want to remove a course row I added by mistake, so that the Claim lists only what I took.
12. As an Employee, I want amounts I leave blank (fees, scholarships) to count as zero, so that I don't have to type zeros.
13. As an Employee, I want to be told inline if any amount is negative, so that I don't save nonsense.
14. As an Employee, I want to be told inline if a course has no name or its tuition paid is not greater than zero when I Submit, so that every course on the Claim is complete.
15. As an Employee, I want to attach one or more Proof of payment documents, so that reviewers can see what I paid.
16. As an Employee, I want to attach one or more Completion records, so that reviewers can see I finished the courses and what grades I earned.
17. As an Employee, I want the form to say which file types (PDF, JPG, PNG) and sizes (under 10 MB) are accepted, so that I know before I try.
18. As an Employee, I want a clear inline error when a file is the wrong type, so that I can convert it and try again.
19. As an Employee, I want a clear inline error when a file is too large, so that I can shrink it and try again.
20. As an Employee, I want a clear error when I try to attach more than five documents of one type, so that I understand the limit.
21. As an Employee, I want to see the documents already attached to my Draft, so that I know what reviewers will receive.
22. As an Employee, I want to remove a document from my Draft, so that a wrong upload doesn't stay on my Claim.
23. As an Employee, I want to Save draft without filling in every field, so that I can collect my receipts and come back later.
24. As an Employee, I want a saved Draft to get a Reference, so that I can refer to it before it is submitted.
25. As an Employee, I want my Drafts to appear in my history marked as Draft, so that I can find them again.
26. As an Employee, I want to open a Draft from my history and continue editing it, so that I can finish and Submit it.
27. As an Employee, I want to Submit my Claim when it is complete, so that it goes to my manager for review.
28. As an Employee, I want Submit to fail with a clear message if I try before the term has ended, so that I know when I can come back.
29. As an Employee, I want Submit to fail with a clear message if more than 60 days have passed since the term ended, so that I understand why the Claim can't go through.
30. As an Employee, I want Submit to fail with a clear message if I am missing a Proof of payment or a Completion record, so that I know exactly what to add.
31. As an Employee, I want Submit to fail with a clear message if a course on this Claim is already on another Claim of mine for the same term, so that I don't claim the same expense twice.
32. As an Employee, I want Submit to fail with a clear message if I am not eligible (not active, not full-time, or fewer than 90 days of service when the term started), so that I understand the rule.
33. As an Employee whose employee profile is incomplete, I want to still Save draft but be told "Your employee profile is incomplete — contact HR Benefits." when I Submit, so that I can record my Claim while HR fixes my record.
34. As an Employee, I want my entries and attached documents kept when Submit fails, so that I don't have to start over.
35. As an Employee, I want rule failures shown in a summary at the top of the form, so that problems not tied to one field are still obvious.
36. As an Employee, I want field errors shown next to the field they belong to, so that I can find and fix them quickly.
37. As an Employee, I want field errors shown before the form is even sent when possible, so that I get feedback right away.
38. As an Employee, I want to be returned to my Dashboard after a successful Submit with the message "Claim TR-#### submitted — awaiting manager review", so that I know it worked and have the Reference.
39. As an Employee, I want the submitted Claim to appear in my history as Pending straight away, so that I can follow its progress (PBI #1).
40. As an Employee, I want a submitted Claim to no longer be editable from the new Claim form, so that what my manager reviews doesn't change under them.
41. As an Employee, I want to be unable to open or change another Employee's Draft, even by guessing its address, so that my Claims stay private.
42. As a Standard User who is not linked to an employee record, I want my Dashboard to explain why I can't start a Claim, instead of being sent back to the login page, so that I know whom to ask.
43. As an Admin, I want to be sent to my own Portal with "Access denied." if I open the new Claim form, so that Portal boundaries stay consistent.
44. As someone who is not signed in, I want to be sent to the login page and returned to the new Claim form after signing in, so that a bookmarked link still works.
45. As HR Benefits, I want every Claim to carry the Employee's hire date, department, manager, and active and full-time status as they were when the Claim was started, so that the eligibility checks use real data.
46. As a developer, I want the development users to have complete employee profiles, so that I can try the whole flow locally.

## Implementation Decisions

- **Vocabulary.** The new glossary terms are used throughout: Employee, Claim, Reference, Draft, Submit, Proof of payment, Completion record. The portal is still the **User Portal**. Being an Employee means being a Standard User with a linked employee record.
- **Claims are reimbursement after completion.** The existing Claim rules stay as they are: Submit only after the term ends, within 60 days, with at least one Proof of payment and one Completion record. "Enrollment proof" in the PBI is not a document type.
- **No new status.** Submit moves a Draft to the existing "submitted to manager" status, which the history already shows as Pending. "Submitted" in the PBI refers to the act of submitting, not to a status.
- **Reference is the visible identifier.** The Employee sees the Reference (TR-####) in the confirmation and the history. The internal identifier appears only in addresses and storage.
- **Pages.** There are two new pages in the User Portal, both under its existing Standard-only authorization policy:
  - A page to create a Claim.
  - A page to edit a Draft by its internal identifier.

  They may share one page model and view. The edit page refuses (not found) any Claim that is not a Draft or that belongs to another Employee. The Dashboard gets a "Start a claim" link and shows the Submit confirmation banner, carried across the redirect. Draft rows in the history link to the edit page.
- **One form, two actions.** The form posts multipart data with either **Save draft** or **Submit**:
  - **Save draft**: the page saves the Draft, then attaches any uploaded files.
  - **Submit**: the page saves and attaches in the same way, then calls Submit. If Submit fails, the page shows the form again with the Draft's identifier, so the next post updates the same Draft and does not create a new one.
- **Validation rules, in two layers.**
  - *Always (Draft and Submit):* every amount ≥ 0, at most four courses, and term end ≥ term start when both are entered.
  - *Submit only:* institution, term name, both dates and work purpose are required. Every course needs a name and tuition paid > 0. At least one Proof of payment and one Completion record are required.
  - Field-level rules are shown next to the field, using data annotations, client-side validation and server-side model state.
  - Rule failures from the Claim store (window, duplicate, eligibility, incomplete profile) appear in the validation summary at the top of the form.
- **Form fields.** Institution (stored as the Claim's school), term name, term start, term end, work purpose, and 1–4 course rows (course code optional, course name, tuition paid, mandatory fees, scholarships and discounts). Excluded costs are not on the form and stay zero.
- **Claim store changes.**
  - Enforce a maximum of four courses when saving.
  - Enforce a maximum of five documents per document type per Claim.
  - Add an operation that removes a document from a Draft and deletes its stored file. It refuses any Claim that is not a Draft.
  - Check an incomplete employee profile on Submit, with the message given in user story 33.
  - Take the data folder from configuration, defaulting to the app's data folder as now.
  - Get "now" from an injected `TimeProvider` (registered with the app as the system clock) instead of reading the system clock directly.
  - Existing file rules are unchanged: PDF, JPG or PNG, under 10 MB.
- **Employee profile on the User.**
  - The User's employee profile gains five fields: hire date, active, full-time, department and manager name. Hire date is optional, so a profile can be incomplete.
  - A new database migration adds them.
  - The development data gives the development users complete profiles.
  - When a Claim is created, the Employee's profile and name are copied onto it, using the existing Claim fields for those values.
  - The page reads the profile from the database for the signed-in User. It does not add more cookie claims.
- **Ownership.** A new Claim's employee identifier always comes from the signed-in User. It is never taken from posted form data.
- **Standard User with no employee record.** The Dashboard shows an explanatory message instead of redirecting to the login page. The new Claim pages show the same message or refuse the request.

## Testing Decisions

- **What makes a good test here:** tests check only what an Employee or other User can observe over HTTP: status codes, redirect locations, the text of the returned page (errors, banner, Reference, history rows), and whether a document can be downloaded afterwards. Tests never reach into store internals or inspect the JSON file.
- **Primary approach: the real app over HTTP**, using the existing in-memory test host and cookie client (sign in, load the form, post multipart with files, follow the redirect to the Dashboard, check the page). Every acceptance criterion is covered this way.
- **Changes to the test host:**
  - Point the Claim store's data folder at a throwaway temporary folder for each test class, deleted on dispose, so tests never touch the real development claim data and test classes are isolated.
  - Replace the registered `TimeProvider` with a fixed clock, so tests of the submission window are deterministic. Tests can set a date inside or outside the 60-day window.
- **Posting forms:** tests need the anti-forgery token from the rendered form. Reuse whatever approach the existing sign-in helpers use, and add a small helper for multipart posts with files.
- **Scenarios to cover:**
  - Opening the form: Employee; Admin (Access denied); no employee record; signed out (return URL).
  - Save draft with partial data, and the Draft appears in the history.
  - Reopening and finishing a Draft.
  - Successful Submit: banner with the Reference, and Pending in the history.
  - Each Submit-only field error.
  - The fifth course refused.
  - A wrong file type, an oversized file, and a sixth document of one type.
  - A missing document type on Submit.
  - Before the term ends, and after the 60-day window.
  - A duplicate expense.
  - Eligibility failure, and an incomplete profile.
  - A failed Submit keeps the data and the documents.
  - Removing a document from a Draft.
  - The edit page refuses a submitted Claim and another Employee's Draft.
- **Prior art:** the existing HTTP integration tests for the User Portal and the sign-in tests, with the existing test host and sign-in helpers. All new tests go in the test project under `tests/`.
- **Direct store test** only for the new document-removal operation, and only if checking that the file is deleted proves awkward over HTTP.

## Out of Scope

- Editing and resubmitting **returned** Claims (returned by a manager or by HR Benefits).
- Deleting or discarding a Draft entirely.
- Any screen for viewing or editing an employee profile. Profile data comes from development data only in this PBI.
- Claiming at enrollment, or an "enrollment proof" document type.
- Manager and HR Benefits review, approval and payment flows. These exist in the store but are not touched here.
- Changes to how the history labels statuses.
- The orphaned test project at the repository root, which is not in the solution. It should be raised as its own task.

## Further Notes

- The PBI's example fields map onto existing Claim fields: "course name" → course name, "institution" → school, "term dates" → term start and end, "cost" → tuition paid, mandatory fees and scholarships, "supporting documents" → Proof of payment and Completion record.
- ADR 0002 records that Claims are reimbursement after completion, not at enrollment, because the PBI's wording ("enrollment proof") will lead future readers to expect the opposite.
- The development claim data file keeps its current location by default. Only tests redirect it.
