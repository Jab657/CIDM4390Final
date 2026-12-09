# 04: Invalid credentials are rejected

**What to build:** A User who enters a wrong password or an unknown username stays on the login page, sees "Invalid username or password.", and no Portal loads. Both cases look the same from outside: same message, and about the same response time (an unknown username runs a password check against a fixed dummy hash). Each failed login is logged with the username tried and never the password. See `.scratch/login-portal/spec.md`.

**Blocked by:** 02 (A Standard User signs in and lands on the User Portal Dashboard)

**Status:** ready-for-agent

- [ ] A wrong password re-shows the login page with exactly "Invalid username or password."
- [ ] An unknown username re-shows the login page with exactly the same message
- [ ] No auth cookie is issued in either case, and a Portal URL afterward still redirects to login
- [ ] An unknown username still runs a password-hash check, so timing does not reveal whether the username exists
- [ ] Each failed login is logged with the username only; the password never appears in logs
- [ ] Tests that run the real app in memory cover both failure cases (message shown, no cookie)
