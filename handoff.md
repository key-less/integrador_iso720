# Project Handoff — NovaTech (ISO720 Integrador, Parte 1)

Stack: ASP.NET Core 10 MVC, EF Core 10.0.12 (SQL Server / LocalDB), xUnit 2.9 + FluentAssertions 7.2.
Layout: `src/NovaTech.{Domain,Application,Infrastructure,Web,Tests}`, solution `src/NovaTech.slnx`. Docs live in `docs/` (01-07, `script.sql`, `roles/`).
User decisions (binding): LocalDB; keep the Application → Infrastructure dependency (do not invert); minimal cookie auth in Parte 1 (Identity in Parte 2); FluentAssertions 7.x; enums stored as strings; admin seed credentials only from configuration/user-secrets; docs follow the code.

## Current State

- **Parte 1 code is complete (deliverable 6 done).** Plan steps 1-9 are finished. What remains are deliverables 7-9 (consolidated document, screenshots, presentation) and Parte 2.
- **Build**: `dotnet build src/NovaTech.slnx --no-incremental` → 0 errors, 0 warnings.
- **Tests**: `dotnet test src/NovaTech.slnx` → **331 passed, 0 failed**. Services, validation and model tests run on SQLite in-memory, so unique indexes, FKs and CHECKs are enforced. HTTP integration tests use `WebApplicationFactory` (`Tests/Integracion`). Test names carry the `docs/07` TC id (`TC01_…` to `TC11_…`).
- **Functional matrix (`docs/07` §1)**: on 2026-10-01, TC-01 to TC-11 were run over HTTP against LocalDB (curl with cookie jar + antiforgery token, results cross-checked with `sqlcmd`). **All 11 are Aprobado.** Evidence is in `docs/07` §1.2, and checklist item 6 is ticked.
- **Formatting**: `dotnet format src/NovaTech.slnx --verify-no-changes` is clean for whitespace, style and analyzers at default severity. `.editorconfig` sits at the repo root.
- **Dependencies**: `dotnet list package --vulnerable --include-transitive` → no vulnerable packages. `--deprecated` flags only `xunit 2.9.3` (Legacy; the successor is `xunit.v3`).
- **Database**: migration `InitialCreate`; `has-pending-model-changes` → none. `docs/script.sql` matches a freshly generated idempotent script. In Development, `Program.cs` runs `MigrateAsync()`, `DbInitializer.SeedAsync()` and `AdminSeeder.SeedAsync()`.
- **LocalDB instance (repaired 2026-10-01)**: `(localdb)\MSSQLLocalDB` now runs on SQL Server 2025 LocalDB 17.0.1000.7, and `appsettings.json` works as-is with no overrides. `NovaTechDb` was created fresh with `database update` (clean seed, no TC run data). The temporary instance `(localdb)\NovaTech` was dropped and deleted.
- **Admin login**: `Seed:AdminEmail` = `admin@novatech.com`. `Seed:AdminPassword` is a random, policy-compliant value stored in user-secrets on this machine; read it with `dotnet user-secrets list --project src/NovaTech.Web`. On a new machine, run `scripts/setup-dev.ps1` (see How to run).
- **Git**: only the original docs commit exists. `src/`, `handoff.md`, `.editorconfig`, `docs/script.sql` and the doc edits are uncommitted (no commit by instruction).

### How to run (local)
First time on a machine (PowerShell). The script stores the admin credentials in user-secrets (sent over stdin, never on the command line or in the repo), starts `MSSQLLocalDB` and applies migrations:
```powershell
./scripts/setup-dev.ps1                  # prompts for the admin password (hidden input, policy-checked)
./scripts/setup-dev.ps1 -GenerarPassword # generates a 20-char compliant password and shows it once
./scripts/setup-dev.ps1 -OmitirBaseDatos # credentials only
```
Every run after that:
```bash
dotnet run --project src/NovaTech.Web --launch-profile https   # https://localhost:7180
```
`AdminSeeder` creates the admin only when that email does not exist yet, so changing the secret later does not change the password of an existing admin. To reset it, `dotnet ef database drop -f -p src/NovaTech.Infrastructure -s src/NovaTech.Web`, then run the app again.
Stop the app before building again: a running `NovaTech.Web.exe` locks `bin/` and breaks the next build.

## Failures & Root Causes

- **Solution did not compile**: `Cliente.TipoDocumento` was changed from `string` to the `TipoDocumento` enum, but DTOs, views and service mappings were not updated (B1, B2). The views were written against older DTO shapes (`Activo`, `RazonSocial` in the list DTO, `ProductosStockBajo`) and had never been compiled (B3-B5).
- **Tests targeted an API that no longer existed** (`NovaTech.Application.ViewModels`, `NovaTech.Infrastructure.Security`, `Nombre/Apellido`, `Sku`, `Precio`) (B6).
- **EF Core version mix** (R1): Infrastructure referenced `10.0.0-preview.1` while Web/Tests used `10.0.0`, which causes `MissingMethodException` at model build.
- **`MigrateAsync()` with no migrations** (R2): the app crashed on start in Development.
- **Missing 404 view and Staging controller** (R3, R4): every 404 ended in an exception, so TC-11 failed.
- **Global soft-delete filter on all 10 tables with no `IgnoreQueryFilters`** (R5): nothing could be reactivated, the inactive filters returned nothing, and duplicate checks missed inactive rows, so unique indexes threw `DbUpdateException`.
- **Admin could never log in** (R6): the seeded `PasswordHash` was a made-up string in a format `PasswordHasher` does not produce.
- **Admin protection by literal email** (L1): changing the email made the admin deactivatable.
- **No authentication at all** (L6): anyone could create administrators.
- **Seed documents failed the validators**: RNC `130000002` and Cédulas `00100000001`/`00100000002` have invalid check digits.
- **FluentAssertions 8** carries a commercial license.
- **English validation messages in a Spanish UI** (found in S6 while running the matrix): non-nullable value-type fields (`LimiteCredito`, `StockMinimo`, `Estado`, prices) rendered `data-val-required="The X field is required."` and `data-val-number="The field X must be a number."`, and the server showed `The value 'abc' is not valid for X.` / `The value '' is invalid.`. Root cause: MVC adds an *implicit* `RequiredAttribute` and the model-binding messages with its default English resources; the DTOs only localized their explicit attributes.
- **LocalDB `MSSQLLocalDB` unusable** (environment, resolved 2026-10-01): the instance was created by SQL Server 2025 LocalDB (v17), whose binaries had been uninstalled; only 2019 (v15) remained. The event log showed "LocalDB parent instance version is invalid: MSSQL17E.LOCALDB".

## Improvements Identified

- The Application → Infrastructure dependency is kept on purpose (user decision); do not invert. If Parte 2 needs provider independence, introduce `IApplicationDbContext` in Application.
- `CreatedBy`/`ModifiedBy` exist in all tables (`nvarchar(max)`) but are never filled. In Parte 2, set them in `SaveChangesAsync` from the authenticated user (inject an `ICurrentUser` abstraction) and cap them at `nvarchar(256)` through a migration.
- `xunit` 2.9.3 is marked Legacy on NuGet; migrate to `xunit.v3` (GA) when convenient.
- `dotnet format style --severity info` suggests primary constructors (IDE0290) and tuple deconstruction (IDE0042) in controllers and tests. These are cosmetic and were not applied.
- CDN assets are pinned with SRI. If the demo machine is offline or a strict CSP is added, switch to LibMan-restored copies under `wwwroot/lib`.
- EF logs warning 10622 (a required navigation to a filtered entity, e.g. `Venta`→`Cliente`, `Inventario`→`Producto`) because the financial/inventory tables are intentionally unfiltered. Queries rooted in those tables that navigate to `Producto`/`Cliente`/`Usuario` must use `IgnoreQueryFilters()` so the history of inactive masters stays visible.
- Search compares SKU with `ToUpper()` and text with `ToLower().Contains`. This is provider-portable but not sargable on SQL Server. It is fine at catalog size; revisit with a case-insensitive collation if the catalog grows.
- No lockout or rate limiting on login (`Usuario` has no failed-attempt columns), and there is no password reset. Both come with Identity in Parte 2.
- Consider `TreatWarningsAsErrors` now that the build is warning-free.
- `appsettings.json` `DefaultConnection` must stay integrated-auth LocalDB only. Any credentialed connection string goes in user-secrets or environment variables.
- Build and test share `obj/`, so run them serially: concurrent runs fail with MSB3501 file locks. Editing with tools that write CRLF requires `dotnet format whitespace` afterwards (`.cshtml`/`.css` have to be normalized by hand).

## Resolutions Applied

### S1-S2: Foundation and compile (plan steps 1-2)
- Created `src/NovaTech.slnx` with the 5 projects; `src/Directory.Packages.props` (central package management, `EfCoreVersion` = 10.0.12 GA) and `src/Directory.Build.props`. Removed the EF preview, the unused `Microsoft.EntityFrameworkCore.Tools`, the redundant direct `SqlServer` reference in Web, and the unused `Moq`. FluentAssertions → 7.2.2, xunit runner → 3.1.5, Test SDK → 18.10.1.
- B1: `ClienteCreateViewModel.TipoDocumento` is `[Required] TipoDocumento?`, so a missing value fails validation instead of defaulting to `RNC`. `ClienteService.CreateAsync/UpdateAsync` also reject null server-side. `ClienteListItemDto` exposes the enum and `RazonSocial`.
- B2: Clientes Create uses `GetEnumSelectList<TipoDocumento>()`. Edit shows the type read-only and posts it through one hidden input.
- B3-B5: `item.IsActive` in the 4 lists, `RazonSocial` in the client list DTO, and the dashboard reads `ProductosBajoStock` (a list). `@Html.Partial` was replaced with `<partial>`.
- B6: rewrote all tests against the current API, keeping their intent. Removed the TODO, the `// Mocked` comments and the prompt-style comments in `Program.cs`. `.gitignore` extended for test output and secrets.

### S3: Soft delete, schema, business rules (plan steps 3-4, 6)
- R5: the global `IsActive` filter now covers only `Cliente`, `Producto`, `Categoria`, `Usuario`, `Rol`. Services use `IgnoreQueryFilters()` for toggle/reactivate, `GetByIdAsync`/`UpdateAsync`, the inactive/all listings and every duplicate check.
- Schema: CHECK constraints (`CK_Productos_*`, `CK_Clientes_LimiteCredito`, `CK_DetalleVentas_*`, `CK_Inventarios_*`, `CK_Ventas_*`, `CK_Facturas_MontoTotal`, `CK_CuentasPorCobrar_*`); SQL defaults (`GETUTCDATE()`, `IsActive` = 1 with sentinel `true`, `StockMinimo` = 5 with sentinel 5); computed column `Inventario.CantidadDisponible`; enums stored as strings. Migration `InitialCreate` and `docs/script.sql`.
- Optimistic concurrency: `RowVersion` on `Rol`, `Usuario`, `Cliente`, `Categoria`, `Producto`, `Inventario`. Edit forms post it, and `ConcurrenciaOptimista.GuardarSiVersionCoincideAsync` rejects stale versions with `MensajesNegocio.ConflictoConcurrencia`. On a conflict, the Edit POST reloads the current record so the next submit succeeds.
- Business rules, all test-first:
  - TC-03: `LimiteCredito >= 0` checked server-side.
  - TC-07: SKU match is exact and case-insensitive.
  - Search: also matches `Nombre`/`Descripcion`, and `SoloConStock` filters by stock.
  - Paging: results are ordered by `OrderBy(Nombre).ThenBy(Id)` before `Skip/Take`, with page and size clamped.
  - Documents: `DocumentoIdentidadValidator` checks RNC with mod-11 and Cédula with Luhn.
  - Passwords: `PasswordPolicy` and `[PasswordPolicy]` enforce the policy.
  - Messages: `MensajesNegocio` holds the exact `docs/07` texts.
  - Pending sales: a product with pending sales cannot be deactivated.
- L1: admin protection is role-based. The last active `Administrador` cannot be deactivated or have its role changed.
- Tests: SQLite in-memory (`SqliteTestDbContext` emulates rowversion). SQL Server metadata is asserted against a `UseSqlServer` design-time model (`EsquemaSqlServerTests`), and the constraints themselves against SQLite (`RestriccionesBaseDatosTests`).

### S4: Seed and security (plan step 5, L6)
- `PasswordHasher`: PBKDF2-HMACSHA256, 600,000 iterations, 16-byte salt, 32-byte hash, format `v1:iterations:salt:hash`. Comparison is constant-time. It returns `false` instead of throwing on a malformed hash, and it caps iterations at 5,000,000 as a DoS guard.
- `AdminSeeder` (Application) creates the admin from `Seed:AdminEmail`/`Seed:AdminPassword`, which live in user-secrets in dev and in `Seed__*` env vars elsewhere. When they are missing, it logs a warning and skips the admin. An invalid password stops startup with a message that never includes the password. `DbInitializer` no longer migrates or creates users; it seeds valid documents (`130000001`, `130000018`, `00100000009`, `00100000017`), `SKU-SRV-01/02` and 5 Redes products (3 inside 500-3000).
- Cookie auth:
  - `AccountController` handles Login/Logout/AccessDenied. Every failure shows the same message, and an unknown email still runs one decoy PBKDF2 so timing does not reveal which emails exist.
  - `ReturnUrl` only redirects when `Url.IsLocalUrl` accepts it.
  - Cookie `NovaTech.Auth`: HttpOnly, Secure, SameSite=Strict, 30 min sliding expiration.
  - `ValidacionSesionCookieEvents` revokes the session on deactivation or role change.
  - Global `FallbackPolicy` and `AdminOnly` on Usuarios, plus a global `AutoValidateAntiforgeryTokenAttribute`.
  - Security events are logged.

### S5: Web and integration tests (plan steps 7-8)
- TC-11: `Views/Shared/NotFound.cshtml` + `HomeController.Error(404)` through `UseStatusCodePagesWithReExecute`.
- `GET /Proximamente/{modulo}` (`StagingController`) is driven by the whitelist `Navegacion/ModulosProximamente.cs`. The menu matches `docs/06` §3.1, and the orphan views were deleted.
- Paginated, searchable lists (`ConsultaListado`, `ResultadoPaginado<T>`, `Paginacion.PaginarAsync`, partials `_BuscadorListado` and `_Paginador`). Details views for Categorias and Usuarios.
- `IDashboardService`/`IRolService` replace direct `ApplicationDbContext` use in controllers. `[Display]` on every form field; `EtiquetaObligatoriaTagHelper` adds required asterisks.
- SRI on CDN assets; `launchSettings.json` (https 7180 / http 5180).
- Integration tests: `NavegacionYErroresTests`, `FlujosCrudTests` (TC-01..09 end-to-end), `AutenticacionTests`, `NovaTechWebFactory` (environment `Testing`, SQLite).

### S6: Verification and docs (plan step 9)
- **Spanish validation messages (TDD)**: wrote `Tests/Integracion/MensajesValidacionTests.cs` first (9 tests, 7 failing on the English texts), then added `Web/Validacion/MensajesValidacionEspanol.cs`, which `Program.cs` wires in through `MensajesValidacionEspanol.Aplicar(options)`. It sets Spanish `ModelBindingMessageProvider` accessors and an `IValidationMetadataProvider`. That provider adds an explicit `RequiredAttribute` with a Spanish message wherever MVC would otherwise add the implicit English one (non-nullable value types or `IsRequired` metadata), and gives Spanish defaults to `Required`/`StringLength` attributes that have no message.
- Ran `dotnet format` (clean), a clean rebuild (0 warnings), the full test suite (331 green), and `dotnet list package --vulnerable` (none).
- Removed dead code flagged by verification: `IProductoService`/`ProductoService.GetAllAsync` (only its own test used it; the catalog uses `BuscarAsync`) and the unused `TipoMovimientoInventario` enum. Aligned table names in docs/01, docs/06 and the TC-05 row of docs/07 to `Inventarios`/`DetalleVentas`.
- Recreated `(localdb)\NovaTech`/`NovaTechDb` with `dotnet ef database drop` + `database update`, started the app (https 7180), logged in as the seeded admin and ran TC-01..TC-11 over HTTP with DB cross-checks: **11/11 Aprobado**. The app was stopped afterwards. `docs/script.sql` was verified identical to a freshly generated script.
- Docs aligned with the code:
  - `docs/07`: Estado column, execution evidence §1.2, checklist item 6 ticked.
  - `docs/04`: plural table names, Inventarios 1:1 in the MER and text, common audit columns (§3.0) instead of partial per-table rows, enum-as-string notes, 4 seeded roles, real index list, FK `NO ACTION`.
  - `docs/03`: project/dependency table and the Application → Infrastructure decision, no repository layer, the 5 filtered tables, real services/partials/enums, new §3.5 on authentication and authorization, corrected SOLID/DRY examples.
  - `docs/05`: real `OnModelCreating` snippet (5 filters), CLI commands with `-p/-s` (list, has-pending-model-changes, drop, script), connection string and user-secrets/env-var sections.
  - `docs/01`: note on the 4 implemented roles vs the 5 profiles, and the Parte 1 auth limitation.
- **LocalDB repair and portable credentials (2026-10-01)**:
  - Backed up `~/VerticeGestion.mdf`/`.ldf` and the instance folder to `~/LocalDB_backup_20261001`.
  - Reinstalled SQL Server 2025 Express LocalDB (`SqlLocalDB.msi` 17.0.1000.7, signed, from the official SSEI bootstrapper via winget). `MSSQLLocalDB` starts again, and `VerticeGestion` is ONLINE and untouched.
  - Dropped and deleted the temporary `(localdb)\NovaTech` instance. `NovaTechDb` lives in `MSSQLLocalDB`, using `appsettings.json` with no overrides.
  - Re-ran TC-01..TC-11 over HTTP on `MSSQLLocalDB`: **11/11 Aprobado**. Then dropped and recreated `NovaTechDb` with a clean seed for the demo.
  - New `scripts/setup-dev.ps1` sets up the admin credentials on any machine (hidden prompt or `-GenerarPassword`, the same policy as `PasswordPolicy`, email normalized). It writes them to user-secrets over stdin, using UTF-8 without BOM: the PowerShell 5.1 pipe adds a BOM that breaks `dotnet user-secrets set`. It then starts LocalDB and applies migrations.
  - `graphify-out/` added to `.gitignore`.

## Next Steps

1. **Before the demo**: reset the DB (`dotnet ef database drop -f -p src/NovaTech.Infrastructure -s src/NovaTech.Web`, then `database update`) so the seed is pristine. Optionally repair `MSSQLLocalDB` (install SQL Server 2025 Express LocalDB, or recreate the instance and re-attach `VerticeGestion.mdf`) so that `appsettings.json` works without the override.
2. **Commit**: `git add src/ handoff.md .editorconfig docs/ .gitignore` as atomic commits, which were not made by instruction.
3. **Deliverable 7, consolidated document (PDF/Word)**: UNAPEC cover; merge `docs/01-07`; export the Mermaid MER and architecture diagrams as images; add the TC matrix with the §1.2 evidence and conclusions.
4. **Deliverable 8, execution evidence**: screenshots of each CRUD (Create, List, Edit, Deactivate) for Clientes, Productos, Categorías and Usuarios; searches with filters (TC-07, TC-08); the TC-02/03/06/09 error messages; the TC-11 page; login and the Administración menu by role; and the `PasswordHash` in SSMS (TC-10).
5. **Deliverable 9, presentation and demo script**: executive slides plus a per-role defense script (`docs/roles/*`), following the golden path above.
6. **Parte 2**:
   - Security: ASP.NET Core Identity (lockout, password reset, roles/claims, 2FA), replacing the custom cookie auth and keeping `PasswordHasher` compatibility, or forcing a reset on migration.
   - Auditing: fill `CreatedBy`/`ModifiedBy`.
   - Transactions: sales with atomic inventory updates (add an inventory-movement type when movements are modeled), invoicing, accounts receivable.
   - Reports (PDF/Excel, dashboards) and the "Próximamente" modules.
   - Test stack: migrate to `xunit.v3`.
