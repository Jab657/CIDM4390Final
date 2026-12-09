# 08: Session behaviour and logout

**What to build:** Once signed in, a User stays signed in while their browser is open and active. The session ends after 30 minutes of no activity (each request resets the timer) or when the browser closes. There is no "Remember me". A signed-in User who opens the login page or the home page goes straight to their own Dashboard. A visitor who isn't signed in sees the login page from the home page. When signed in, the header shows a "Log out" button (POST with antiforgery protection); it ends the session and returns the User to the login page. See `.scratch/login-portal/spec.md`.

**Blocked by:** 03 (An Admin signs in and lands on the Admin Portal Dashboard)

**Status:** ready-for-agent

- [ ] The auth cookie is a browser-session cookie (no persistent expiry) with a 30-minute sliding expiration
- [ ] A signed-in Standard User requesting the login page or home page is redirected to the User Portal Dashboard
- [ ] A signed-in Admin requesting the login page or home page is redirected to the Admin Portal Dashboard
- [ ] A visitor who isn't signed in requesting the home page ends up on the login page
- [ ] The header shows a "Log out" button only when signed in
- [ ] Logout accepts only POST with a valid antiforgery token
- [ ] After logout the User is on the login page, and Portal URLs redirect to login
- [ ] Tests that run the real app in memory cover the redirects for both Roles, logout, and that Portal URLs redirect to login after logout
