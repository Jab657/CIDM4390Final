# CIDM4390Final

A web application where each person who logs in is taken to the Portal their Role permits.

## Language

### People and access

**User**:
A person who can log in with Credentials. Has exactly one Role, or none yet.
_Avoid_: Account, member, registered user

**Credentials**:
A User's username and password.
_Avoid_: Login, account details

**Role**:
The single classification of a User that decides which Portal they may enter: Admin or Standard User.
_Avoid_: Permission, group, user type

**Admin**:
A Role whose Users may enter only the Admin Portal.
_Avoid_: Administrator, superuser

**Standard User**:
A Role whose Users may enter only the User Portal.
_Avoid_: Regular user, basic user, normal user

### Portals

**Portal**:
An area of the application reserved for exactly one Role. There are two: the Admin Portal and the User Portal.
_Avoid_: Area, section, site

**Admin Portal**:
The Portal for Users with the Admin Role.

**User Portal**:
The Portal for Users with the Standard User Role.
_Avoid_: Standard Portal, Standard User Portal

**Dashboard**:
The landing page of a Portal.
_Avoid_: Home, home page
