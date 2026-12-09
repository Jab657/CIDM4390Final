# 07: Logged-out visitors are sent to log in, with safe return links

**What to build:** A visitor who isn't logged in and opens any Portal URL is redirected to the login page, which remembers the URL they asked for. After they sign in:
- if that URL is a local URL inside their own Portal, they go there
- if it's a URL in the other Portal, an outside URL, or anything else, they go to their own Portal's Dashboard instead

The portal-choosing module decides which Portal a URL belongs to. See `.scratch/login-portal/spec.md`.

**Blocked by:** 03 (An Admin signs in and lands on the Admin Portal Dashboard)

**Status:** ready-for-agent

- [x] A visitor who isn't logged in and requests an Admin Portal or User Portal URL is redirected to the login page
- [x] After signing in, a return URL inside the User's own Portal is honoured
- [x] After signing in, a return URL in the other Portal is ignored and the User lands on their own Dashboard
- [x] After signing in, an outside or non-local return URL is ignored and the User lands on their own Dashboard
- [x] Tests that run the real app in memory cover each of the cases above
