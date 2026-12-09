# 02: Start a Claim and save a Draft

**What to build:** The tracer bullet. An Employee on the User Portal Dashboard follows "Start a claim" to a new Claim form showing their name and employee ID. They enter the institution, the term name, term start and end, how the coursework relates to their job, and one course (optional code, name, tuition paid, mandatory fees, scholarships and discounts), then choose **Save draft**. The Claim is saved as a Draft with a new Reference, filed under the signed-in Employee (never under an employee ID taken from the form), and it appears in their history marked Draft. Saving a Draft does not require every field. Checks that always apply are shown inline next to the field: amounts must not be negative, and term end must not be before term start when both are given. Access follows the existing Portal rules.

**Blocked by:** 01

**Status:** ready-for-agent

- [x] The Dashboard shows a "Start a claim" link that opens the new Claim form
- [x] The form shows the Employee's name and employee ID
- [x] Save draft with only some fields filled creates a Draft with a unique Reference (TR-####)
- [x] The new Draft appears in the Employee's history with the Draft status
- [x] The Draft is filed under the signed-in Employee, whatever the posted form contains
- [x] A negative amount, or a term end before the term start, gives an inline error and saves nothing
- [x] Field rules are also checked in the browser before the form is sent
- [x] An Admin who opens the form is sent to the Admin Portal with "Access denied."
- [x] Someone signed out is sent to the login page and returned to the form after signing in
- [x] A Standard User with no employee record sees a message on the Dashboard explaining why they can't start a Claim, instead of being sent to the login page, and cannot use the form
- [x] HTTP integration tests cover each of these

Spec: `.scratch/start-a-claim/spec.md`
