# Agenda

[![CI](https://github.com/AleDavidOvalle/Proyecto-Agenda/actions/workflows/ci.yml/badge.svg)](https://github.com/AleDavidOvalle/Proyecto-Agenda/actions/workflows/ci.yml)

Sistema de citas para negocios pequeños. El cliente entra a una página pública, elige servicio, quién lo atiende y
la hora, y reserva sin crear cuenta. El negocio ve su agenda del día o de la semana en un panel que se actualiza solo cuando
entra una cita. El ejemplo es una barbería, "Barbería La Navaja".

Está hecho con .NET 10 y Angular 22, con Clean Architecture y 407 pruebas automáticas. La regla más importante, que
un turno no se pueda reservar dos veces, se garantiza en SQL Server y se prueba con 10 reservas simultáneas contra una
base real.

![Panel del negocio: la agenda del día con una columna por empleado, los estados de las citas y el detalle de una con su historial](docs/img/panel.png)

## Qué hace

**El cliente** (página pública, sin cuenta)
- Elige el servicio, el empleado (o "cualquiera") y una hora libre. Solo ve turnos que de verdad están libres:
  horario del empleado, menos descansos, días libres y citas tomadas.
- Si otra persona toma el turno mientras llena sus datos, la página se lo dice y le muestra las horas que siguen libres.
- Recibe la confirmación por correo y un recordatorio 24 horas antes. Los dos traen un link para cancelar, que funciona
  hasta 2 horas antes de la cita.

**El negocio** (panel con login)
- Tiene dos roles: el dueño usa todo el panel y el personal solo la agenda (ver la del día y la semana y cambiar el
  estado de las citas). Al personal no le aparecen las secciones de configuración, y la API le responde 403 si las pide.
- El dueño administra los usuarios del panel: los crea con una contraseña inicial, les cambia el rol o la contraseña y
  los desactiva. Un usuario desactivado pierde la sesión que tenía abierta en su siguiente clic, y un cambio de rol
  vale desde ese momento, sin esperar a que venza el token.
- Cada persona cambia su propia contraseña, escribiendo la actual. Al cambiarla se cierran las sesiones que tenga
  abiertas en otros equipos. Si la olvidó, la recupera con un link que le llega al correo, vence en 30 minutos y sirve
  una sola vez.
- Ve el día como una agenda: una columna por empleado, su horario y sus descansos, cada cita del alto de su duración y
  una línea en la hora actual. Al tocar una cita ve los datos de contacto del cliente y su historial: quién la
  reservó, quién le cambió el estado y cuándo.
- Ve la semana de un empleado a la vez, de lunes a domingo: su horario y sus días libres, sus citas y cuántas tiene.
  Cada día lleva a su vista de día.
- La agenda se actualiza sola cuando un cliente reserva o cancela (SignalR).
- Marca una cita como atendida o como "no asistió", o la cancela. Si la cancela, el turno se libera y al cliente le
  llega un correo.
- Administra sus servicios: crea, edita (nombre, duración, precio) y activa o desactiva. Un servicio desactivado deja
  de aparecer en la página y ya no se puede reservar; las citas que tenía siguen igual.
- Administra sus empleados: crea, renombra, elige qué servicios presta cada uno y los activa o desactiva. Un empleado
  con citas confirmadas por delante no se puede desactivar: el panel las lista, con un link a su día en la agenda,
  para cancelarlas primero.
- Configura el horario de cada empleado: las horas de cada día de la semana, sus descansos y sus días libres. Si un
  cambio deja por fuera citas ya reservadas, no se guarda y el panel las lista para cancelarlas primero.

| La semana de un empleado | El horario de un empleado |
| --- | --- |
| ![Agenda de la semana de un empleado, de lunes a domingo, con sus citas y las horas que no trabaja](docs/img/semana.png) | ![Horario semanal de un empleado: horas de cada día y descansos](docs/img/horario.png) |

| Reserva | Confirmación |
| --- | --- |
| ![Página de reservas: calendario, horas libres agrupadas por mañana y tarde, y el resumen de la reserva](docs/img/reserva.png) | ![Pantalla de reserva confirmada](docs/img/confirmacion.png) |

| Correo de confirmación (Mailpit) | En el celular |
| --- | --- |
| ![Correo de confirmación con el link para cancelar](docs/img/correo.png) | <img src="docs/img/reserva-movil.png" alt="Reserva en el celular" width="48%"> <img src="docs/img/panel-movil.png" alt="Agenda del panel en el celular" width="48%"> |

## Lo que vale la pena revisar del código

- **No hay doble reserva, ni con reservas simultáneas.** Cada cita ocupa bloques de 15 minutos, y un índice único
  filtrado en SQL Server impide que dos bloques activos del mismo empleado empiecen a la misma hora
  ([`AppointmentConfiguration.cs`](backend/src/Agenda.Infrastructure/Persistence/Configurations/AppointmentConfiguration.cs),
  D-03). Al cancelar, los bloques se marcan como liberados en vez de borrarse (D-07). Dos pruebas lanzan 10 reservas
  simultáneas del mismo turno contra un SQL Server real (Testcontainers): una contra el repositorio
  ([`AppointmentPersistenceTests.cs`](backend/tests/Agenda.IntegrationTests/Persistence/AppointmentPersistenceTests.cs))
  y otra por HTTP ([`BookingApiTests.cs`](backend/tests/Agenda.IntegrationTests/Api/BookingApiTests.cs)): 1 recibe
  201 y 9 reciben 409.
- **Dos cambios a la misma cita no se pisan.** Una columna `rowversion` hace que, si el cliente y el negocio cancelan a
  la vez, o el cliente cancela justo cuando se encola su recordatorio, el segundo cambio no se guarde (D-23). Las
  pruebas provocan esa carrera a propósito, con una bandeja de salida que guarda otro cambio en el instante justo
  ([`ConcurrencyApiTests.cs`](backend/tests/Agenda.IntegrationTests/Api/ConcurrencyApiTests.cs)).
- **Dos personas editando la configuración tampoco se pisan.** Servicios, empleados y usuarios tienen la misma
  `rowversion`: el panel recibe la versión al leer y la devuelve al editar, y si alguien guardó en el medio, la API
  responde 409 en vez de borrar su cambio (D-27,
  [`ConfigurationConcurrencyApiTests.cs`](backend/tests/Agenda.IntegrationTests/Api/ConfigurationConcurrencyApiTests.cs)).
- **Cada cambio de estado queda en el historial de la cita.** El único método de la entidad que cambia el estado
  también agrega la fila al historial, así que ningún cambio se puede saltar el registro
  ([`Appointment.cs`](backend/src/Agenda.Domain/Appointments/Appointment.cs), D-24). Quién lo hizo sale del token,
  no de lo que manda el panel.
- **Las reglas de negocio viven en el dominio.**
  [`AvailabilityCalculator.cs`](backend/src/Agenda.Domain/Scheduling/AvailabilityCalculator.cs) calcula los turnos
  libres y [`Appointment.cs`](backend/src/Agenda.Domain/Appointments/Appointment.cs) decide qué cambios de estado se
  permiten. Los controllers no tienen ningún `if`. Una prueba de arquitectura falla si una capa depende de otra que no
  debe ([`LayerDependencyTests.cs`](backend/tests/Agenda.ArchitectureTests/LayerDependencyTests.cs)).
- **Ningún correo se pierde.** La cita y su correo se guardan en la misma transacción, en una bandeja de salida
  (outbox), y un proceso en segundo plano los envía con reintentos
  ([`OutboxProcessor.cs`](backend/src/Agenda.Infrastructure/Email/OutboxProcessor.cs), D-14).
- **Los links de los correos no se pueden falsificar.** El de cancelar una cita y el de recuperar la contraseña llevan un
  código aleatorio de 32 bytes, y en la base solo se guarda su hash SHA-256
  ([`LinkCode.cs`](backend/src/Agenda.Domain/Common/LinkCode.cs), D-15 y D-29). Al enviar el correo, el código también
  se quita de la copia que queda en la bandeja de salida.
- **El login no revela quién tiene cuenta ni deja probar contraseñas sin límite.** Después de 5 equivocadas en 15 minutos
  responde 429, exista o no el usuario, y con un correo sin cuenta tarda lo mismo. Una prueba manda 20 intentos a la vez
  y solo se revisan 5 ([`PasswordAttempts.cs`](backend/src/Agenda.Application/Auth/PasswordAttempts.cs), D-30).
- **Zonas horarias.** La base guarda UTC; los turnos se calculan y se muestran en la zona del negocio
  ([`BusinessCalendar.cs`](backend/src/Agenda.Application/Common/BusinessCalendar.cs)). El panel nunca pasa las horas a
  la zona del navegador ([`agenda-layout.ts`](frontend/src/app/panel/agenda-layout.ts)).
- **Tiempo real.** El hub de SignalR exige el mismo JWT del panel y solo avisa qué día cambió; el panel vuelve a pedir
  ese día ([`AgendaHub.cs`](backend/src/Agenda.Api/Realtime/AgendaHub.cs), D-13).
- **CI.** En cada PR, GitHub Actions corre todas las pruebas (incluida la de concurrencia contra SQL Server), compila el
  frontend y construye las imágenes de Docker ([`ci.yml`](.github/workflows/ci.yml), D-19).

Cada decisión de arquitectura, con lo que se descartó y por qué, está en [`docs/decisiones.md`](docs/decisiones.md).

## Arquitectura

```mermaid
flowchart LR
    browser["Navegador<br/>Angular 22"] -->|"/ · /api · /hubs"| nginx
    nginx -->|"/api, /hubs (WebSocket)"| api["API ASP.NET Core<br/>.NET 10"]
    api --> sql[("SQL Server")]
    api -->|SMTP| mail["Mailpit<br/>(correos de prueba)"]
```

La página y la API comparten el mismo origen (nginx en Docker, el proxy de Angular en desarrollo), así que la API no
necesita CORS (D-11). El backend sigue Clean Architecture:

```
backend/
  src/
    Agenda.Domain/          Entidades y reglas puras (no depende de nada)
    Agenda.Application/     Casos de uso, DTOs e interfaces (depende de Domain)
    Agenda.Infrastructure/  EF Core, SQL Server, correo, procesos en segundo plano
    Agenda.Api/             Controllers, JWT, SignalR; solo compone
  tests/
    Agenda.UnitTests/          Reglas del dominio y casos de uso (151)
    Agenda.ArchitectureTests/  Dependencias entre capas (4)
    Agenda.IntegrationTests/   API completa contra SQL Server real con Testcontainers (134)
frontend/                   Angular: página de reservas y panel del negocio (118 pruebas con Vitest)
docker-compose.yml          Demo completa en una máquina (D-17)
```

**Stack:** .NET 10 (LTS), ASP.NET Core, EF Core 10, SQL Server, JWT, SignalR, MailKit · Angular 22 (standalone,
signals, zoneless), Angular Material · xUnit, WebApplicationFactory, Testcontainers, NetArchTest, Vitest · Docker,
nginx, GitHub Actions.

## Cómo probarlo

### Con Docker (lo más rápido)

Solo necesitas Docker. Levanta SQL Server, la API, el frontend (nginx) y Mailpit:

```bash
cp .env.example .env    # y cambia las dos claves
docker compose up --build
```

| Qué | Dónde |
| --- | --- |
| Página de reservas | http://localhost:8080 |
| Panel del negocio | http://localhost:8080/panel: dueño `admin@barberia.com`, personal `recepcion@barberia.com`; los dos con `Agenda2026!` |
| Correos que envía la API (Mailpit) | http://localhost:8025 |
| Swagger | http://localhost:8080/swagger |

Es un entorno de demostración, no de producción (D-17): la API corre en modo Development, así que al arrancar aplica
las migraciones y crea la barbería de ejemplo (3 servicios, 2 empleados y el usuario del panel). Los datos quedan en
un volumen; `docker compose down -v` los borra.

### Sin Docker, para programar

Necesitas el SDK de .NET 10, Node 24, SQL Server y Docker (para las pruebas de integración y para Mailpit).

```bash
docker run -d --name agenda-mailpit -p 1025:1025 -p 8025:8025 axllent/mailpit   # buzón en http://localhost:8025

cd backend
dotnet tool restore
dotnet run --project src/Agenda.Api      # Swagger en http://localhost:5130/swagger

cd frontend
npm install
npm start                                # http://localhost:4200, el panel en /panel
```

La cadena de conexión está en `backend/src/Agenda.Api/appsettings.Development.json` (por defecto, el SQL Server local
con autenticación de Windows). La clave que firma los tokens también está ahí y sirve solo para desarrollo: fuera de
desarrollo se pasa por variable de entorno (`Jwt__SigningKey`) y la API no arranca si falta o es muy corta. El servidor
de Angular pasa `/api` y `/hubs` a la API (`proxy.conf.json`). Para probar el panel en Swagger, inicia sesión con
`POST /api/auth/login`, copia el `accessToken` y pégalo en **Authorize**.

### Pruebas

```bash
cd backend && dotnet test     # 289 pruebas; las de integración necesitan Docker encendido
cd frontend && npm test       # 118 pruebas
```

## API

| Endpoint | Qué hace |
| --- | --- |
| `GET /api/business` | El nombre del negocio (`Business:Name` en la configuración) |
| `GET /api/services` | Servicios activos |
| `GET /api/services/{id}/employees` | Empleados que prestan el servicio |
| `GET /api/availability?serviceId=…&date=2026-12-07` | Turnos libres del día (`employeeId` opcional) |
| `POST /api/appointments` | Reserva un turno; 409 si ya no está libre |
| `GET /api/appointments/{id}?code=…` | La cita del link del correo; 404 si el link no es válido |
| `POST /api/appointments/{id}/cancel` | El cliente cancela con el código del link, hasta 2 horas antes |
| `POST /api/auth/login` | Inicia sesión en el panel y devuelve el token; 401 si los datos no coinciden, 429 después de 5 intentos fallidos |
| `POST /api/auth/password-reset-request` | Envía el link para recuperar la contraseña; 204 exista o no el correo |
| `POST /api/auth/password-reset` | Pone una contraseña nueva con el código del link; 404 si venció o ya se usó |
| `GET /api/panel/agenda?date=2026-12-07` | 🔒 La agenda del día: cada empleado con su horario y las citas con los datos de contacto |
| `GET /api/panel/agenda/week?date=2026-12-10` | 🔒 La semana de ese día, de lunes a domingo: el horario de cada empleado por día y las citas |
| `POST /api/panel/appointments/{id}/attended` | 🔒 El cliente vino (desde la hora de inicio) |
| `POST /api/panel/appointments/{id}/no-show` | 🔒 El cliente no vino (desde la hora de inicio) |
| `POST /api/panel/appointments/{id}/cancel` | 🔒 El negocio cancela: el turno se libera y al cliente le llega un correo |
| `GET /api/panel/services` | 🔒 Todos los servicios, también los inactivos |
| `POST /api/panel/services` | 🔒 Crea un servicio; 400 si el nombre, la duración o el precio no son válidos |
| `PUT /api/panel/services/{id}` | 🔒 Cambia nombre, duración y precio; las citas reservadas no cambian. Con la versión que se leyó: 409 si alguien guardó antes (D-27), igual al editar un empleado, su semana o un usuario |
| `POST /api/panel/services/{id}/activate` · `/deactivate` | 🔒 Vuelve a ofrecerlo o deja de ofrecerlo en la página |
| `GET /api/panel/employees` | 🔒 Todos los empleados, también los inactivos, con los servicios que presta cada uno |
| `POST /api/panel/employees` · `PUT /api/panel/employees/{id}` | 🔒 Crea o edita un empleado: nombre y servicios |
| `POST /api/panel/employees/{id}/activate` · `/deactivate` | 🔒 Desactivar responde 409 con la lista si tiene citas confirmadas por delante |
| `GET /api/panel/employees/{id}/schedule` | 🔒 Su horario semanal con descansos y sus días libres de hoy en adelante |
| `PUT /api/panel/employees/{id}/schedule` | 🔒 Reemplaza la semana completa; 409 con la lista si deja citas por fuera |
| `POST` · `DELETE /api/panel/employees/{id}/days-off/{fecha}` | 🔒 Agrega o quita un día libre; agregarlo responde 409 si ese día tiene citas |
| `GET /api/panel/users` | 🔒 Todos los usuarios del panel, también los inactivos |
| `POST /api/panel/users` · `PUT /api/panel/users/{id}` | 🔒 Crea (con contraseña inicial) o edita nombre, correo y rol; 409 si el correo ya es de otro |
| `PUT /api/panel/users/{id}/password` | 🔒 Le pone una contraseña nueva a otro usuario y cierra sus sesiones; 400 si es el propio |
| `POST /api/panel/users/{id}/activate` · `/deactivate` | 🔒 Nadie puede desactivarse a sí mismo (400) |
| `PUT /api/panel/account/password` | 🔒 Cada persona cambia la suya, con cualquier rol: 400 si la actual no es correcta. Cierra sus otras sesiones y devuelve un token nuevo |
| `/hubs/agenda` (SignalR) | 🔒 Avisa `AgendaChanged` con la fecha cada vez que cambia la agenda de un día |

Los errores de negocio responden 400, 404 o 409 en formato ProblemDetails, con el mensaje en español (D-08).

## Reglas de negocio

1. Un turno libre = horario del empleado − descansos − días libres − citas ya tomadas.
2. Los turnos se ofrecen cada 15 minutos y caben completos (la duración del servicio no se corta).
3. **No hay doble reserva**, ni siquiera si dos clientes reservan el mismo turno al mismo tiempo. Se garantiza en la
   base de datos, no solo en el código.
4. No se reserva en el pasado ni con menos de 1 hora de anticipación.
5. El cliente puede cancelar hasta 2 horas antes, con el link de su correo. El negocio puede cancelar en cualquier
   momento.
6. Nada se borra: los servicios y empleados se desactivan y las citas cambian de estado.

## Lo que falta

El proyecto cubre el flujo completo de una reserva, pero no todo lo que necesitaría un negocio real:

- **Producción:** no hay despliegue (D-06). Faltaría modo Production, HTTPS, un usuario de base de datos con menos
  permisos que `sa`, migraciones como un paso aparte y los secretos en un gestor (D-17).
- **Una sola instancia:** la bandeja de salida y el recordatorio suponen una sola instancia de la API (D-14); con
  varias, dos podrían enviar el mismo correo. El límite de intentos del login también vive en la memoria de esa
  instancia (D-30).

## Cómo se construyó

En cuatro semanas, un paso por PR, cada uno con sus pruebas y su decisión anotada:

| Semana | Entrega |
| --- | --- |
| 1 | Dominio y cálculo de disponibilidad con pruebas unitarias. EF Core + SQL Server + migraciones. |
| 2 | API de reservas con la prueba de concurrencia, login del panel con JWT, Swagger. |
| 3 | Página pública de reservas y panel del negocio en Angular. SignalR. |
| 4 | Correos con outbox y recordatorio, diseño, estados de una cita, Docker, GitHub Actions y este README. |
