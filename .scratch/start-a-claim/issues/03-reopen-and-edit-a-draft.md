# 03: Reopen and edit a Draft

**What to build:** An Employee can come back to a Draft. Draft rows in the history link to an edit form, filled in with what was saved. Saving again updates the same Draft and keeps its Reference. The edit form refuses (not found) any Claim that belongs to another Employee, and any Claim that is not a Draft.

**Blocked by:** 02

**Status:** ready-for-agent

- [x] Each Draft row in the history links to its edit form
- [x] The edit form shows the Draft's saved values
- [x] Save draft on the edit form updates the same Claim; no new Claim or Reference is created
- [x] Opening another Employee's Draft by its address returns not found
- [x] Opening a Claim that is not a Draft (for example one awaiting manager review) returns not found
- [x] HTTP integration tests cover each of these

Spec: `.scratch/start-a-claim/spec.md`
