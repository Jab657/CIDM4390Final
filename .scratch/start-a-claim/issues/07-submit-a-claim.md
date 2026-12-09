# 07: Submit a Claim

**What to build:** An Employee submits a finished Claim. The form gains a **Submit** button next to Save draft, and Submit saves and attaches files exactly as Save draft does, then submits.

Submit-only checks are shown inline next to the field: institution, term name, both dates and work purpose are required, and every course needs a name and tuition paid above zero. Rule failures appear in a summary at the top of the form:
- the term has not ended yet
- more than 60 days have passed since the term ended
- a Proof of payment or a Completion record is missing
- an expense is already on another of the Employee's Claims for the same term
- the Employee is not eligible (not active, not full-time, or fewer than 90 days of service when the term started)
- the employee profile is incomplete: "Your employee profile is incomplete — contact HR Benefits."

A failed Submit keeps everything as a Draft, documents included, and the next post updates that same Draft. A successful Submit sends the Claim for manager review and returns the Employee to the Dashboard. The Dashboard shows "Claim TR-#### submitted — awaiting manager review", and the Claim appears in the history as Pending. A submitted Claim can no longer be opened in the edit form.

**Blocked by:** 04, 05, 06

**Status:** done

- [x] The form has a Submit button alongside Save draft
- [x] Each missing required field gives an inline error on Submit, and the Draft is kept
- [x] A course with no name, or with tuition paid of zero, gives an inline error on Submit
- [x] Submitting before the term ends shows a clear message in the summary
- [x] Submitting more than 60 days after the term ended shows a clear message in the summary
- [x] Submitting without a Proof of payment or without a Completion record shows a clear message naming what is missing
- [x] Submitting an expense already on another of the Employee's Claims for the same term shows a clear message
- [x] An ineligible Employee sees a clear message explaining the rule
- [x] An Employee with an incomplete profile can Save draft but sees "Your employee profile is incomplete — contact HR Benefits." on Submit
- [x] After a failed Submit, the entered data and attached documents are still there, and resubmitting does not create a second Claim
- [x] A successful Submit redirects to the Dashboard with "Claim TR-#### submitted — awaiting manager review"
- [x] The submitted Claim appears in the history as Pending
- [x] The submitted Claim's edit form returns not found
- [x] HTTP integration tests cover each of these, using the fixed clock to put the date inside or outside the submission window

Spec: `.scratch/start-a-claim/spec.md`
