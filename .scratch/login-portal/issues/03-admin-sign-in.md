# 03: An Admin signs in and lands on the Admin Portal Dashboard

**What to build:** An Admin enters valid credentials, clicks "Log In", and lands on the Admin Portal Dashboard, a placeholder that greets them and shows their Role. Add the Admin policy and apply it to the whole Admin Portal folder. In Development, add an Admin test account if it's missing, with its password taken from Development configuration. See `.scratch/login-portal/spec.md`.

**Blocked by:** 02 (A Standard User signs in and lands on the User Portal Dashboard)

**Status:** ready-for-agent

- [x] Signing in with valid Admin credentials redirects to the Admin Portal Dashboard
- [x] The Admin Portal Dashboard greets the User and shows their Role
- [x] The Admin Portal is protected as a whole folder, so any page added under it later requires the Admin Role
- [x] In Development, the Admin test account is added at startup
- [x] A test that runs the real app in memory covers Admin sign-in landing on the Admin Portal Dashboard
