# 05: A User with no Role is turned away

**What to build:** A User whose credentials are valid but who has no Role enters them and clicks "Log In". They stay on the login page and see "Your account does not have a role assigned. Please contact an administrator." No session is created and no Portal loads. The event is logged as a warning. In Development, add a no-role test account if it's missing, with its password taken from Development configuration. See `.scratch/login-portal/spec.md`.

**Blocked by:** 02 (A Standard User signs in and lands on the User Portal Dashboard)

**Status:** ready-for-agent

- [ ] Signing in as a User with no Role re-shows the login page with exactly "Your account does not have a role assigned. Please contact an administrator."
- [ ] No auth cookie is issued, and a Portal URL afterward still redirects to login
- [ ] The no-role sign-in is logged as a warning with the username
- [ ] The decision to turn the User away comes from the portal-choosing module returning "no Portal"
- [ ] In Development, the no-role test account is added at startup
- [ ] A test that runs the real app in memory covers no-role sign-in (message shown, no cookie)
