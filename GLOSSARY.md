# CIDM4390Final

A web application where account holders sign in and are taken to the portal that matches their role.

## Accounts and access

**User**:
Anyone with an account: a username, a password and at most one Role.
_Avoid_: Account, member, Standard User (when meaning any account holder)

**Role**:
The single access level assigned to a User, either Admin or Standard. A User may have no Role, and then has no Portal.
_Avoid_: Permission, group, user type

**Admin**:
The Role for Users who run the application.
_Avoid_: Administrator role, superuser

**Standard**:
The Role for ordinary Users. "Standard User" means a User whose Role is Standard, and nothing else.
_Avoid_: Normal user, basic user, regular user

**Portal**:
The area of the application that belongs to one Role: the Admin Portal for Admin, the User Portal for Standard. Each Role may open only its own Portal, so an Admin cannot open the User Portal.
_Avoid_: Dashboard (a Dashboard is a Portal's landing page), area, section

**Dashboard**:
The landing page of a Portal, where a User arrives after signing in.
_Avoid_: Home, portal (when meaning only the landing page)

**Access denied**:
What happens when a signed-in User asks for a Portal their Role does not allow: they are sent to their own Portal and told so.
_Avoid_: Forbidden, unauthorized (when the User is signed in)
