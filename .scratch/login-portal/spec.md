# PBI #3: Login Portal – Show Different Portal Based on Credentials

Status: ready-for-agent

## Problem Statement

A User who signs in should only see the features and information that apply to them. Today the application has no sign-in at all: anyone can see every page, and there is no notion of a Role or a Portal. An Admin and a Standard User have nowhere separate to go, and nothing on the server stops a User from opening pages meant for another Role.

## Solution

Users sign in with a username and password. The server checks the credentials, reads the User's single Role and sends them to the Dashboard of their Portal: the Admin Portal for Admin, the User Portal for Standard. Each Portal is protected on the server, so a User who asks for a Portal their Role does not allow is sent back to their own Portal with an "Access denied." message, and the attempt is logged. A User with valid credentials but no Role is told to contact an administrator and is not signed in. A signed-in User who returns to the login page goes straight to their Dashboard, and signing out ends the session.

## User Stories

1. As an Admin, I want to be taken to the Admin Portal Dashboard after I sign in, so that I start where my work is.
2. As a Standard User, I want to be taken to the User Portal Dashboard after I sign in, so that I only see what applies to me.
3. As a User, I want to sign in with my username and password, so that the application knows who I am.
4. As a User, I want my username to match regardless of letter case, so that typing "Alice" or "alice" both work.
5. As a User who mistypes my username or password, I want to stay on the login page and see "Invalid username or password.", so that I know to try again.
6. As a User who mistypes my credentials, I want no Portal to load, so that nothing is shown to someone who is not signed in.
7. As a User, I want the failed-login message to be the same whether my username or my password was wrong, so that attackers cannot learn which usernames exist.
8. As a User, I want an unknown username to take about as long to reject as a wrong password, so that response timing does not reveal which usernames exist.
9. As a User whose account has no Role, I want to see "Your account does not have a role assigned. Please contact an administrator." when I sign in, so that I know what to do next.
10. As a User whose account has no Role, I want no session to be started, so that I am not left half signed in with access to nothing.
11. As a Standard User, I want to be redirected to my own Dashboard with an "Access denied." banner when I open an Admin Portal URL directly, so that I understand why I didn't get that page.
12. As an Admin, I want to be redirected to my own Dashboard with an "Access denied." banner when I open a User Portal URL, so that each Portal stays dedicated to one Role.
13. As a product owner, I want Portal access checked on the server, not only by hiding links, so that typing a URL cannot get around it.
14. As a developer, I want every page added under a Portal later to be protected automatically, so that nobody can forget to protect a new page.
15. As a visitor who is not signed in, I want to be sent to the login page when I open any Portal URL, so that I can sign in first.
16. As a visitor who opened a page in my own Portal before signing in, I want to land on that page after signing in, so that I don't have to find it again.
17. As a visitor who opened a page in another Role's Portal (or an outside link) before signing in, I want to land on my own Dashboard after signing in, so that the return link can't be used to send me somewhere I shouldn't go.
18. As a signed-in User, I want to go straight to my Dashboard when I open the login page, so that I don't have to sign in again.
19. As a signed-in User, I want to go straight to my Dashboard when I open the home page, so that the app takes me where I belong.
20. As a visitor who is not signed in, I want the home page to show me the login page, so that I know where to start.
21. As a signed-in User, I want my session to last while my browser stays open, so that I am not asked to sign in on every page.
22. As a User, I want my session to end after 30 minutes of inactivity, so that an unattended browser does not stay signed in forever.
23. As a User, I want my session to end when I close the browser, so that the next person on a shared computer is not signed in as me.
24. As a signed-in User, I want a "Log out" button in the header, so that I can end my session at any time.
25. As a User who logs out, I want to be returned to the login page, so that I can see I am signed out.
26. As a User who logs out, I want Portal URLs to send me to the login page afterward, so that my session really is over.
27. As a security reviewer, I want every Access denied event logged with the username, Role, requested path and time, so that unauthorized attempts can be investigated.
28. As a security reviewer, I want failed logins logged with the username tried (never the password), so that guessing attempts are visible.
29. As a security reviewer, I want sign-ins by Users with no Role logged, so that administrators can find accounts that need a Role.
30. As a QA tester, I want an Admin, a Standard User and a User with no Role to exist in the Development environment, so that I can check every acceptance criterion without a registration feature.
31. As a QA tester, I want each Dashboard to greet me and show my Role, so that I can confirm which Portal I landed in.
32. As a developer, I want the rule that picks a Portal from a Role to live in one small unit with no dependencies, so that it is unit-tested and reused by both sign-in and access checks.

## Implementation Decisions

- **Authentication approach** (ADR-0001): cookie authentication over our own User store, not ASP.NET Core Identity. Passwords are hashed and checked with Identity's standalone password hasher.
- **User entity**: username, normalized username (lowercase, with a unique index), password hash and a nullable Role. Persisted with EF Core on SQLite. The schema is managed with EF Core migrations.
- **Role**: a fixed enumeration of two values, Admin and Standard. "No Role" is a null value, not a third enum member.
- **Portal selection module**: a pure module with two operations:
  - given a Role (or none), return the destination: Admin Portal, User Portal or no Portal;
  - given a Role and a Portal, say whether that Role may open that Portal.
  Portals are strict: each Role may open only its own Portal. Sign-in, the login page's "already signed in" redirect, the home page redirect and the Access denied handler all use this module and do not repeat the rule.
- **Sign-in flow**: look up the User by normalized username. If they don't exist, run a hash check against a fixed dummy hash so the timing matches, then fail. If the password is wrong, fail with the same message. If the password is right but there is no Role, show the no-role message, log it and do not issue a cookie. Otherwise issue the cookie with the username and Role as claims and redirect.
- **Post-login redirect**: honour a return URL only if it is a local URL inside the signed-in User's own Portal. Otherwise go to that Portal's Dashboard.
- **Routes**: login, logout (POST only, with antiforgery) and access denied live under an account area. The Admin Portal lives at `/Admin` and the User Portal at `/User`; each folder's index page is its Dashboard. The home page redirects to the Dashboard when signed in and to the login page otherwise.
- **Authorization**: two named policies, one requiring the Admin Role and one requiring the Standard Role, applied to the whole Portal folders through Razor Pages folder conventions so that new pages are covered automatically.
- **Access denied handling**: the cookie scheme's access-denied path points to one handler. It logs a warning (username, Role, requested path, time), sets a one-time "Access denied." message and redirects to the User's own Dashboard, which shows the message as a banner. This handler is the only place Access denied is logged.
- **Session**: a session cookie with no persistent expiry and a 30-minute sliding expiration. There is no "Remember me". The Role is read only at sign-in and is not checked again during the session; see ADR-0001's consequences.
- **Exact user-facing strings**:
  - "Invalid username or password."
  - "Your account does not have a role assigned. Please contact an administrator."
  - "Access denied."
- **Logging**: standard `ILogger`. Access denied and no-role sign-ins are warnings. Failed logins record the username only. No audit table.
- **Development seeding**: at startup in Development, apply migrations, then seed one Admin, one Standard User and one User with no Role if they are missing. Their passwords come from Development configuration.
- **Dashboards**: placeholder pages that greet the User and show their Role, plus the Access denied banner when it is set.
- **Header**: shows a "Log out" button when signed in.

## Testing Decisions

- Good tests check only behaviour visible from outside: HTTP status codes, redirect locations, rendered message text, whether an auth cookie is present and what gets logged. They do not mock internal collaborators or check how the code is structured.
- **Seam 1, primary: the whole app over HTTP.** In-memory tests with `WebApplicationFactory` against a throwaway SQLite database seeded with test Users, using a client that keeps cookies. They cover:
  - Admin sign-in redirects to the Admin Portal Dashboard; Standard sign-in redirects to the User Portal Dashboard.
  - Wrong password and unknown username both stay on the login page with "Invalid username or password." and set no auth cookie.
  - A no-role sign-in shows the contact-an-administrator message and sets no auth cookie.
  - A Standard User requesting the Admin Portal is redirected to the User Portal with "Access denied." shown, and a warning is logged. An Admin requesting the User Portal behaves the same way in reverse.
  - A visitor who is not signed in and requests a Portal URL is redirected to login. A return URL inside their own Portal is honoured; one for another Portal, or an outside URL, is ignored.
  - A signed-in User requesting the login page or the home page is redirected to their Dashboard.
  - After logout, Portal URLs redirect to login.
  - Username matching ignores letter case.
- **Seam 2: the Portal selection module.** Plain unit tests covering every Role and the no-Role case, for both operations. This seam exists because the Definition of Done requires unit tests for the logic that picks a Portal.
- Everything else (user store, password check, cookie setup, logging) is tested only through Seam 1. No mocks, and no repository interfaces added just for testing.
- **Test project**: xUnit, in a tests project referenced from a new solution file alongside the web project.
- **Prior art**: none. The repo has no tests yet, so this PBI sets the pattern.

## Out of Scope

- User registration.
- Role management (assigning, changing or removing Roles) and checking the Role again during a session.
- Account lockout and rate-limiting of failed logins.
- Password reset, two-factor authentication and "Remember me".
- Real Dashboard content beyond the placeholder greeting.
- An Admin opening the User Portal (Admin is not a superset of Standard).
- A persisted audit log; `ILogger` is enough for now.

## Further Notes

- Vocabulary follows `GLOSSARY.md`: User, Role (Admin / Standard), Portal (Admin Portal / User Portal), Dashboard, Access denied. "Standard User" means only a User whose Role is Standard.
- ADR-0001 records the authentication approach and the stale-Role-during-session trade-off. The PBI that adds Role management must add a check against the stored User on each request.
- Logging out ends the session and returns the User to the login page.
