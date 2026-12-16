# Decisiones

## D-01 · .NET 10 + Angular 22 + SQL Server
Backend en .NET 10 (LTS) con Clean Architecture y frontend en Angular 22, para calzar con las vacantes .NET + Angular. SQL Server porque es la base más pedida en esas vacantes.

## D-02 · Código en inglés, interfaz en español
El código se lee en entrevistas y en equipos internacionales; la interfaz es para negocios en Colombia.

## D-03 · La doble reserva se impide en SQL Server con bloques de 15 minutos
Cada cita ocupa uno o más bloques de 15 minutos, y cada bloque se guarda como una fila `(EmployeeId, SlotStart)`
con un índice único. Si dos clientes reservan el mismo turno al mismo tiempo, los dos pueden pasar las validaciones
del código, pero la base de datos rechaza al segundo. Un `if` en el código no basta: entre la consulta y el guardado
otra petición puede colarse (condición de carrera). Se descartó bloquear toda la tabla o usar transacciones
serializables porque frenan las reservas de todos los empleados, no solo las del turno en disputa.

## D-04 · Un solo negocio, no multi-tenant
La aplicación atiende un solo negocio. Varios negocios en la misma base exigirían filtrar todo por negocio y probar
que ninguno ve los datos de otro, y eso no aporta a lo que el proyecto quiere mostrar (reglas de negocio y
concurrencia). Si hiciera falta más adelante, se agrega un `BusinessId` a las entidades.

## D-05 · Turnos cada 15 minutos, alineados al reloj
Los turnos empiezan a las :00, :15, :30 o :45, y la duración de los servicios y los horarios van en múltiplos de
15 minutos. Así una cita siempre ocupa bloques enteros (D-03) y el cálculo de turnos libres es simple.

## D-06 · Sin despliegue por ahora: GitHub, capturas y README
El proyecto no se despliega en un servidor por ahora. Se muestra en GitHub con un README que explica la arquitectura,
las reglas y las decisiones, con capturas de pantalla, y con docker-compose para que cualquiera lo levante en su
máquina con un solo comando. El despliegue queda como paso opcional al final.

## D-07 · Al cancelar, los bloques se liberan en vez de borrarse
Cada bloque de D-03 tiene un campo `IsReleased`. Al cancelar una cita, sus
bloques se marcan como liberados, y el índice único solo cuenta los no liberados (índice filtrado
`WHERE IsReleased = 0`). Así se cumplen las dos reglas: no hay doble reserva y nada se borra (regla 6), y queda
el historial de qué bloques ocupó cada cita.

## D-08 · Errores de negocio como ProblemDetails (400, 404, 409)
Las reglas lanzan excepciones (`DomainException`, `NotFoundException`, `SlotUnavailableException`) y un solo
`IExceptionHandler` las convierte en respuestas con el formato estándar ProblemDetails (RFC 9457): 400, 404 y 409,
con el mensaje en español en `title`. Así los controllers no tienen try/catch, y el frontend recibe siempre el mismo
formato de error. Un error inesperado responde 500 sin mostrar detalles internos.

## D-09 · "Cualquier empleado" asigna al primero libre, en orden alfabético
Cuando el cliente no elige empleado, la cita se asigna al primer empleado que
preste el servicio y tenga ese turno libre, por orden alfabético. Es simple y predecible; una mejora futura es
repartir las citas entre los empleados.

## D-10 · Login del panel con una tabla propia y un JWT de 8 horas
Las personas del negocio que entran al panel se guardan en una tabla propia, `StaffUsers` (correo, nombre, hash de la
contraseña y si está activo), en vez de usar ASP.NET Core Identity. Identity crea unas siete tablas (roles, claims,
logins externos, tokens) para un negocio con uno o dos usuarios (D-04), y deja escondidos los pasos que el proyecto
quiere mostrar: verificar el hash, armar los claims y firmar el token. Del paquete de Identity solo se usa
`PasswordHasher` (PBKDF2 con sal aleatoria), porque el hash de contraseñas no se programa a mano.

El login devuelve un JWT firmado con HMAC-SHA256 que dura 8 horas, una jornada de trabajo. No hay refresh token: al
vencer, se vuelve a iniciar sesión. Si el correo no existe, la contraseña está mal o el usuario está desactivado, la
respuesta es la misma (401, "Correo o contraseña incorrectos."), para que el login no sirva para averiguar qué correos
tienen cuenta. No hay registro público: en desarrollo el usuario se crea con los datos de ejemplo. Mejoras futuras:
refresh token, roles (dueño y empleado, resuelto en D-25) y limitar los intentos de login (resuelto en D-30).

## D-11 · Angular Material y la API en el mismo origen, sin CORS
El frontend usa Angular Material: trae ya hechos el selector de fecha, el stepper y los formularios accesibles, y es
común en las vacantes .NET + Angular. Así el tiempo va al flujo de reserva y al manejo de errores, no a dibujar
componentes. Se descartaron el CSS propio (toma más tiempo que se vea bien) y Tailwind (llena las plantillas de clases).

El navegador siempre llama a `/api` en el mismo origen de la página. En desarrollo, el servidor de Angular reenvía esas
peticiones a la API con un proxy (`frontend/proxy.conf.json`), y en docker-compose lo hará nginx. Como para el
navegador todo viene del mismo sitio, la API no necesita abrir CORS: una configuración menos que mantener y menos
superficie de ataque.

## D-12 · El token del panel se guarda en sessionStorage
Después del login, el navegador guarda el token en `sessionStorage`. La sesión sigue si se recarga la página, pero se
cierra al cerrar la pestaña, algo útil en el computador de la recepción, que usa más de una persona. Se descartaron:
guardarlo solo en memoria (cada recarga obligaría a volver a entrar) y `localStorage` (la sesión quedaría abierta hasta
8 horas aunque se cierre el navegador).

Como `localStorage`, `sessionStorage` lo puede leer cualquier script de la página, así que un ataque XSS podría robar el
token. Lo reduce que Angular escapa todo lo que muestra en las plantillas. La opción más segura es una cookie HttpOnly,
que JavaScript no puede leer, pero exige cambiar la autenticación de la API (D-10); queda como mejora futura.

El token solo se envía a `/api/panel/...`; la página pública no lo manda aunque haya sesión. Si la API responde 401
(el token venció), el panel cierra la sesión y vuelve al login. El guard de las rutas solo evita mostrar una pantalla
vacía: quien protege los datos es la API.

## D-13 · SignalR solo avisa qué día cambió; el panel vuelve a pedir la agenda
Cuando entra una cita, el servidor manda por SignalR el aviso `AgendaChanged` con la fecha (`"2026-12-10"`), no la cita
completa. Si el panel está mirando ese día, vuelve a pedir la agenda al endpoint de siempre
(`GET /api/panel/appointments`). Así los datos tienen una sola fuente y el panel no tiene que insertar ni ordenar citas
a mano. Además, cancelar una cita o cambiar su estado mandarán el mismo aviso, sin lógica nueva en el panel. El costo
es una petición más por aviso, algo que no se nota en un negocio pequeño.

El hub (`/hubs/agenda`) exige el mismo JWT del panel. El navegador no deja poner el encabezado `Authorization` al abrir
un WebSocket, así que SignalR manda el token en la URL (`?access_token=...`). La API solo lo acepta así en `/hubs`, y
fuera de ahí exige el encabezado: un token en la URL puede quedar en logs o en el historial. El aviso es de mejor
esfuerzo: si falla, la cita ya está guardada y la reserva responde 201 de todos modos; el error queda en el log. La
conexión se reconecta sola, y al volver el panel pide la agenda otra vez por si se perdió algún aviso.

## D-14 · Los correos salen por una bandeja de salida (outbox)
La reserva no envía el correo: lo guarda en la tabla `OutboxEmails`, en la misma transacción que la cita. Un
`BackgroundService` dentro de la API revisa la tabla cada 10 segundos, envía los pendientes y, si el envío falla,
reintenta más tarde (a los 1, 2, 4 y 8 minutos; después de 5 intentos queda en la tabla con su error). Así una caída
del servidor de correo no hace fallar la reserva y ningún correo se pierde: o se guardan la cita y su correo, o no se
guarda ninguna de las dos cosas. La prueba de las 10 reservas simultáneas lo comprueba: queda un solo correo. Se
descartó enviar el correo dentro de la reserva, porque si el envío falla hay que elegir entre perder el correo o hacer
fallar una reserva ya guardada.

Los correos se envían con MailKit (Microsoft desaconseja `System.Net.Mail.SmtpClient` para proyectos nuevos). En
desarrollo el servidor SMTP es Mailpit, que atrapa todos los correos y los muestra en una página web, así que nunca le
llega un correo real a nadie. Los correos enviados no se borran (regla 6): quedan con su fecha de envío. El proceso
supone una sola instancia de la API: con varias, dos podrían enviar el mismo correo.

## D-15 · El link para cancelar lleva un código aleatorio, y en la base solo se guarda su hash
Al reservar, cada cita recibe un código aleatorio de 32 bytes que solo va en el link del correo
(`/cancelar?cita=…&codigo=…`). En la base se guarda su hash SHA-256, nunca el código: si alguien roba la base, no puede
armar links para cancelar citas, igual que con los links de "olvidé mi contraseña" (cierto del todo desde D-29, que
quita el código de los correos ya enviados). Basta SHA-256 (sin un hash lento como PBKDF2) porque el código es aleatorio
y largo: no se puede adivinar probando. La comparación es en tiempo constante. Si la cita no existe o el código no
coincide, la respuesta es la misma (404), así el link no revela qué citas existen.

La página del link primero muestra la cita y pide confirmar, y la cancelación es un POST aparte: los programas de
correo abren los links para revisarlos, y si un GET cancelara, la cita se cancelaría sin que nadie lo pida. La regla de
las 2 horas y la liberación de los bloques (D-07) siguen en la entidad, y el panel se entera por SignalR (D-13).

## D-16 · El recordatorio trae su propio link para cancelar, y los dos links sirven
El recordatorio sale 24 horas antes de la cita y, como dice el alcance, trae el link para cancelar. Por la D-15 solo se
guarda el hash del código, así que el código de la confirmación ya no se puede recuperar. Por eso cada correo con link
recibe su propio código, y los hashes se guardan en la tabla `AppointmentCancellationCodes`: los dos links funcionan y
la D-15 se mantiene igual de segura. Se descartaron: rotar el código (el link de la confirmación dejaría de funcionar
sin aviso) y firmar el link con HMAC (si la clave se filtra, sirve para todas las citas, y no se puede invalidar un
link suelto). La migración pasa a la tabla nueva los hashes que ya existían; una prueba lo comprueba.

Al reservar se calcula `ReminderDueUtc` = inicio − 24 horas. Si se reserva con menos de 24 horas de anticipación no
hay recordatorio, porque la confirmación acaba de llegar. Cada 5 minutos un `BackgroundService` busca las citas
confirmadas a las que ya les toca, las marca con `ReminderQueuedUtc` y pone el correo en la bandeja de salida (D-14),
en la misma transacción: el recordatorio no se repite ni se pierde. Las citas canceladas no reciben recordatorio.

Queda una carrera muy improbable: si el cliente cancela en el mismo instante en que se encola su recordatorio, los dos
cambios se guardan y le llega el recordatorio de una cita cancelada. Se evitaría con un control de concurrencia
optimista (una columna `rowversion` en las citas); se deja como mejora futura.

## D-17 · Docker: una demo para correr en una máquina, con los secretos en un `.env`
El `docker-compose.yml` es un entorno de demostración, no de producción (va con la D-06: no hay despliegue por ahora).
Levanta cuatro contenedores: SQL Server, la API, el frontend servido por nginx y Mailpit. Nginx sirve la página y le
pasa `/api` y `/hubs` a la API (con el WebSocket de SignalR), igual que el proxy de desarrollo de la D-11: el navegador
ve un solo origen y la API sigue sin CORS. La API corre en modo Development para que aplique las migraciones, cree la
barbería de ejemplo y muestre Swagger; quien clone el repositorio lo prueba todo sin instalar .NET, Node ni SQL Server.

Los secretos (la contraseña de SQL Server y la clave del JWT) van en un archivo `.env` que no se sube; en el
repositorio queda `.env.example` con instrucciones. Si falta una variable, compose se detiene antes de arrancar y dice
cuál falta (`${VAR:?mensaje}`). Se descartó dejar valores fijos en el compose: sería un solo comando en vez de dos,
pero un secreto escrito en un archivo público es justo lo que un revisor marca, aunque sea de demostración.

Las dos imágenes se construyen en etapas: se compila con el SDK de .NET o con Node, y a la imagen final solo pasa lo
publicado (el runtime de ASP.NET o nginx). La API corre con el usuario `app`, sin permisos de root. Primero se copian
solo los `.csproj` y el `package.json`, para que la descarga de paquetes quede en caché mientras no cambien las
dependencias. La API espera a que SQL Server responda (`healthcheck` + `depends_on`). Para producción faltaría, entre
otras cosas: modo Production, HTTPS, un usuario de base de datos con menos permisos que `sa`, migraciones como un paso
aparte y los secretos en un gestor (Key Vault o similar) en vez de un archivo.

## D-18 · El diseño: una marca propia y la agenda como vista de día
El portafolio se juzga en los primeros segundos, y con el tema de Material por defecto la agenda se veía como una
tabla genérica. El negocio de ejemplo pasa a llamarse "Barbería La Navaja" y el nombre sale de la configuración
(`Business:Name`), no del código: la página lo pide a `GET /api/business` y los correos lo usan como firma. El tema
sigue siendo Angular Material (M3), con paletas generadas a partir de un azul tinta y un cobre
(`ng generate @angular/material:theme-color`); no se agregó otra librería de componentes.

La agenda del panel se dibuja como en Google Calendar: una columna por empleado, las horas a la izquierda, lo que
está fuera del horario rayado, cada cita con el alto de su duración y el color de su estado, y una línea en la hora
actual. Para eso el endpoint del panel cambió a `GET /api/panel/agenda`, que devuelve, además de las citas, cada
empleado con su horario de ese día ya sin descansos. El horario lo calcula `Employee.GetWorkingIntervals`, la misma
regla que usan los turnos libres, así que la pantalla nunca contradice lo que se puede reservar. Un empleado
desactivado aparece solo si tiene citas ese día, para que ninguna cita quede sin columna; una prueba lo comprueba.

Las posiciones (alto, posición, rango de horas) se calculan en funciones puras, con sus propias pruebas. Las horas se
leen tal como vienen en la respuesta, con el desfase del negocio, y nunca se pasan a la zona del navegador: alguien que
abre el panel desde otro país ve la agenda en la hora del negocio. Se descartó una librería de calendario (FullCalendar
y similares): para un solo día con columnas por empleado bastan CSS grid y posiciones absolutas, y así no se agrega una
dependencia grande ni una licencia que revisar (la vista por recursos de FullCalendar es de pago).

## D-19 · CI con GitHub Actions: todas las pruebas, el frontend y las imágenes, en cada PR
En cada PR hacia `main` y en cada push a `main`, GitHub Actions corre tres trabajos en paralelo. **Backend:** compila
y corre todas las pruebas, también las de integración: las máquinas Linux de GitHub traen Docker, así que
Testcontainers levanta un SQL Server real y corre la prueba de las 10 reservas simultáneas, que es la que garantiza la
regla más importante del proyecto (D-07). **Frontend:** `npm ci`, compilación de producción (falla si un componente
pasa el presupuesto de tamaño) y las pruebas de Vitest. **Docker:** revisa que el compose sea válido y construye las
dos imágenes, sin subirlas a ningún registro: así un Dockerfile roto se ve en el PR y no cuando alguien clona el
repositorio.

Se descartó correr solo las pruebas unitarias para que el CI fuera más rápido: se saltaría justo la prueba de
concurrencia contra la base. Los paquetes de NuGet, los de npm y las capas de Docker quedan en caché entre corridas.
Si llega otro push a la misma rama, la corrida anterior se cancela. El workflow solo tiene permiso de lectura sobre el
repositorio. No hay despliegue (D-06). Que un PR no se pueda fusionar con el CI en rojo se configura en GitHub, en
las reglas de la rama `main`.

## D-20 · El negocio cambia el estado de una cita con un endpoint por acción
Desde el detalle de una cita en el panel, el negocio la marca como atendida o como "no asistió", o la cancela. Cada
acción tiene su endpoint (`POST /api/panel/appointments/{id}/attended`, `/no-show` y `/cancel`), y cada uno llama a su
método de la entidad, donde ya estaban las reglas: solo cambia una cita confirmada (atendida, no asistió y cancelada
son estados finales), y atendida o no asistió solo desde la hora de inicio. Se descartó un `PATCH` con el estado nuevo:
el cliente podría pedir cualquier estado (por ejemplo, volver una cancelada a confirmada) y habría que traducir cada
uno a su regla con un `switch` en Application. Con un endpoint por acción, un cambio que no existe ni siquiera se puede
pedir. Es como ya funcionaba la cancelación del cliente (D-15).

Si el negocio cancela, el turno vuelve a quedar libre (D-07) y al cliente le llega un correo con una disculpa y el
link para reservar otra: sin ese aviso llegaría a una cita que ya no existe. El correo va a la bandeja de salida en la
misma transacción que la cancelación (D-14). Después de cada cambio, los demás paneles abiertos en ese día se
actualizan por SignalR (D-13). En el panel, "Atendida" y "No asistió" quedan desactivados hasta la hora de la cita, y
cancelar pide confirmación porque no se puede deshacer; si alguien se salta la pantalla, la API responde 400. No se
guarda quién hizo cada cambio: un registro de auditoría queda como mejora futura (se hizo en D-24).

## D-21 · El negocio configura servicios, empleados y horarios desde el panel
Las reglas ya estaban en el dominio (nombre, duración en bloques de 15 minutos, precio, horario por día, descansos
dentro del horario, días libres); faltaban la API del panel y las pantallas. Se hace en tres pasos, uno por PR:
servicios; empleados y los servicios que presta cada uno; y el horario de cada empleado. El panel tiene un menú con
sus secciones (Agenda, Servicios, Empleados). Nada se borra (regla 6): servicios y empleados se desactivan.

El horario semanal se guarda completo con un `PUT /api/panel/employees/{id}/schedule`: la pantalla edita la semana
como un formulario y la guarda de una vez, y Application aplica los métodos de la entidad día por día, así que las
reglas siguen ahí. Se descartó un endpoint por cada hora y cada descanso: la pantalla haría muchas llamadas y una
semana podría quedar guardada a medias. Los días libres sí van uno por uno, porque se agregan de a uno.

Si un cambio deja por fuera citas confirmadas (desactivar un empleado, darle un día libre o cambiarle el horario), la
API responde 409 con la lista de esas citas, y el negocio las cancela primero desde la agenda (D-20). Se descartó
guardar el cambio y solo advertir: es fácil ignorar la advertencia, y el cliente llegaría a una cita que el negocio ya
no espera. Cambiar la duración o el precio de un servicio, o desactivarlo, no afecta las citas ya reservadas, porque
cada cita guarda su propio horario; un servicio inactivo solo deja de poderse reservar. Esa revisión se hace antes de
buscar turnos: sin ella, el cliente recibía "ese turno ya no está libre" (409) en vez del motivo real.

El 409 es un ProblemDetails como los demás errores (D-08), con una extensión `appointments`: id, inicio, fin, servicio
y cliente de cada cita, y el panel enlaza cada una a su día en la agenda (`/panel?fecha=…`). Solo cuentan las citas
confirmadas que todavía no empiezan; las pasadas que nadie marcó como atendidas no bloquean nada. Quitarle un
servicio a un empleado se trata igual que desactivar un servicio: sus citas ya reservadas siguen, y solo deja de
recibir reservas nuevas de ese servicio. Si alguien con la página abierta elige a un empleado que ya no atiende, la
API responde 400 con el motivo real (`Employee.EnsureCanServe`), no "no hay turnos" ni un 409.

En el horario, la semana llega completa y Application la aplica sobre la entidad: quita el horario de los 7 días y
vuelve a poner cada día con sus descansos. Si una regla falla a mitad de camino, no se guarda nada, porque el cambio
solo vive en memoria hasta el `SaveChanges`. Para el 409 se comparan las citas que cabían antes del cambio con las que
caben después: una cita que ya estaba por fuera (por ejemplo, de datos viejos) no bloquea un cambio que no tiene que
ver con ella. No se puede dar un día libre en una fecha pasada; quitar un día libre nunca bloquea, porque solo agrega
horas. Si se agrega un día libre con cambios de la semana sin guardar, la pantalla los conserva.

No hay roles: cualquier usuario del panel puede configurar (los roles llegaron en D-25). Si dos personas editan lo
mismo a la vez, se guarda lo último (resuelto en D-27).

## D-22 · La agenda de la semana muestra a un empleado a la vez
El panel tiene una vista de semana además de la del día, en la misma pestaña Agenda: un selector Día/Semana cambia de
una a otra sin perder la fecha (`/panel?fecha=…` y `/panel/semana?fecha=…`). La semana va de lunes a domingo, como se
cuenta en Colombia, y la API la calcula a partir de cualquier día (`BusinessCalendar.WeekStartOf`): el panel pide
`GET /api/panel/agenda/week?date=…` y no tiene que saber dónde empieza.

Se muestra un empleado a la vez, con una columna por día, su horario sombreado y sus días libres. Como la base no deja
que un empleado tenga dos citas a la vez (regla 1), los bloques nunca se pisan y cada uno se lee completo. Se descartó
mostrar a todos los empleados juntos, con un color por empleado: con tres o más, las citas que coinciden quedan
angostas y hay que pasar el mouse para leerlas. Es lo mismo que hacen las apps de reservas para barberías y
peluquerías.

La API devuelve la semana de todos los empleados en una sola respuesta, igual que la del día: cada empleado con su
horario de cada día (sin descansos ni días libres) y todas las citas de la semana. Cambiar de empleado no vuelve a
pedir nada, y un aviso de SignalR (D-13) de cualquier día de esa semana la vuelve a pedir completa. Los límites de la
semana se calculan en la zona del negocio: una cita del domingo a las 7:30 p. m. en Bogotá ya es lunes en UTC, pero
sigue siendo de esa semana. Un empleado inactivo que tenía citas esa semana sigue apareciendo, sin horario.

El detalle de la cita (con los cambios de estado de D-20) y el indicador "En vivo" pasaron a ser componentes propios,
para que las dos vistas usen los mismos.

## D-23 · Concurrencia optimista en las citas: el segundo cambio no se guarda
La D-16 dejó pendiente una carrera: el proceso del recordatorio lee una cita confirmada y, antes de guardarla, el
cliente la cancela. Como cada uno actualiza columnas distintas (`ReminderQueuedUtc` y `Status`), los dos `UPDATE` se
guardaban y al cliente le llegaba el recordatorio de una cita cancelada. Lo mismo pasaba si el cliente y el negocio
cancelaban a la vez: la cita quedaba cancelada dos veces y al cliente le llegaban dos correos.

`Appointments` tiene ahora una columna `rowversion` (`Version`), que SQL Server cambia cada vez que se actualiza la
fila. EF la agrega al `WHERE` de cada `UPDATE`: si otro cambio se guardó primero, no se actualiza ninguna fila y el
segundo falla. En EF es una propiedad oculta (*shadow property*), así que el dominio no se entera de que existe. El
repositorio convierte el `DbUpdateConcurrencyException` de EF en `ConcurrencyConflictException`, que es de
Application. La creación de citas no cambia: un `INSERT` no compara versiones, y la doble reserva la sigue impidiendo
el índice único de los bloques (D-03).

Quién pierde decide qué pasa:
- **Una persona** (el cliente con su link o el negocio en el panel) recibe un 409 con "La cita acaba de cambiar.
  Vuelve a cargar la página para ver cómo quedó." No se reintenta solo: el cambio que ganó puede hacer que el suyo ya
  no tenga sentido (no se cancela una cita ya cancelada), y quien la mira decide con el estado nuevo.
- **El recordatorio** no guarda nada de esa cita y termina la vuelta. Los cambios que no se guardaron siguen en ese
  `DbContext`, así que seguir con el lote los volvería a intentar. La siguiente vuelta (5 minutos después, con un
  scope nuevo) vuelve a leer la cita; si quedó cancelada, ya no le toca recordatorio.

Se descartó bloquear la fila al leerla (`UPDLOCK`): obliga a abrir una transacción en cada lectura y alarga los
bloqueos por algo que casi nunca pasa. La concurrencia optimista no cuesta nada cuando no hay choque.

Las pruebas provocan la carrera siempre, no por suerte: una bandeja de salida de prueba ejecuta la cancelación real del
cliente, por otra conexión, en el instante en que el otro flujo ya leyó la cita y encola su correo. Contra el código de
antes, esas pruebas fallan.

Sigue habiendo un caso que no es una carrera: si el cliente cancela después de que el recordatorio se encoló, pero
antes de que la bandeja lo envíe (máximo unos 10 segundos), el recordatorio sale. Cuando se encoló, la cita sí estaba
confirmada; es igual que cancelar justo después de recibirlo.

## D-24 · Cada cita guarda el historial de sus estados: qué, cuándo y quién
La D-20 dejó pendiente saber quién cambió el estado de una cita. Ahora cada cita tiene un historial
(`AppointmentStatusChange`): una fila por cambio, con el estado en que quedó, la hora (UTC) y el usuario del panel que
lo hizo, o ninguno si fue el cliente. La reserva es la primera fila: la cita queda confirmada por el cliente. Las filas
solo se agregan; ninguna se actualiza ni se borra (regla 6).

El historial es parte de la entidad y se escribe en el mismo método que cambia el estado (`ChangeStatus`), que es
privado: no hay forma de cambiar el estado sin dejar la fila. Por eso los métodos del negocio piden ahora quién hace el
cambio (`CancelByBusiness(staffUserId, nowUtc)`, `MarkAttended` y `MarkNoShow` igual) y los del cliente no. Se guarda
en su propia tabla (`AppointmentStatusChanges`), como los bloques y los códigos (D-03, D-15). Agregar una fila no cambia
la versión de la cita (D-23), pero todo cambio de estado actualiza la fila de la cita, así que la concurrencia
optimista sigue cubriéndolo: si dos cambios chocan, ninguno de los dos deja historial a medias.

Quién hizo el cambio sale del claim `sub` del token (D-10), no de algo que mande el panel: así nadie puede firmar un
cambio a nombre de otro. La API ya no traduce los claims a los nombres largos de .NET (`MapInboundClaims = false`), para
leer `sub` tal cual viene en el token.

Se descartó una tabla de auditoría genérica, llenada por EF con cada columna que cambia en cualquier tabla: registra
todo, pero dice "Status pasó de Confirmed a Cancelled", no "Cancelada por Marta", y quedaría por fuera del dominio,
sin pruebas de sus reglas. Solo se registran los cambios de estado; el recordatorio no, porque no cambia la cita para
el negocio.

El panel muestra el historial en el detalle de la cita, del más viejo al más nuevo ("Reservada por el cliente",
"Cancelada por Marta Ruiz"), con la hora en la zona del negocio. Viene en la misma respuesta de la agenda, con el
nombre de cada usuario ya buscado: abrir el detalle no pide nada más, y después de un cambio la agenda se vuelve a
pedir y llega con la fila nueva. Las citas guardadas antes de esta migración no tienen historial y el panel lo dice. No
se reconstruye: de esas citas no se sabe quién hizo cada cambio, e inventarlo sería peor que no tenerlo.

## D-25 · Dos roles en el panel: el dueño configura, el personal atiende
Hasta ahora cualquier usuario del panel podía cambiar servicios, empleados y horarios (D-21). Ahora cada usuario tiene
un rol (`StaffRole`):
- **Dueño (`Owner`):** todo el panel.
- **Personal (`Staff`):** la agenda del día y de la semana, y los cambios de estado de las citas (atendida, no asistió,
  cancelar). Cancelar también: es lo que hace la recepción cuando un cliente llama.

Es lo que usan las apps de reservas para barberías y peluquerías. Se descartó un tercer rol de empleado que solo vea
sus propias citas: habría que vincular cada usuario del panel con un empleado, y un negocio pequeño casi siempre tiene
una sola pantalla en la recepción.

El rol va en el token (claim `role`) y la API lo revisa con una política de autorización (`OwnerOnly`) puesta en los tres
controllers de configuración completos, no endpoint por endpoint: un endpoint nuevo de configuración queda protegido sin
acordarse de nada. El personal recibe 403 con "Tu usuario no tiene permiso para esto. Pídeselo al dueño del negocio.",
antes de que se lea el cuerpo o se busque el id. El login también devuelve el rol, y el panel lo usa solo para no
mostrar lo que el usuario no puede abrir: esconde las pestañas Servicios y Empleados, y si alguien escribe la dirección,
lo devuelve a la agenda. Quien protege los datos es la API.

Los usuarios que ya existían quedan como dueños: hasta ahora todos configuraban, así que nadie pierde acceso. La
migración se editó a mano para eso (EF ponía un rol vacío) y tiene su prueba, como la de D-16. Una sesión guardada en
el navegador antes de este cambio no trae rol, y el panel pide iniciar sesión otra vez en vez de adivinarlo. Los datos
de prueba agregan un usuario del personal (`recepcion@barberia.com`).

Queda para el siguiente paso, con la pestaña Usuarios: hoy el rol y si el usuario está activo se leen del token, que
dura 8 horas (D-10). Cuando el dueño pueda cambiarle el rol a alguien o desactivarlo, ese cambio tiene que notarse de
inmediato, no cuando venza el token.

## D-26 · El dueño administra los usuarios del panel, y cada petición revisa al usuario en la base
Con los roles (D-25) faltaba poder agregar a alguien: solo existía el usuario de los datos de prueba. Ahora el panel
tiene una pestaña Usuarios, solo para el dueño, con la misma forma que Servicios y Empleados:
- **Crear** un usuario con nombre, correo, rol y una contraseña inicial, que el dueño le pasa a la persona.
- **Editar** nombre, correo y rol, y **cambiarle la contraseña** (por ejemplo, si la olvidó).
- **Desactivarlo** y volverlo a activar. Nada se borra (regla 6): sus cambios de estado siguen en el historial (D-24).

Reglas: la contraseña tiene al menos 8 caracteres (`StaffUser.EnsureValidPassword`, en el dominio, porque después del
hash ya no se puede revisar); el correo no se repite, sin importar mayúsculas (409, y si dos se crean a la vez lo
decide el índice único); y **nadie puede desactivarse ni cambiarse el rol a sí mismo** (400). Esa última regla es
también la que impide que el negocio se quede sin dueño: solo un dueño activo llega a esta pantalla y no puede quitarse
el rol, así que siempre queda por lo menos él. Se descartó contar los dueños activos antes de cada cambio: es otra
consulta y otra regla para cuidar lo mismo.

**Un cambio se nota de inmediato.** En D-25 el rol se leía del token, que dura 8 horas: un usuario desactivado o al que
le quitaron el rol de dueño seguía igual hasta que venciera. Ahora, después de validar la firma, la API busca al usuario
por su id (`OnTokenValidated`, una búsqueda por clave primaria por petición): si ya no está activo responde 401 y el
panel vuelve al login, y el rol que vale es el de la base, no el que se escribió en el token. Se descartaron tokens más
cortos con renovación: siguen dejando una ventana, y agregan un endpoint y un token de renovación que guardar. El
token sigue llevando el rol, pero solo como dato; el panel lo usa para saber qué pestañas mostrar hasta el siguiente
login, y si se equivoca, la API responde 403.

Cambiar la contraseña no cierra las sesiones que ya estaban abiertas con la anterior: el token sigue siendo válido
hasta que venza o hasta que el usuario se desactive. Si la contraseña se filtró, el dueño desactiva al usuario (cierra
la sesión de inmediato), le pone otra y lo vuelve a activar (cambió en D-28: ahora sí las cierra). Una conexión de SignalR ya abierta tampoco se corta al
desactivar: solo recibe avisos de que cambió un día, sin datos, y el siguiente pedido de la agenda ya responde 401.

Queda como mejora futura que cada persona cambie su propia contraseña (resuelto en D-28) o la recupere por correo (resuelto en D-29).

## D-27 · Al editar la configuración se manda la versión que se leyó: si alguien guardó antes, 409
Desde D-21, si dos personas abrían el mismo servicio, empleado o usuario y las dos guardaban, quedaba lo último que
llegó y el primer cambio se perdía sin que nadie se enterara. Con D-26 hay más de una persona con el rol de dueño, así
que el caso deja de ser teórico.

Se usa la misma columna `rowversion` de D-23, ahora en `Services`, `Employees` y `StaffUsers`. La diferencia con las
citas es que aquí la lectura y el guardado están en **peticiones distintas**: el formulario se abre en una y se guarda
minutos después en otra. Por eso la versión viaja al panel: cada DTO de administración la trae (en base64, un texto
opaco para el cliente) y cada `PUT` la devuelve. Al guardar, la versión recibida se pone como valor original de la
propiedad, así que EF la usa en el `WHERE` del `UPDATE` y es SQL Server el que compara, también contra quien guarde
entre la lectura y el guardado de esa misma petición. Si no coincide, 409 con "Alguien más guardó cambios aquí mientras
editabas…" y no se guarda nada.

Application no sabe qué es una `rowversion`: pide la versión y la exige a través de `IEntityVersions`, que implementa
Infrastructure (`EntityVersions`). Un `PUT` sin versión es un 400: el cliente tiene que mandar la que leyó; si no, la
regla se podría saltar sin querer. Una versión mal formada se trata como un cambio de otro (409).

Qué la cambia y qué la exige:
- **Solo los `PUT` (editar) la exigen.** Activar, desactivar y agregar o quitar un día libre son órdenes completas en sí
  mismas ("desactívalo"), no un formulario que reemplaza lo que había, así que no pisan nada que otro haya escrito.
- **Todo cambio de la fila la cambia.** El horario, los descansos, los días libres y los servicios de un empleado son
  columnas JSON de su fila (D-21), así que también cambian su versión. Es conservador: si alguien le cambia el nombre a
  un empleado mientras otra persona edita su horario, el horario responde 409 aunque no se pisaran. Se prefirió eso a
  versionar cada parte por separado, que daría más columnas para un caso que casi no pasa.
- La página del horario agrega días libres sin perder la semana que se está editando (D-21). Después de agregarlo,
  recarga el horario y toma la versión nueva, así que la semana se guarda sin chocar consigo misma.

Después de un 409, el panel muestra el aviso y no recarga solo: en el horario, recargar tomaría la versión nueva y el
siguiente guardado pisaría el cambio del otro, que es justo lo que se quiere evitar. La persona recarga, ve cómo quedó y
repite su cambio.

Se descartó usar el encabezado `If-Match` con un `ETag`, que es lo estándar en HTTP: la lista devuelve varias filas, cada
una con su versión, y el `ETag` es uno por respuesta. Llevarla en el cuerpo es igual de seguro y más simple para el
panel.

## D-28 · Cada persona cambia su contraseña, y cambiarla cierra las sesiones abiertas con la anterior
Con D-26 solo el dueño cambiaba contraseñas, así que siempre había otra persona que conocía la de cada usuario. Ahora
cualquiera, dueño o personal, cambia la suya desde la barra del panel (`PUT /api/panel/account/password`).

**Se pide la contraseña actual.** El computador de la recepción lo usa más de una persona (D-12): sin eso, una sesión
que quedó abierta bastaría para quedarse con la cuenta. Por la misma razón, el dueño ya no puede ponerse una contraseña a
sí mismo desde la pestaña Usuarios (400): sería la forma de saltarse la actual. Si la actual no es correcta, la
respuesta es 400 y no 401, porque la sesión sí es válida y el panel la cierra cuando recibe un 401.

**Cambiarla cierra las demás sesiones**, también cuando la cambia el dueño. Esto reemplaza lo que decía D-26, donde
seguían abiertas hasta 8 horas: si alguien cambia su contraseña porque se la robaron, quien la robó no puede seguir
adentro. `StaffUser` tiene un número, `SessionVersion`, que sube con cada cambio de contraseña; el token lleva el que
había al iniciar sesión, y si ya no coincide la API responde 401. No cuesta ninguna consulta extra, porque la API ya
buscaba al usuario en cada petición (D-26). La sesión que hace el cambio recibe un token nuevo en la misma respuesta y
sigue abierta.

Se descartó guardar la fecha del cambio y compararla con la de emisión del token: el token la lleva en segundos, y una
sesión abierta en el mismo segundo del cambio quedaría mal clasificada. También una tabla de sesiones, que permitiría
cerrar una sola pero es otra tabla que consultar y limpiar. Usar la `rowversion` de la fila (D-27) cerraría las sesiones
con cualquier cambio, hasta el de un nombre.

Los tokens emitidos antes de este cambio no llevan el número: al actualizar, todos inician sesión otra vez. En el panel,
una petición que iba en camino con el token anterior puede recibir un 401 justo después del cambio; el interceptor solo
cierra la sesión si el token rechazado es el que sigue en uso.

Sigue pendiente recuperar la contraseña por correo (resuelto en D-29) y limitar los intentos fallidos, tanto en el login
(D-10) como aquí (resuelto en D-30).

## D-29 · La contraseña se recupera con un link de un solo uso, que vence en 30 minutos
En el login hay un "¿Olvidaste tu contraseña?". La persona escribe su correo, le llega un link
(`/panel/restablecer?codigo=…`) y elige una contraseña nueva. Abrir el link no cambia nada: el cambio es un POST, porque
los programas de correo abren los links para revisarlos (igual que en D-15). Al terminar no se inicia sesión sola: se
vuelve al login.

**El código** es el mismo de D-15 (32 bytes aleatorios, en la base solo su hash SHA-256). La clase pasó a llamarse
`LinkCode` y a `Domain.Common`, porque ya no es solo de las citas. Cada link es una fila de `PasswordResets`. Se descartó
guardarlo en columnas de `StaffUsers`: pedir un link no exige sesión, y cualquiera podría cambiar la versión de esa fila
(D-27) y hacer fallar con 409 a quien la esté editando.

**Un solo uso, sin marcarlo como usado.** Cada link guarda la `SessionVersion` del usuario (D-28), que sube con cada
cambio de contraseña, y solo vale mientras coincida. Así, usar un link invalida ese y todos los demás que se hayan
pedido, y también los invalida que la contraseña cambie por otro camino. Si el mismo link se usa varias veces a la vez,
la `rowversion` de D-27 deja pasar solo a uno; una prueba lo comprueba. También cierra las sesiones abiertas, por D-28.

**No revela quién tiene cuenta.** Pedir el link responde 204 exista o no el correo, y la página dice "si es de un
usuario del panel…". Un usuario desactivado tampoco lo recibe. Queda una diferencia de pocos milisegundos, porque
guardar el correo toma tiempo; se acepta para un panel de este tamaño. A un mismo usuario se le envía como mucho un link
cada 2 minutos, para que nadie le llene el buzón a otra persona.

**La bandeja de salida guardaba los códigos.** D-15 decía que quien robara la base no podría armar links, pero el cuerpo
de cada correo (D-14) quedaba guardado con su link completo. Ahora, al marcar un correo como enviado, se reemplaza el
código por "(oculto)": queda el historial de qué se envió, sin nada que se pueda usar. Vale también para los links de
cancelar. Mientras el correo está pendiente, el código sigue ahí, porque hace falta para enviarlo: son unos segundos, o
unos minutos si el servidor de correo falla. Los correos enviados antes de este cambio no se tocaron.

## D-30 · Cinco contraseñas equivocadas y hay que esperar; el login tarda lo mismo exista o no el usuario
Hasta ahora se podían probar contraseñas sin límite. Ahora cada usuario tiene 5 intentos cada 15 minutos. Después, el
login responde 429 con la espera en `Retry-After`, y no revisa ninguna contraseña, ni la correcta: si la aceptara, se
podría seguir probando. Entrar bien pone la cuenta en cero. El cambio de la contraseña propia (D-28) comparte el límite,
porque también pide la actual.

- **Se cuenta antes de revisar, no después.** Si se contara al fallar, 20 intentos enviados a la vez pasarían todos antes
  de que fallara el primero. Una prueba manda 20 y comprueba que solo se revisan 5.
- **Se cuenta por usuario, no por el correo escrito.** SQL Server toma por iguales correos que no lo son letra por letra
  (por ejemplo, con una "ｂ" de ancho completo), así que cada variante habría dado 5 intentos más.
- **Un correo sin cuenta también se bloquea.** Si no, el 429 revelaría qué correos la tienen (D-10).

**El tiempo también contaba quién tiene cuenta.** Si el correo no existía, el login respondía sin calcular ningún hash,
mucho más rápido. Ahora siempre se revisa una contraseña: sin usuario, contra un hash de relleno con el mismo costo.
Medido en la API con 64 intentos de cada tipo, la mediana es de unos 85 ms en los dos casos.

Limitar por usuario tiene un costo: alguien que sepa un correo puede bloquearle el login a esa persona fallando a
propósito. Se acepta porque la espera es corta, las sesiones abiertas siguen funcionando y quien quedó bloqueado puede
entrar enseguida con el link de D-29: al cambiar la contraseña, la cuenta vuelve a cero. Se descartó limitar por
dirección IP: en el negocio todos salen por la misma, y detrás de nginx habría que confiar en un encabezado para
conocerla. Protegería de probar una misma contraseña con muchos usuarios, pero aquí son unos pocos.

La cuenta vive en memoria: se pierde al reiniciar la API y supone una sola instancia, como la bandeja de salida (D-14).
Se descartó guardarla en `StaffUsers`, porque cada intento de un desconocido cambiaría la versión de la fila (D-27).
