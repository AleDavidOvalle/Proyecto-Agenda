# Agenda

[![CI](https://github.com/AleDavidOvalle/Proyecto-Agenda/actions/workflows/ci.yml/badge.svg)](https://github.com/AleDavidOvalle/Proyecto-Agenda/actions/workflows/ci.yml)

Sistema de citas para negocios pequeños (barbería, consultorio, spa). El negocio configura sus
servicios, empleados y horarios; el cliente entra a una página pública, ve los turnos libres y
reserva sin crear cuenta.

## Estado actual

Proyecto en construcción, semana 4 de 4.

- ✅ **Arquitectura:** Clean Architecture en 4 capas, con pruebas que fallan si una capa depende de otra
  que no debe (`tests/Agenda.ArchitectureTests`).
- ✅ **Dominio:** servicios, empleados (horario semanal, descansos, días libres), citas con sus estados y el
  cálculo de turnos libres, con 82 pruebas unitarias (`tests/Agenda.UnitTests`).
- ✅ **Persistencia:** EF Core + SQL Server con migraciones. La doble reserva la impide un índice único en la
  base de datos, y una prueba de integración lanza 10 reservas simultáneas del mismo turno contra un SQL Server
  real (Testcontainers): solo una se guarda.
- ✅ **API de reservas:** servicios, turnos libres (con un empleado o "cualquiera") y reservar, con Swagger.
  Los errores de negocio responden 400/404/409 en formato ProblemDetails. Una prueba lanza 10 reservas HTTP
  simultáneas del mismo turno: 1 recibe 201 y 9 reciben 409.
- ✅ **Login del panel:** JWT de 8 horas, contraseñas con hash PBKDF2 y una tabla propia de usuarios (D-10). Las
  pruebas cubren token ausente, firmado con otra clave y vencido: los tres reciben 401.
- ✅ **Página pública de reservas (Angular):** servicio → quién atiende (o "cualquiera") → día y hora → datos →
  confirmación, con Angular Material. Si otra persona toma el turno mientras el cliente llena sus datos, la página lo
  avisa y le muestra las horas que siguen libres.
- ✅ **Panel del negocio (Angular):** login y agenda del día con los datos de contacto de cada cliente. El token va en
  `sessionStorage` y solo se envía a la API del panel (D-12); si vence, el panel vuelve al login.
- ✅ **Agenda en tiempo real (SignalR):** cuando un cliente reserva, el panel abierto en ese día se actualiza solo
  (D-13). El hub exige el mismo JWT del panel; una prueba de integración conecta un cliente de SignalR, reserva y
  espera el aviso.
- ✅ **Correos y link para cancelar:** la confirmación sale por una bandeja de salida guardada en la misma transacción
  que la cita (D-14), con un link para cancelar cuyo código solo se guarda como hash (D-15). El cliente cancela hasta
  2 horas antes y el turno vuelve a quedar libre.
- ✅ **Recordatorio 24 horas antes:** un proceso en segundo plano lo encola una sola vez, con su propio link para
  cancelar; el de la confirmación sigue sirviendo (D-16).
- ✅ **Diseño (D-18):** "Barbería La Navaja", con un tema propio de Material (azul tinta y cobre). El panel muestra el
  día como una agenda de verdad: una columna por empleado, su horario y sus descansos, cada cita del alto de su
  duración y la hora actual marcada. La reserva va en dos columnas, con el resumen siempre a la vista.
- ✅ **Docker (D-17):** `docker compose up` levanta SQL Server, la API, el frontend con nginx y Mailpit, con los
  secretos en un `.env` que no se sube.
- ✅ **Integración continua (D-19):** en cada PR, GitHub Actions compila y corre todas las pruebas (incluida la de
  concurrencia contra SQL Server real), compila el frontend y construye las imágenes de Docker.
- ✅ **Estados de una cita desde el panel (D-20):** atendida, no asistió o cancelada por el negocio, un endpoint por
  acción. Si el negocio cancela, el turno se libera y al cliente le llega un correo.
- ⏳ **Siguiente:** README final con capturas.

Lo más interesante para revisar:

- [`AvailabilityCalculator.cs`](backend/src/Agenda.Domain/Scheduling/AvailabilityCalculator.cs): turnos
  libres = horario − descansos − días libres − citas tomadas, en la zona horaria del negocio.
- [`Appointment.cs`](backend/src/Agenda.Domain/Appointments/Appointment.cs): las reglas de reserva y
  cancelación viven en la entidad, no en los controllers.
- [`AppointmentPersistenceTests.cs`](backend/tests/Agenda.IntegrationTests/Persistence/AppointmentPersistenceTests.cs):
  la prueba de concurrencia contra SQL Server.
- [`docs/decisiones.md`](docs/decisiones.md): por qué se tomó cada decisión de arquitectura.

```bash
cd backend && dotnet test   # las pruebas de integración necesitan Docker encendido
cd frontend && npm test
```

## Stack

- **Backend:** .NET 10 (LTS), ASP.NET Core Web API, EF Core, SQL Server, JWT, SignalR
- **Frontend:** Angular 22 (standalone, signals)
- **Pruebas:** xUnit, WebApplicationFactory, Testcontainers (SQL Server)
- **Infra:** Docker, docker-compose, GitHub Actions

## Estructura

```
backend/
  src/
    Agenda.Domain/          Entidades y reglas puras (sin dependencias)
    Agenda.Application/     Casos de uso, DTOs, interfaces (depende de Domain)
    Agenda.Infrastructure/  EF Core, SQL Server, correo (depende de Application)
    Agenda.Api/             Controllers, auth, SignalR, composición
  tests/
    Agenda.UnitTests/         Reglas de dominio y casos de uso
    Agenda.IntegrationTests/  API completa contra SQL Server real
frontend/                   Angular: página pública de reservas + panel del negocio
docker-compose.yml          Demo completa en una máquina (D-17)
```

## Alcance (MVP)

**Negocio (panel con login)**
- Servicios: nombre, duración, precio, activo/inactivo.
- Empleados: qué servicios presta cada uno.
- Horario semanal por empleado, descansos y días libres.
- Calendario del día/semana que se actualiza en tiempo real cuando entra una cita (SignalR).
- Cambiar el estado de una cita: confirmada, atendida, no asistió, cancelada.

**Cliente (página pública, sin cuenta)**
- Elige servicio → empleado (o "cualquiera") → día → hora libre.
- Deja nombre, correo y teléfono, y recibe la confirmación por correo.
- Recordatorio automático 24 h antes, con link para cancelar.

## Reglas de negocio

1. Un turno libre = horario del empleado − descansos − días libres − citas ya tomadas.
2. Los turnos se ofrecen cada 15 minutos y caben completos (la duración del servicio no se corta).
3. **No hay doble reserva**, ni siquiera si dos clientes reservan el mismo turno al mismo tiempo.
   Se garantiza en la base de datos, no solo en el código.
4. No se reserva en el pasado ni con menos de 1 hora de anticipación.
5. El cliente puede cancelar hasta 2 horas antes, con el link de su correo.
6. Nada se borra: los servicios y empleados se desactivan y las citas cambian de estado.

## Hoja de ruta

| Semana | Entrega |
| --- | --- |
| 1 | Dominio y cálculo de disponibilidad con pruebas unitarias. EF Core + SQL Server + migraciones. |
| 2 | API de reservas (con la prueba de concurrencia), auth JWT del panel, Swagger. |
| 3 | Frontend: página pública de reservas y panel del negocio. SignalR. |
| 4 | Correos y recordatorios (BackgroundService), Docker, GitHub Actions, README final con capturas (sin despliegue, D-06). |

## Puesta en marcha

### Con Docker (lo más rápido)

Solo necesitas Docker. Levanta SQL Server, la API, el frontend (nginx) y Mailpit:

```bash
cp .env.example .env    # y cambia las dos claves
docker compose up --build
```

| Qué | Dónde |
| --- | --- |
| Página de reservas | http://localhost:8080 |
| Panel del negocio | http://localhost:8080/panel (`admin@barberia.com` / `Agenda2026!`) |
| Correos que envía la API (Mailpit) | http://localhost:8025 |
| Swagger | http://localhost:8080/swagger |

Es un entorno de demostración, no de producción (D-17): la API corre en modo Development, así que al arrancar aplica
las migraciones y crea la barbería de ejemplo. Los datos quedan en un volumen; `docker compose down -v` los borra.

### Sin Docker, para programar

Necesitas el SDK de .NET 10, SQL Server y Docker (para las pruebas de integración y para Mailpit).

Los correos se ven en Mailpit, un buzón de prueba que atrapa todo lo que envía la API:

```bash
docker run -d --name agenda-mailpit -p 1025:1025 -p 8025:8025 axllent/mailpit   # buzón en http://localhost:8025
```

```bash
cd backend
dotnet tool restore
dotnet run --project src/Agenda.Api
```

Se abre Swagger en `http://localhost:5130/swagger`. En desarrollo, la API aplica las migraciones y crea una
barbería de ejemplo (3 servicios y 2 empleados) y un usuario del panel: `admin@barberia.com` / `Agenda2026!`.
Para probar el panel en Swagger, inicia sesión con `POST /api/auth/login`, copia el `accessToken` y pégalo en el
botón **Authorize**. La cadena de conexión está en
`src/Agenda.Api/appsettings.Development.json`: por defecto usa el SQL Server local con autenticación de Windows.

| Endpoint | Qué hace |
| --- | --- |
| `GET /api/services` | Servicios activos |
| `GET /api/services/{id}/employees` | Empleados que prestan el servicio |
| `GET /api/availability?serviceId=…&date=2026-12-07` | Turnos libres del día (`employeeId` opcional) |
| `POST /api/appointments` | Reserva un turno; 409 si ya no está libre |
| `GET /api/appointments/{id}?code=…` | La cita del link del correo; 404 si el link no es válido |
| `POST /api/appointments/{id}/cancel` | El cliente cancela con el código del link, hasta 2 horas antes |
| `POST /api/auth/login` | Inicia sesión en el panel y devuelve el token; 401 si los datos no coinciden |
| `GET /api/business` | El nombre del negocio (sale de `Business:Name` en la configuración) |
| `GET /api/panel/agenda?date=2026-12-07` | 🔒 La agenda del día: cada empleado con su horario de ese día y las citas con los datos de contacto |
| `POST /api/panel/appointments/{id}/attended` | 🔒 El cliente vino (desde la hora de inicio) |
| `POST /api/panel/appointments/{id}/no-show` | 🔒 El cliente no vino (desde la hora de inicio) |
| `POST /api/panel/appointments/{id}/cancel` | 🔒 El negocio cancela: el turno se libera y al cliente le llega un correo |
| `/hubs/agenda` (SignalR) | 🔒 Avisa `AgendaChanged` con la fecha cada vez que cambia la agenda de un día |

Para la página de reservas, con la API corriendo:

```bash
cd frontend
npm install
npm start   # http://localhost:4200
```

El servidor de Angular pasa las peticiones de `/api` y `/hubs` a la API (`proxy.conf.json`), así que la API no necesita CORS (D-11).
El panel está en `http://localhost:4200/panel` (usuario `admin@barberia.com`, contraseña `Agenda2026!`).

La clave con la que se firman los tokens está en `appsettings.Development.json` y sirve solo para desarrollo. Fuera de
desarrollo se pasa por variable de entorno (`Jwt__SigningKey`) y la API no arranca si falta o es muy corta.
