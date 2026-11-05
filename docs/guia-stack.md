# Guía del stack LeavenOps

Para quien viene de Laravel + Vue. Pensada para Windows.

---

## 1. El mapa en una imagen

```
  Celular / navegador
          │
          ▼
┌───────────────────┐
│ frontend          │  React + TS (Vite) · puerto 5173
└───────────────────┘
          │  pide /api/... y recibe JSON
          ▼
┌───────────────────┐
│ backend           │  ASP.NET Core + EF Core · puerto 5080
└───────────────────┘
          │  consultas SQL
          ▼
┌───────────────────┐
│ PostgreSQL        │  base de datos (en Docker) · puerto 5432
└───────────────────┘
```

React **nunca** habla directo con la base de datos: todo pasa por el backend, que valida y aplica las reglas del negocio.

- **frontend**: lo que ve el usuario. Equivale a tus vistas Vue/Blade.
- **backend**: la API. Equivale a Laravel sin vistas: rutas, controladores, validación, modelos.
- **PostgreSQL**: la base de datos. Corre dentro de Docker para no instalarla en Windows.

En desarrollo, Vite (5173) reenvía todo lo que empieza con `/api` al backend (5080). Por eso el navegador cree que todo viene del mismo lugar y la cookie de sesión funciona sin configurar CORS.

---

## 2. Qué instalar (una sola vez)

**¿Por qué instalar .NET y Node si Docker ya los trae?** Los `Dockerfile` sí descargan el SDK de .NET y Node *dentro* de sus imágenes para compilar la app. Para **solo correr** el sistema (opción A) basta con Docker Desktop y Git. El SDK y Node en tu Windows hacen falta para **programar** (opción B): recarga automática al guardar, autocompletado y errores en el editor, `dotnet ef` para migraciones y correr pruebas rápido. Con Docker solo, cada cambio exige reconstruir la imagen (uno o dos minutos).

| Herramienta | Opción A (solo correr) | Opción B (programar) |
|---|---|---|
| Docker Desktop | Sí | Sí (para PostgreSQL) |
| Git | Sí | Sí |
| .NET 10 SDK | No | Sí |
| Node.js 22 | No | Sí |

| Herramienta | Para qué | Cómo comprobar |
|---|---|---|
| **.NET 10 SDK** — dotnet.microsoft.com/download | Compilar y correr el backend | `dotnet --version` → 10.x |
| **Node.js 22 LTS** — nodejs.org | Correr el frontend | `node -v` → v22.x |
| **Docker Desktop** — docker.com | Correr PostgreSQL (y todo el sistema si quieres) | `docker --version` |
| **Git** — git-scm.com | Control de versiones | `git --version` |
| **Editor** | | |
| VS Code + extensiones *C# Dev Kit*, *ESLint/oxc*, *Tailwind CSS IntelliSense* | Gratis, sirve para ambos lados | |
| o JetBrains Rider (gratis para uso no comercial) | El mejor IDE para C#, se siente como PhpStorm | |

Opcional: **DBeaver** o **pgAdmin** para ver la base de datos con interfaz gráfica (como TablePlus/phpMyAdmin).

En Windows puedes instalar todo desde PowerShell con `winget` (cierra y abre la terminal al terminar para que tome el PATH):

```powershell
winget install Git.Git
winget install OpenJS.NodeJS.LTS
winget install Docker.DockerDesktop
winget install Microsoft.DotNet.SDK.10
```

Después abre **Docker Desktop** una vez y espera a que diga *Engine running*. Comprueba con `git --version`, `node -v`, `docker --version` y `dotnet --version`.

---

## 3. Dos formas de correrlo

### Opción A: todo con Docker (para "solo verlo funcionar")

```powershell
cd C:\Projects\leavenops
copy .env.example .env      # en tu computadora puedes dejar POSTGRES_PASSWORD=leavenops; cambia ADMIN_PASSWORD
docker compose up --build
```

En `.env` también puedes poner `BUSINESS_NAME=` con el nombre de tu negocio: es el que aparece en el logo y en el título de la app. Si lo dejas vacío, se muestra "LeavenOps".

Abre http://localhost:8080 y entra con el correo y la contraseña que pusiste en `.env`.
Para detener: `Ctrl + C`, o `docker compose down`.

### Opción B: modo desarrollo (para programar)

Tres terminales:

```powershell
# Terminal 1: solo la base de datos en Docker
cd C:\Projects\leavenops
docker compose up -d db

# Terminal 2: backend (se recompila cuando guardas cambios)
cd C:\Projects\leavenops\backend
dotnet tool restore
dotnet watch --project src/LeavenOps.Api

# Terminal 3: frontend (recarga al guardar)
cd C:\Projects\leavenops\frontend
npm install
npm run dev
```

Abre http://localhost:5173 y entra con `admin@leavenops.local` / `CambiaEsta123!`.

> En modo desarrollo, el backend lee `appsettings.Development.json`. Al arrancar aplica las migraciones, crea el admin si la tabla `users` está vacía y carga el catálogo inicial si existe `docs/private/seed/catalog.json`.

> `docker compose` necesita el `.env` aunque solo levantes la base: créalo primero (paso de la opción A).

> **Nombre del negocio en desarrollo:** crea `backend/src/LeavenOps.Api/appsettings.Local.json` (no se sube a git) con `{ "Business": { "Name": "Tu panadería" } }`. Ahí van los datos propios de tu instalación.

---

## 4. Laravel → .NET: dónde está cada cosa

| En Laravel | En este proyecto | Archivo |
|---|---|---|
| `public/index.php` + `bootstrap/app.php` | Arranque, servicios y middleware | `backend/src/LeavenOps.Api/Program.cs` |
| `.env` / `config/*.php` | Configuración | `appsettings.json`, `appsettings.Development.json`, variables de entorno (`Seed__Admin__Email` = `Seed:Admin:Email`) |
| `routes/api.php` + Controller | Controller con rutas como atributos (`[Route]`, `[HttpPost]`) | `Modules/Auth/AuthController.cs`, `UsersController.cs` |
| Form Request | DTO de entrada + validación (`ModelState`) | `CreateUserRequest` en `AuthContracts.cs` + método `Store` de `UsersController.cs` |
| API Resource | DTO de salida | `UserResponse` en `AuthContracts.cs` |
| Modelo Eloquent | Entidad (clase C# normal) | `Modules/Auth/User.cs` |
| `$casts`, `$table`, índices en la migración | Configuración de la entidad | `Modules/Auth/UserConfiguration.cs` |
| `DB` / conexión | `DbContext` | `Shared/Persistence/AppDbContext.cs` |
| `database/migrations` | Migraciones generadas | `Shared/Persistence/Migrations/` |
| `database/seeders` | Seeder del admin | `Modules/Auth/AdminSeeder.cs` |
| Middleware | Middleware | `Shared/Http/ClientHeaderMiddleware.cs` |
| `auth` guard + Gates | Autenticación por cookie + políticas | `Modules/Auth/AuthSetup.cs`, `AuthPolicies.cs` |
| Service Container (`app()->bind`) | Inyección de dependencias | `builder.Services.Add...` en `Program.cs` |
| `php artisan` | `dotnet` y `dotnet ef` | ver sección 6 |
| `tests/Feature` | Pruebas de integración | `backend/tests/LeavenOps.Api.Tests/AuthTests.cs` |

**Diferencia clave:** no hay archivo de rutas. Cada ruta se declara como atributo en el controller, y las dependencias llegan por el constructor:

```csharp
[ApiController]
[Route("api/users")]                                   // prefijo
[Authorize(Policy = AuthPolicies.AdminOnly)]           // como un middleware de rol
public class UsersController(AppDbContext db, IPasswordHasher<User> hasher) : ControllerBase
{
    [HttpGet]  public async Task<IEnumerable<UserResponse>> Index() { ... }        // GET  /api/users
    [HttpPost] public async Task<ActionResult<UserResponse>> Store(CreateUserRequest request) { ... }  // POST /api/users
}
```

Es como un controller de Laravel con inyección por constructor.

**IDs:** las tablas usan **UUID v7** en lugar de números autoincrementales, así que las URLs no se pueden recorrer (`/api/users/1`, `/2`…).

**Consultas: Eloquent → LINQ**

```php
User::where('email', $email)->first();
```
```csharp
await db.Users.SingleOrDefaultAsync(u => u.Email == email);
```

Casi todo en .NET es `async` / `await`: si un método toca la base de datos, lleva `await`.

---

## 5. React vs Vue: dónde está cada cosa

| Concepto | Vue | React (este proyecto) |
|---|---|---|
| Componente | `.vue` con `<template>` | `.tsx`: una función que devuelve JSX |
| Estado local | `ref()` | `useState()` |
| Datos del servidor | axios + `ref` | **TanStack Query** (`useQuery`, `useMutation`): cachea, reintenta y muestra estados de carga |
| Rutas | vue-router | react-router, en `src/router.tsx` |
| Estilos | lo que uses | Tailwind: clases en `className` |

Archivos para empezar a leer, en este orden:
1. `src/main.tsx`: arranque.
2. `src/router.tsx`: qué página corresponde a cada URL y cuáles exigen login o rol de admin.
3. `src/lib/api.ts`: la única función que habla con el backend.
4. `src/auth/useAuth.ts`: login, logout y "quién soy".
5. `src/pages/LoginPage.tsx`: una pantalla completa.
6. `src/index.css`: la paleta de colores de la interfaz (`cream`, `coffee`, `ink`).

---

## 6. Comandos que vas a usar

**Backend** (desde `backend/`)

| Acción | Comando | Equivale a |
|---|---|---|
| Correr con recarga | `dotnet watch --project src/LeavenOps.Api` | `php artisan serve` |
| Compilar | `dotnet build` | — |
| Pruebas | `dotnet test` | `php artisan test` |
| Nueva migración | `dotnet ef migrations add NombreCambio -p src/LeavenOps.Api -o Shared/Persistence/Migrations` | `make:migration` (aquí se **genera** comparando tus clases con la base) |
| Aplicar migraciones | Automático al arrancar en desarrollo, o `dotnet ef database update -p src/LeavenOps.Api` | `php artisan migrate` |
| Agregar un paquete | `dotnet add src/LeavenOps.Api package NombrePaquete` | `composer require` |

**Frontend** (desde `frontend/`)

| Acción | Comando |
|---|---|
| Servidor de desarrollo | `npm run dev` |
| Pruebas | `npm test` |
| Revisar código | `npm run lint` |
| Compilar para producción | `npm run build` |

**Docker** (desde la raíz)

| Acción | Comando |
|---|---|
| Solo la base de datos | `docker compose up -d db` |
| Todo el sistema | `docker compose up --build` |
| Ver logs del backend | `docker compose logs -f api` |
| Apagar | `docker compose down` |
| Apagar y **borrar la base de datos** | `docker compose down -v` (cuidado) |

---

## 7. Pruebas del backend

Las pruebas usan un PostgreSQL real y crean su propia base `leavenops_test`, que se borra en cada corrida. Con la base de Docker levantada:

```powershell
cd C:\Projects\leavenops\backend
$env:LEAVENOPS_TEST_CONNECTION="Host=localhost;Database=leavenops_test;Username=leavenops;Password=leavenops"
dotnet test
```

Deberías ver todas las pruebas en verde (`Failed: 0`). Las del frontend: `cd C:\Projects\leavenops\frontend` y `npm test`.

---

## 8. Problemas comunes

| Síntoma | Causa probable | Solución |
|---|---|---|
| El backend no arranca: "connection refused" | La base no está corriendo | `docker compose up -d db` |
| "password authentication failed" | `POSTGRES_PASSWORD` de `.env` no coincide con `appsettings.Development.json` (`leavenops`) | Déjalos iguales. Si cambiaste la contraseña después de crear la base, bórrala con `docker compose down -v` (pierdes los datos locales) |
| Después del cambio de nombre a LeavenOps no puedes entrar a la base | La base ahora vive en el volumen `leavenops_leavenops-db-data`; las anteriores (`leavenops_db-data`, `leavenops_leavenops-db-data`) quedaron huérfanas | Nada que hacer: la nueva se crea sola. Para liberar espacio: `docker volume rm leavenops_db-data leavenops_leavenops-db-data` |
| El puerto 5432 está ocupado | Ya tienes otro PostgreSQL instalado en Windows | Detén ese servicio o cambia el puerto en `docker-compose.yml` (`"5433:5432"`) |
| Login responde 400 `missing_client_header` | Llamaste a la API sin el encabezado `X-LeavenOps-Client` | Normal desde Postman: agrega el encabezado. La app ya lo envía |
| Login responde 429 | Más de 5 intentos por minuto | Espera un minuto |
| `dotnet ef` no se reconoce | Falta restaurar la herramienta | `dotnet tool restore` dentro de `backend/` |

---

## 9. Ejercicio para agarrar confianza (opcional, unos 30 minutos)

Agrega un campo `phone` (teléfono) a los usuarios:

1. Agrega `public string? Phone { get; set; }` en `User.cs`.
2. Ponle `HasMaxLength(20)` en `UserConfiguration.cs`.
3. Genera la migración: `dotnet ef migrations add AddUserPhone -p src/LeavenOps.Api -o Shared/Persistence/Migrations`. Abre el archivo generado y léelo.
4. Agrégalo a `CreateUserRequest` y `UserResponse` en `AuthContracts.cs`, y asígnalo en `CreateUser`.
5. En el frontend, agrégalo a `types.ts` y a un `TextField` en `UsersPage.tsx`.
6. Corre `dotnet test` y `npm test`.

Así recorres el flujo completo: entidad → migración → endpoint → pantalla. Es el mismo camino que seguirán compras, ventas y lo demás.

Cuando termines, descarta el cambio (`git checkout .`) o déjalo, como prefieras.
