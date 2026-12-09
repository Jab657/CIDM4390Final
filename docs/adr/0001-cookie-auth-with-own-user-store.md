# Cookie authentication with our own User store, not ASP.NET Core Identity

Each User has exactly one Role, or none. ASP.NET Core Identity models roles as many-to-many, so "exactly one" would be a rule we enforce outside the data model, and Identity brings tables, pages and concepts this project doesn't need. So we use cookie authentication over our own `User` entity (EF Core + SQLite), with a single, nullable `Role` column. Passwords are hashed with Identity's `PasswordHasher<T>` on its own, so we don't write any crypto ourselves.

## Consequences

- Features that Identity gives for free (registration UI, lockout, password reset, two-factor) have to be built if a later PBI asks for them.
- The Role is copied into the session cookie at sign-in and is not checked again. If a User's Role is changed or their account is removed, their open session keeps the old Role until it ends (at most 30 minutes of inactivity, or when the browser closes). This is acceptable while nothing in the app can change Roles. The PBI that adds Role management must also add a check against the stored User on each request.
