# 06: "Access denied" for the wrong Portal

**What to build:** A signed-in User who opens a URL in a Portal their Role does not allow is redirected to their own Portal's Dashboard. A one-time "Access denied." banner is shown there. This works both ways: a Standard User opening the Admin Portal, and an Admin opening the User Portal (Portals are strict). All of it goes through one access-denied handler, configured as the cookie login's access-denied path. That handler logs a warning with the username, Role, requested path and time, then redirects using the portal-choosing module. It is the only place Access denied is logged. See `.scratch/login-portal/spec.md`.

**Blocked by:** 03 (An Admin signs in and lands on the Admin Portal Dashboard)

**Status:** ready-for-agent

- [x] A signed-in Standard User requesting an Admin Portal URL is redirected to the User Portal Dashboard showing exactly "Access denied."
- [x] A signed-in Admin requesting a User Portal URL is redirected to the Admin Portal Dashboard showing exactly "Access denied."
- [x] The other Portal's page content is never sent (enforced on the server, not just hidden in the page)
- [x] The banner appears once and is gone on the next page load
- [x] Each Access denied event is logged as a warning with username, Role, requested path and time
- [x] Tests that run the real app in memory cover both directions, including that the warning is logged
