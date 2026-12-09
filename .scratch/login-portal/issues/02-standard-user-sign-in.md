# 02: A Standard User signs in and lands on the User Portal Dashboard

**What to build:** The first complete path through the app. A Standard User enters their username and password on the login page, clicks "Log In", and lands on the User Portal Dashboard. The Dashboard greets them and shows their Role. This brings in:
- the User record (username, a unique lowercase copy of it, password hash, a Role that can be empty), stored with EF Core on SQLite through a first migration
- the Role enum (Admin, Standard)
- cookie login (ADR-0001), with passwords checked by the standalone password hasher
- the portal-choosing module (Role or none → Admin Portal / User Portal / no Portal, and whether a Role may open a Portal)
- the Standard policy applied to the whole User Portal folder

In Development, startup applies migrations and adds a Standard test account if it's missing, with its password taken from Development configuration. See `.scratch/login-portal/spec.md`.

**Blocked by:** 01 (Set up a test project for running the app in memory)

**Status:** ready-for-agent

- [x] Signing in with valid Standard credentials redirects to the User Portal Dashboard
- [x] The User Portal Dashboard greets the User and shows their Role
- [x] Usernames match regardless of letter case ("Alice" and "alice" both sign in)
- [x] The username is unique, enforced by the database
- [x] The User Portal is protected as a whole folder, so any page added under it later requires the Standard Role
- [x] The portal-choosing module has unit tests for both operations, covering Admin, Standard and no Role (Admin may open only the Admin Portal, Standard only the User Portal, no Role has no Portal)
- [x] Sign-in uses the portal-choosing module to decide where to go, without its own copy of the rule
- [x] In Development, the database is migrated and the Standard test account is added at startup
- [x] A test that runs the real app in memory covers Standard sign-in landing on the User Portal Dashboard

## Comments

- Implemented on branch `2-pbi-3-login-portal` (see commits after 6616d53). The portal-choosing module is `Domain/PortalSelection` (`PortalFor`, `MayOpen`), with paths in `Auth/PortalPaths` and policy names in `Auth/Policies`.
- Tests run in Development on purpose (the ticket 01 question): startup migrates the throwaway database and adds the Development Standard test User, which one test signs in as. Other tests add their own Users with `AppFactory.AddUserAsync`, which shares `DevelopmentData.AddUserIfMissingAsync` with startup.
- Outside Development nothing applies migrations yet, so a production deployment needs `dotnet ef database update` or a later decision.
- The Dashboard lives in `Pages/User`, whose `_ViewImports` sets the namespace `CIDM4390Final.Pages.UserPortal`. A `...Pages.User` namespace would hide the `User` entity in every other page. `Pages/Admin` (ticket 03) has no such clash.
- Interim, for later tickets: a bad password, an unknown username and a no-Role User all re-show the login page with "Invalid username or password." and no cookie. 04 adds the dummy-hash check and logging, 05 the no-Role message. The cookie still uses the 14-day default expiry, which ticket 08 must set to 30-minute sliding to match ADR-0001. When 03 adds the Admin policy, consider keeping the Role → Portal → folder → policy mapping in one place (the review flagged it as spread over four).
