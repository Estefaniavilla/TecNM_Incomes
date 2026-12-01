# Periodos Module Specification

## Responsibility
Manages academic periods / terms (`PeriodoAcademico`), school calendar cycles (e.g. `2026-1`, `2025-2`), active term resolution, and date validity windows for receipts, student enrollments, and tuition fees.

## Endpoints
- `GET /api/periodos` | `GET /api/caja/periodos`: Lists all academic terms ordered by year and period id descending.
- `GET /api/periodos/activo`: Returns the currently active school semester.
- `GET /api/periodos/{id}`: Retrieves details of a specific term.
- `POST /api/periodos`: Creates a new academic cycle with unique code validation.
- `PUT /api/periodos/{id}`: Modifies an existing term's dates, descriptions, or status.
- `PATCH /api/periodos/{id}/toggle`: Toggles term active status.

## Data Model & Entity
- Entity: `TecNM.Api.Core.Entities.PeriodoAcademico` (`IdPeriodo`, `Codigo`, `Descripcion`, `Anio`, `Ciclo`, `FechaInicio`, `FechaFin`, `Activo`)
