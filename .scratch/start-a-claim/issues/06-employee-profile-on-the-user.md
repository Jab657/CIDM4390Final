# 06: Employee profile on the User

**What to build:** An Employee's profile records what the eligibility rules need. The User's employee profile gains hire date (optional, so a profile can be incomplete), active, full-time, department and manager name, added by a new database migration. The development users get complete profiles. When an Employee starts a Claim, their name and these profile values are copied onto it, so later eligibility checks use real data instead of defaults.

**Blocked by:** 02

**Status:** done

- [x] A migration adds hire date, active, full-time, department and manager name to the User
- [x] Hire date is optional; the other fields have sensible defaults
- [x] The development users are seeded with complete profiles, including existing development databases
- [x] A new Claim carries the Employee's hire date, active, full-time, department and manager name as they were when it was started
- [x] The test host can add a User with a given employee profile, including an incomplete one
- [x] Tests confirm a new Claim carries the profile values, observed through the app (for example the Admin claims overview or the claim details)

Spec: `.scratch/start-a-claim/spec.md`
