# Empleados Module Specification

## Responsibility
Decouples institutional staff, cashiers (`Cajero`), and system administrator (`Admin`) user accounts from legacy `CajaController` into a self-contained vertical slice.
Provides user administration, password hashing via ASP.NET Core Identity `PasswordHasher<User>`, credential updates, status toggling, and audit-safe deactivation.

## Endpoints
- `GET /api/empleados` | `GET /api/caja/empleados`: Lists all registered institutional staff and cashiers ordered by name.
- `GET /api/empleados/{id}`: Retrieves a single employee by their unique GUID.
- `POST /api/empleados` | `POST /api/caja/empleados`: Registers a new cashier or administrator account with secure password hashing.
- `PUT /api/empleados/{id}`: Updates staff name, institutional email, assigned role/shift, and optionally refreshes password.
- `PATCH /api/empleados/{id}/toggle-status`: Toggles active/inactive account state to permit or restrict cashier login.
- `DELETE /api/empleados/{id}`: Deactivates or permanently removes an employee. If receipt or payment audit records exist, it performs a soft deactivation to preserve financial traceability.

## Data Model & Entity
- Entity: `TecNM.Api.Core.Entities.User` (`Id`, `Username`, `Email`, `Password`, `Name`, `Role`, `IsActive`, `CreatedAt`)
- Roles: `Cajero`, `Admin`, `Auditor`
