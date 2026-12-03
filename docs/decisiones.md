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
_Propuesta, pendiente de confirmar._ Cuando el cliente no elige empleado, la cita se asigna al primer empleado que
preste el servicio y tenga ese turno libre, por orden alfabético. Es simple y predecible; una mejora futura es
repartir las citas entre los empleados.
