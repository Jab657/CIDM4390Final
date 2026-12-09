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

## Tuition reimbursement

**Employee**:
A Standard User linked to an employee record. Only an Employee can start a Claim, and an Employee sees only their own Claims.
_Avoid_: Claimant, staff member, Standard User (when meaning someone who can claim)

**Claim**:
An Employee's request to be reimbursed for courses taken in one academic term, made after the term has ended. A Claim covers at most four courses.
_Avoid_: Request, application, reimbursement (when meaning the request rather than the payment)

**Reference**:
The short, unique, human-readable identifier of a Claim (for example TR-1004), shown to the Employee and quoted in conversation.
_Avoid_: Claim ID, claim number, ticket

**Draft**:
A Claim the Employee has saved but not yet submitted. Only the Employee can see or change it.
_Avoid_: Pending (Pending means awaiting review), unsaved claim

**Submit**:
The moment an Employee sends a Draft for review. A submitted Claim waits for manager review; the Employee sees it as Pending.
_Avoid_: Submitted (as a status), send, file

**Proof of payment**:
A document showing what the Employee paid for the courses on a Claim, such as a receipt or a statement of account.
_Avoid_: Receipt (when meaning any proof of payment), invoice

**Completion record**:
A document showing the Employee finished the courses on a Claim and the grades they earned, such as a transcript or grade report.
_Avoid_: Enrollment proof (enrollment alone does not count), transcript (when meaning any completion record)
