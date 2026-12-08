# Informe de Auditoría Técnica — API .NET «Comisariato»

**Asignatura:** Práctica en Gestión de la Información  
**Integrante (.NET):** Ariel Gonzalo Moreira Macías  
**Repositorio:** `https://github.com/JohnSteven329/Taller-Integracion-Comisariato.git`  
**Rama de auditoría:** `audit/dotnet-api`  
**Estado auditado («antes»):** tag `audit-before-dotnet` → commit `7c554e1`  
**Corrección aplicada:** commit `e9a9f30`  
**Fecha de la auditoría:** 8 de diciembre de 2026  
**Base de datos:** PostgreSQL 18 (instancia aislada, puerto 5433, cargada desde `database/Comisariato_demo.sql`)  
**Runtime:** .NET SDK 8.0.428 en contenedor `mcr.microsoft.com/dotnet/sdk:8.0`

> Esta auditoría cubre únicamente la implementación **.NET**. La implementación Java la audita el otro integrante en la rama `audit/java-api`.

---

## 1. Resumen ejecutivo

Se auditaron los siete bloques de la actividad contra el código real de `dotnet-api`, no contra la documentación. La guía menciona «39 ítems», pero la tabla del documento contiene **43 ítems** (A: 8, B: 7, C: 10, D: 4, E: 5, F: 4, G: 5); se auditaron los 43.

**Resultado del estado original:**

| Estado | Ítems | Bloques donde aparecen |
|---|---:|---|
| Cumple | 36 | B, C, D, E, F, G y parte de A |
| Parcial | 5 | A1, A2, A5, A8 y B4 |
| No cumple | 2 | A3 y A4 |
| **Total** | **43** | |

**Después de las correcciones:** **43/43 Cumple**, de los cuales cuatro se acreditan con equivalencia PostgreSQL/Npgsql (A4, A5, B4 y E4) y quedan explicados en el informe.

El hallazgo crítico estuvo en el **bloque A (gestión de conexiones)**: la aplicación usaba el pool por defecto de Npgsql, no configuraba `Timeout` ni `Connection Idle Lifetime`, y la forma de arranque documentada con `ConnectionStrings__DefaultConnection` reemplazaba la cadena de `appsettings.json`, por lo que el `Maximum Pool Size=20` que existía en el archivo **ni siquiera se aplicaba en ejecución**. Se corrigió con una sección `NpgsqlPool` independiente de la cadena de credenciales, se añadió validación `SELECT 1` al arrancar y se documentaron los valores.

La API ya era sólida en arquitectura, endpoints, transacciones, manejo de errores, seguridad y documentación; por eso el esfuerzo se concentró en el bloque A y en **demostrar con evidencia de ejecución** los ítems que antes solo se podían afirmar leyendo el código.

---

## 2. Metodología y entorno

### 2.1. Enfoque

1. **Congelar el estado original:** se creó el tag `audit-before-dotnet` sobre `main` (`7c554e1`) y se guardaron hashes SHA-256 de todos los archivos .NET antes de editar.
2. **Auditoría estática:** revisión de `Program.cs`, `appsettings*.json`, `.csproj`, controladores, servicios, repositorios, DTOs, middleware, políticas Polly y pruebas xUnit.
3. **Auditoría dinámica:** se levantó una instancia PostgreSQL 18 aislada y la API en el puerto 5080; se ejecutaron los escenarios de los bloques C, D, E y G, más la prueba de fugas del bloque A8.
4. **Corrección:** se aplicó un cambio acotado en `Program.cs`, `appsettings.json`, `appsettings.example.json`, un servicio de validación nuevo y el README.
5. **Verificación posterior:** se reconstruyó, se ejecutaron las 5 pruebas xUnit y se repitieron todos los escenarios.

### 2.2. Entorno aislado

| Componente | Detalle |
|---|---|
| PostgreSQL | Contenedor `postgres:18`, puerto `5433`, base `comisariato`, cargada con `database/Comisariato_demo.sql` |
| API .NET | Contenedor `mcr.microsoft.com/dotnet/sdk:8.0`, `dotnet run`, `http://127.0.0.1:5080` |
| Credenciales de prueba | Solo en variable de entorno local; no se versionaron |
| Herramientas | `curl`, `jq`, `psql` (dentro del contenedor), `git` |

### 2.3. Evidencia

Las salidas completas están en `docs/evidencias/auditoria-dotnet/` (`antes/`, `despues/` y `capturas/`). Esa carpeta está excluida por `.gitignore`, por lo que **no se versiona**; se entrega junto con el informe. Las capturas definitivas se generaron contra la API corregida: `capturas/yaak/` (cliente Yaak), `capturas/terminal/` (comandos, código, PostgreSQL y logs) y `capturas/browser/` (Swagger UI). Los identificadores de venta y los PID de PostgreSQL pueden variar entre reinicios de la API; lo relevante es el comportamiento mostrado.

| Archivo | Contenido |
|---|---|
| `antes/00-git-antes.txt` | Commit, tag y hashes del estado original |
| `antes/01-configuracion-antes.txt` | `appsettings*.json`, `.csproj` y `Program.cs` originales con número de línea |
| `antes/02-codigo-conexiones-antes.txt` | Patrones de conexión encontrados antes |
| `antes/03-build-test-antes.txt` | `dotnet build` y `dotnet test` originales (5/5) |
| `antes/04-a8-conexiones-antes.txt` | `pg_stat_activity` antes/después de 10 requests |
| `antes/05-transacciones-rollback-antes.txt` | Pruebas de rollback, commit, 500 y logs |
| `despues/01-pool-arranque-despues.txt` | Configuración efectiva del pool y `SELECT 1` al arrancar |
| `despues/03-build-test-despues.txt` | Build 0 errores/0 warnings y tests 5/5 |
| `despues/04-a8-conexiones-despues.txt` | Prueba A8 con `application_name='Comisariato.Api'` |
| `despues/05-transacciones-rollback-despues.txt` | Rollback, commit, 500 y logs posteriores |
| `despues/06-logging-despues.txt` | Logs INFO de venta exitosa y ERROR de fallo |
| `despues/07-codigo-estatico-despues.txt` | Evidencia estática de los siete bloques |
| `capturas/yaak/` | 15 capturas del cliente Yaak con C1-C10 y G4 |
| `capturas/terminal/` | 18 capturas de configuración, código, PostgreSQL, logs y pruebas |
| `capturas/browser/` | Captura de Swagger UI con los 5 endpoints |
| `docs/auditoria/yaak-auditoria-dotnet.json` | Exportación del workspace Yaak con 15 peticiones (reproducible) |

> **Nota sobre `sys.dm_exec_connections`:** la guía usa SQL Server. En PostgreSQL el equivalente es `pg_stat_activity` (vistas `pg_stat_connections` no existen con ese nombre); la prueba se hizo con `pg_stat_activity`, filtrando por `application_name='Comisariato.Api'`.

> **Nota sobre A4:** el requisito compara el lifetime del cliente con el timeout de inactividad del servidor. En PostgreSQL `idle_session_timeout` está desactivado por defecto (`0`), así que no existe ese corte del servidor; por eso A4 se acredita de forma adaptada con `Connection Idle Lifetime=240` (parámetro distinto de `Connection Lifetime`), que acota el tiempo que una conexión permanece ociosa en el pool.

---

## 3. Resultados por bloque

**Leyenda:** ✅ Cumple · 🟡 Parcial · ❌ No cumple · ✅ Cumple (adaptado) = equivalente PostgreSQL/Npgsql documentado. La columna «Después» refleja el estado tras el commit `e9a9f30`.

### Bloque A — Gestión de conexiones

| # | Ítem | Antes | Después | Evidencia |
|---|---|---|---|---|
| A1 | Pool activo en la configuración | 🟡 Parcial | ✅ Cumple | `NpgsqlPool:Pooling=true` y log `Pool PostgreSQL: Pooling=True`. Antes funcionaba por el valor por defecto de Npgsql, pero no era explícito. |
| A2 | `Max Pool Size` configurado y justificado | 🟡 Parcial | ✅ Cumple | `MaximumPoolSize=20` en `NpgsqlPool`, justificación en README y log `MaxPool=20`. **Antes** el valor estaba en `appsettings.json`, pero la variable `ConnectionStrings__DefaultConnection` lo reemplazaba y se perdía. |
| A3 | `Connection Timeout` configurado | ❌ No cumple | ✅ Cumple | `ConnectionTimeoutSeconds=10` y log `ConnectionTimeout=10s`. Antes Npgsql usaba el default de 15 s sin declararlo. |
| A4 | Lifetime menor que el idle timeout del servidor | ❌ No cumple | ✅ Cumple (adaptado) | En Npgsql, `Connection Lifetime` (edad máxima de la conexión; por defecto `0` = sin límite) y `Connection Idle Lifetime` (tiempo ocioso en el pool; por defecto 300 s) son parámetros distintos. PostgreSQL trae `idle_session_timeout=0` (desactivado): no hay corte del servidor que comparar, por lo que la comparación literal de SQL Server no aplica. Se configura `ConnectionIdleLifetimeSeconds=240` para reciclar conexiones ociosas, con 60 s de margen si se activa un corte de 300 s. Log `IdleLifetime=240s`. |
| A5 | Validación al obtener conexión (o equivalente) | 🟡 Parcial | ✅ Cumple | `DatabaseConnectionValidator` ejecuta `SELECT 1` al arrancar y `/health` lo repite. Log: `Validación inicial de conexión PostgreSQL correcta (SELECT 1 -> 1)`. Npgsql descarta conexiones rotas al obtenerlas; no existe `connection-test-query` en Npgsql. |
| A6 | Conexiones cerradas con `using`/`await using` | ✅ Cumple | ✅ Cumple | `EmpleadoRepository`, `ProductoRepository`, `VentaRepository`, `VentaService` y `DatabaseHealthCheck` usan `await using` para conexión, comando, lector y transacción. |
| A7 | Conexión no almacenada en campos de clase | ✅ Cumple | ✅ Cumple | Los repositorios guardan solo `NpgsqlDataSource` (singleton del pool). La `NpgsqlConnection` se abre y se libera dentro de cada método. |
| A8 | Sin fugas de conexión | 🟡 Parcial | ✅ Cumple | 10 `GET /api/productos/stock-bajo`: **1 conexión idle, el mismo PID antes y después** (PID 491 en la captura; cambia al reiniciar la API). Evidencia `terminal/a8-conexiones.png`. |

### Bloque B — Arquitectura y dependencias

| # | Ítem | Antes | Después | Evidencia |
|---|---|---|---|---|
| B1 | .NET 8 LTS | ✅ Cumple | ✅ Cumple | `dotnet --version` → `8.0.428`; `<TargetFramework>net8.0</TargetFramework>`. |
| B2 | ASP.NET Core Web API | ✅ Cumple | ✅ Cumple | `<Project Sdk="Microsoft.NET.Sdk.Web">`. |
| B3 | Sin Entity Framework | ✅ Cumple | ✅ Cumple | Paquetes: `Npgsql`, `Polly`, `Swashbuckle.AspNetCore`, `Microsoft.Extensions.Diagnostics.HealthChecks`. No hay EF Core. |
| B4 | Driver oficial | 🟡 Parcial (adaptado) | ✅ Cumple (adaptado) | `Npgsql 8.0.6`, driver oficial de PostgreSQL. El ítem nombra `Microsoft.Data.SqlClient` porque la guía original era SQL Server; se documenta la adaptación. |
| B5 | Capas separadas | ✅ Cumple | ✅ Cumple | `Controllers/`, `Services/`, `Repositories/`, `DTOs/`, `Infrastructure/`. |
| B6 | DTOs, no entidades | ✅ Cumple | ✅ Cumple | `VentaRequest`, `VentaResponse`, `MovimientoResponse`, etc. son `record`; los repositorios mapean filas a DTOs. |
| B7 | Credenciales fuera del código y `.example` | ✅ Cumple | ✅ Cumple | `appsettings.json` solo tiene `CAMBIAR_USUARIO`/`CAMBIAR_CLAVE`; existe `appsettings.example.json`; `.gitignore` excluye `.env`, `application.yml`, `appsettings.Local.json`; la contraseña real se pasa por `ConnectionStrings__DefaultConnection`. |

### Bloque C — Endpoints y contratos

Todos los escenarios se ejecutaron contra la API real. La tabla muestra el código obtenido.

| # | Ítem | Antes | Después | Evidencia (código HTTP) |
|---|---|---|---|---|
| C1 | `POST /api/ventas` → 201 | ✅ Cumple | ✅ Cumple | `c1-venta-201` → **201** con `ventaId`, subtotal, IVA, total y estado `Completada`. |
| C2 | Falta campo obligatorio → 400 | ✅ Cumple | ✅ Cumple | `c2-sin-cantidad-400` → **400** `ProblemDetails` «Validación fallida». |
| C3 | `NumeroFactura` duplicado → 409 | ✅ Cumple | ✅ Cumple | `c3-duplicada-409` → **409**. |
| C4 | Stock insuficiente → 422 | ✅ Cumple | ✅ Cumple | `c4-stock-422` → **422**. |
| C5 | Anular → 200, 404 y 409 | ✅ Cumple | ✅ Cumple | `c5-anular-200` → **200**; `c5-anular-404` → **404**; `c5-anular-409` → **409**. |
| C6 | `GET /api/productos/stock-bajo` → 200 | ✅ Cumple | ✅ Cumple | **200** con lista vacía y luego **200** con el producto 1 bajo el mínimo tras vender 80 unidades. |
| C7 | `GET /api/empleados/{id}/ventas` → 200 y 404 | ✅ Cumple | ✅ Cumple | `c7-empleado-200` → **200**; `c7-empleado-404` → **404**. |
| C8 | `GET /api/productos/{id}/movimientos` → 200 | ✅ Cumple | ✅ Cumple | `c8-movimientos-200` → **200** con historial. |
| C9 | `Total` no va en el request | ✅ Cumple | ✅ Cumple | `VentaRequest` no tiene campo `Total`; solo `NumeroFactura`, `ClienteId`, `EmpleadoId`, `FormaPago`, `ProductoId`, `Cantidad`. |
| C10 | Swagger documenta los 5 endpoints | ✅ Cumple | ✅ Cumple | `/swagger/index.html` → **200**; `/swagger/v1/swagger.json` contiene exactamente 5 rutas. |

### Bloque D — Transacciones

| # | Ítem | Antes | Después | Evidencia |
|---|---|---|---|---|
| D1 | Transacción en operaciones que modifican | ✅ Cumple | ✅ Cumple | `VentaService.ExecuteInTransactionAsync` abre `BeginTransactionAsync(IsolationLevel.ReadCommitted)`. |
| D2 | Rollback ante excepción | ✅ Cumple | ✅ Cumple | Se creó un trigger temporal que hace fallar el último `INSERT` del SP. Resultado: **HTTP 500**, factura inexistente (`0` filas), contadores de ventas/detalle/movimientos y stock intactos. |
| D3 | Commit en éxito | ✅ Cumple | ✅ Cumple | Venta de prueba (id 18 en la captura) persistida con su detalle y movimiento `Salida`; al anular se agregó `Entrada` y el stock volvió de 35 a 38. |
| D4 | Sin autocommit en operaciones que modifican | ✅ Cumple | ✅ Cumple | No se usa `AutoCommit`; cada operación de escritura pasa por `BeginTransactionAsync`, `CommitAsync` o `RollbackAsync`. |

### Bloque E — Manejo de errores y códigos HTTP

| # | Ítem | Antes | Después | Evidencia |
|---|---|---|---|---|
| E1 | Manejador global | ✅ Cumple | ✅ Cumple | `GlobalExceptionMiddleware` registrado con `app.UseMiddleware<...>()`. |
| E2 | Excepciones custom mapeadas | ✅ Cumple | ✅ Cumple | `ApiExceptions` + `SqlErrorMapper`: 400, 404, 409, 422, 500 y deadlock. |
| E3 | 500 con mensaje controlado | ✅ Cumple | ✅ Cumple | Body del 500 provocado: `title`, `status`, `detail` genérico y `traceId`; **sin stacktrace**. |
| E4 | Deadlock reintentado una vez | ✅ Cumple | ✅ Cumple | `PollyPolicies.CreateDeadlockPolicy`: 1 reintento, espera 1 s, SQLSTATE `40P01`/`40001`; 4 pruebas xUnit. **Deadlock real reproducido** en la base aislada: PostgreSQL abortó la transacción de la API, Polly registró el reintento y la venta terminó en 201. Evidencia: `terminal/e4-deadlock-real.png` y `terminal/e4-polly.png`. |
| E5 | Errores logueados en ERROR | ✅ Cumple | ✅ Cumple | Logs `fail:`/`Error HTTP 500`, `SqlState: P0001` y contexto de la operación. |

### Bloque F — Seguridad y configuración

| # | Ítem | Antes | Después | Evidencia |
|---|---|---|---|---|
| F1 | Sin credenciales hardcodeadas | ✅ Cumple | ✅ Cumple | El historial de `appsettings.json` solo contiene `CAMBIAR_USUARIO`/`CAMBIAR_CLAVE`. No hay contraseñas reales en Git. |
| F2 | Contraseña desde variable de entorno o archivo excluido | ✅ Cumple | ✅ Cumple | `ConnectionStrings__DefaultConnection` reemplaza la cadena en ejecución; el README documenta el procedimiento y `.gitignore` excluye configuraciones locales. |
| F3 | Consultas parametrizadas | ✅ Cumple | ✅ Cumple | Todos los `WHERE` usan `NpgsqlParameter`/`Parameters.AddWithValue`; no se concatena entrada del usuario. |
| F4 | Sin `SELECT *` en consultas críticas | ✅ Cumple | ✅ Cumple | `grep -rn "SELECT \*" dotnet-api --include="*.cs"` no devuelve resultados. |

### Bloque G — Documentación y observabilidad

| # | Ítem | Antes | Después | Evidencia |
|---|---|---|---|---|
| G1 | Swagger funcionando | ✅ Cumple | ✅ Cumple | UI en `/swagger` y JSON OpenAPI con 5 rutas. |
| G2 | Logging INFO en operaciones exitosas | ✅ Cumple | ✅ Cumple | `Venta registrada id=13 ... subtotal=11.70 iva=1.76 total=13.46`; también `Venta anulada` y consultas. |
| G3 | Logging ERROR en fallos | ✅ Cumple | ✅ Cumple | `fail: ... GlobalExceptionMiddleware` + `Error HTTP 500` con contexto. |
| G4 | Health check 200 | ✅ Cumple | ✅ Cumple | `GET /health` → **200** con `status: Healthy` y check `postgresql`. |
| G5 | README completo | ✅ Cumple | ✅ Cumple | Arranque, credenciales, endpoints, pruebas, pool y resultados. |

### Resumen global

| Bloque | Ítems | Cumple antes | Parcial antes | No cumple antes | Cumple después |
|---|---:|---:|---:|---:|---:|
| A | 8 | 2 | 4 | 2 | 8 |
| B | 7 | 6 | 1 | 0 | 7 |
| C | 10 | 10 | 0 | 0 | 10 |
| D | 4 | 4 | 0 | 0 | 4 |
| E | 5 | 5 | 0 | 0 | 5 |
| F | 4 | 4 | 0 | 0 | 4 |
| G | 5 | 5 | 0 | 0 | 5 |
| **Total** | **43** | **36** | **5** | **2** | **43** |

---

## 4. Hallazgos y correcciones aplicadas

### H1 (Crítico) — El pool no tenía política explícita y la configuración se perdía al arrancar

**Problema.** El estado original solo declaraba `Maximum Pool Size=20` dentro de `ConnectionStrings:DefaultConnection`:

```json
"ConnectionStrings": {
  "DefaultConnection": "Host=localhost;Port=5432;Database=Comisariato;Username=CAMBIAR_USUARIO;Password=CAMBIAR_CLAVE;Include Error Detail=true;Maximum Pool Size=20"
}
```

No declaraba `Pooling`, `Timeout` ni `Connection Idle Lifetime`. Además, la forma de arranque documentada en el README usa `ConnectionStrings__DefaultConnection`, que **reemplaza por completo** la cadena de `appsettings.json`; al no incluir las claves del pool, la aplicación arrancaba con los valores por defecto de Npgsql (`Maximum Pool Size=100`, `Timeout=15 s`, `Connection Idle Lifetime=300 s`). Es decir, el valor de 20 que aparecía en el archivo no se aplicaba en la ejecución real.

**Impacto.** En producción, cada instancia podía abrir hasta 100 conexiones, competir por las 100 del servidor y dejar sin margen a la API Java o a pgAdmin; además, un fallo de red se manifestaba recién a los 15 s y las conexiones ociosas podían sobrevivir más allá del corte de un proxy. La configuración era frágil: dependía de que nadie olvidara repetir las claves del pool en la variable de entorno.

**Corrección (commit `e9a9f30`).**

- Nueva sección `NpgsqlPool` en `appsettings.json` y `appsettings.example.json`:
  ```json
  "NpgsqlPool": {
    "Pooling": true,
    "MinimumPoolSize": 0,
    "MaximumPoolSize": 20,
    "ConnectionTimeoutSeconds": 10,
    "ConnectionIdleLifetimeSeconds": 240
  }
  ```
- `Program.cs` combina esa sección con la cadena de credenciales mediante `NpgsqlConnectionStringBuilder`, de modo que el pool se aplica **aunque** la cadena venga por variable de entorno:
  ```csharp
  var pool = builder.Configuration.GetSection("NpgsqlPool");
  var dataSourceSettings = new NpgsqlConnectionStringBuilder(baseConnectionString)
  {
      Pooling = pool.GetValue("Pooling", true),
      MinPoolSize = pool.GetValue("MinimumPoolSize", 0),
      MaxPoolSize = pool.GetValue("MaximumPoolSize", 20),
      Timeout = pool.GetValue("ConnectionTimeoutSeconds", 10),
      ConnectionIdleLifetime = pool.GetValue("ConnectionIdleLifetimeSeconds", 240)
  };
  ```
- `DatabaseConnectionValidator` registra la configuración efectiva y ejecuta `SELECT 1` al arrancar (equivalente a la validación de conexión).
- El README documenta y justifica cada valor.

**Verificación.** Log de arranque con la variable de entorno **sin** claves de pool:

```text
Pool PostgreSQL: Pooling=True MinPool=0 MaxPool=20 ConnectionTimeout=10s IdleLifetime=240s ApplicationName=Comisariato.Api
Validación inicial de conexión PostgreSQL correcta (SELECT 1 -> 1).
```

### H2 (Medio) — Faltaba evidencia de ejecución para A8, D2, D3 y E4

**Problema.** El código usaba `await using` y transacciones, pero la entrega anterior no demostraba con la base real que no había fugas, que el rollback dejaba la base consistente ni que un deadlock real era reintentado por Polly.

**Corrección / verificación.** Se hicieron pruebas reproducibles:

- **A8:** 10 `GET` seguidos; `pg_stat_activity` mostró **la misma conexión idle (mismo PID; 491 en la captura)** antes y después. No creció el número de conexiones.
- **D2:** se instaló un trigger temporal que hace fallar el último `INSERT` del procedimiento; la API devolvió 500, la factura no quedó en `ventas`, y los contadores de detalle/movimientos y el stock no cambiaron. Luego se retiró el trigger.
- **D3:** venta de prueba (id 18 en la captura) persistida con detalle y movimiento `Salida`; anulación con movimiento `Entrada` y reposición de stock de 35 a 38.
- **E4:** se indujo un **deadlock real** con dos transacciones sobre PostgreSQL y un trigger temporal. PostgreSQL abortó la transacción de la API (SQLSTATE `40P01`), Polly registró `Deadlock detectado. Reintento 1 en 1000 ms.` y la venta terminó en **HTTP 201** (id 25 en la captura). Evidencia: `terminal/e4-deadlock-real.png`.

### H3 (Menor, no puntuado) — Observaciones de endurecimiento

- El servicio y el middleware registran el mismo error en nivel ERROR (doble línea de log). No afecta la funcionalidad, pero conviene dejar el log de negocio en `Warning` o centralizar el registro en el middleware.
- `Include Error Detail=true` está en la configuración versionada. El middleware oculta el detalle al cliente en los 500, pero en producción conviene desactivarlo para que el detalle no llegue a logs compartidos.
- `appsettings.json` y `appsettings.example.json` quedaron idénticos; se mantiene el `.example` por convención del taller.

### H4 (Documentación de la guía) — 39 vs. 43 ítems

La rúbrica habla de «39 ítems», pero las tablas suman 43. Se auditó el listado completo (43) para no omitir bloques.

### Diferencias «antes» → «después»

```text
 README.md                           | 14 ++++++++++++++
 dotnet-api/Program.cs               | 23 +++++++++++++++++++++--
 dotnet-api/appsettings.example.json |  9 ++++++++-
 dotnet-api/appsettings.json         | 11 +++++++++--
 dotnet-api/Infrastructure/DatabaseConnectionValidator.cs | nuevo
```

---

## 5. Conclusiones y reflexión

**1. ¿Cuál fue el hallazgo más crítico y por qué?**  
El más crítico no fue un error de sintaxis ni un endpoint que devolviera el código equivocado, sino una **falla silenciosa de configuración**: el `Maximum Pool Size=20` existía en `appsettings.json`, pero la instrucción de arranque con `ConnectionStrings__DefaultConnection` reemplazaba la cadena completa y el valor se perdía. La aplicación seguía funcionando y todas las pruebas HTTP pasaban, lo que hace este tipo de hallazgo especialmente peligroso: el sistema «se veía bien» mientras usaba 100 conexiones potenciales en lugar de 20, un timeout de 15 s en lugar de 10 s y un lifetime de 300 s en lugar de 240 s. En un entorno con la API Java, pgAdmin y varios usuarios, esa diferencia puede agotar `max_connections` y producir errores intermitentes difíciles de reproducir. Lo detectamos recién al cruzar la precedencia de configuración de ASP.NET Core con la cadena que realmente se usaba en ejecución.

**2. ¿Qué aprendimos al auditar nuestro propio código?**  
Aprendimos que «funciona» no es sinónimo de «cumple». La API ya tenía una arquitectura correcta, DTOs, transacciones, Polly y un middleware global; eso nos dio confianza y estuvo bien, pero la auditoría nos obligó a mirar lo que no se ve en una demo feliz: la política del pool, el timeout, el lifetime, la validación al arrancar y la diferencia entre la configuración declarada y la configuración efectiva. También entendimos que la evidencia importa tanto como el código: afirmar «no hay fugas» sin `pg_stat_activity`, o «hay rollback» sin provocar un fallo dentro de la transacción, no es una auditoría, es una suposición. El trigger temporal para forzar el rollback y la comparación de la misma conexión antes y después de 10 requests nos dieron una certeza que la lectura del código sola no podía dar.

**3. ¿Qué cambiaríamos en el proceso de desarrollo para evitar estos hallazgos?**  
Primero, separar la configuración de credenciales de la configuración operativa: la cadena de conexión no debería ser el único lugar donde vive el pool. Segundo, registrar al arrancar la configuración efectiva (sin contraseñas) y validar la base con un `SELECT 1`, para que un despliegue con valores por defecto se detecte en los primeros segundos y no en producción. Tercero, convertir las verificaciones no funcionales en pruebas repetibles: un script que haga 10 requests y compare `pg_stat_activity`, y una prueba de rollback con un fallo inducido, deberían formar parte del checklist de entrega. Cuarto, revisar la precedencia de configuración en el README y en el pipeline: si una variable de entorno reemplaza un archivo, hay que demostrar qué valores quedan activos. Finalmente, aceptar que la adaptación a PostgreSQL exige traducir los ítems pensados para SQL Server (`sys.dm_exec_connections`, el timeout de inactividad del servidor, `connection-test-query`, deadlock 1205) a sus equivalentes reales (`pg_stat_activity`, `idle_session_timeout` desactivado + `Connection Idle Lifetime`, `SELECT 1`, SQLSTATE `40P01`), y dejar esa traducción escrita para que la evaluación sea transparente. Con esas prácticas, la próxima auditoría debería encontrar menos sorpresas y más evidencia reproducible.

---

## Anexo A — Índice de capturas (ya generadas)

Las capturas están en `docs/evidencias/auditoria-dotnet/capturas/` (carpeta ignorada por Git). Se generaron contra la API corregida en `http://127.0.0.1:5080` usando Yaak y una terminal, con PostgreSQL aislado en el puerto 5433. La colección reproducible está en `docs/auditoria/yaak-auditoria-dotnet.json`.

| Ítems | Archivo | Qué muestra |
|---|---|---|
| A1-A5 | `terminal/a1-a5-pool.png` | `NpgsqlPool` (`Pooling`, `MaximumPoolSize`, `ConnectionTimeoutSeconds`, `ConnectionIdleLifetimeSeconds`) y log de arranque con los valores efectivos + `SELECT 1` |
| A6-A7 | `terminal/a6-a7-conexiones.png` | `await using` en lectura/escritura y campo `NpgsqlDataSource` (no una conexión) |
| A8 | `terminal/a8-conexiones.png` | Calentamiento, 1 conexión idle (PID 491), 10 requests y la misma conexión/PID después |
| B1-B4 | `terminal/b1-b4-arquitectura.png` | `dotnet --version` 8.0.428, `Sdk.Web`, `net8.0`, Npgsql, Polly, Swashbuckle y ausencia de EF |
| B5 | `terminal/b5-capas.png` | Árbol `Controllers/Services/Repositories/DTOs/Infrastructure` |
| B6, C9 | `terminal/b6-c9-dtos.png` | `VentaRequest` y `VentaResponse`; el request no tiene campo `Total` |
| B7, F1, F2 | `terminal/b7-f1-f2-credenciales.png` | `.gitignore`, `appsettings.example.json`, placeholders y ausencia de contraseñas reales en el historial |
| C1 | `yaak/c1-venta-201.png` | `POST /api/ventas` → 201 con body de la venta |
| C2 | `yaak/c2-venta-400.png` | Request sin `cantidad` → 400 con `ProblemDetails` |
| C3 | `yaak/c3-factura-409.png` | Factura duplicada → 409 |
| C4 | `yaak/c4-stock-422.png` | Stock insuficiente → 422 |
| C5 | `yaak/c5-anular-200.png`, `yaak/c5-anular-404.png`, `yaak/c5-anular-409.png` | Anulación 200, inexistente 404 y ya anulada 409 |
| C6 | `yaak/c6-stock-bajo-200.png`, `yaak/c6c-stock-bajo-datos-200.png` | `GET /api/productos/stock-bajo` → 200 (lista vacía y con producto bajo el mínimo) |
| C6 (setup) | `yaak/c6b-venta-80-201.png` | Venta de 80 unidades que deja el producto bajo el mínimo |
| C7 | `yaak/c7-empleado-200.png`, `yaak/c7-empleado-404.png` | Ventas de empleado 200 y empleado inexistente 404 |
| C8 | `yaak/c8-movimientos-200.png` | `GET /api/productos/1/movimientos` → 200 con historial |
| C10, G1 | `terminal/c10-swagger-paths.png`, `browser/g1-swagger-ui.png`, `yaak/c10-swagger-json-200.png` | Las 5 rutas en el JSON y la UI de Swagger |
| D1, D4 | `terminal/d1-d4-transaccion.png` | `BeginTransactionAsync`, `CommitAsync`, `RollbackAsync` y ausencia de autocommit |
| D2, E3 | `terminal/d2-e3-rollback.png` | Trigger que fuerza el fallo, 500 controlado, factura ausente y stock/contadores intactos |
| D3 | `terminal/d3-commit.png` | Venta persistida con detalle y movimiento `Salida`; anulación con `Entrada` y reposición |
| E1, E2 | `terminal/e1-e2-errores.png` | Middleware global y mapeo de excepciones a 400/404/409/422/500 |
| E4 | `terminal/e4-polly.png`, `terminal/e4-deadlock-real.png` | Política Polly con 1 reintento y 1 s; salida xUnit 5/5; deadlock real 40P01 con reintento y 201 |
| E5, G3 | `terminal/e5-g3-logging-error.png` | Log ERROR del 500 con stack, SQLSTATE `P0001` y contexto |
| F3, F4 | `terminal/f3-f4-consultas.png` | Consultas con `NpgsqlParameter`/`Parameters.Add` y ausencia de `SELECT *` |
| G2 | `terminal/g2-logging-info.png` | Logs INFO de venta registrada y anulada |
| G4 | `yaak/g4-health-200.png` | `GET /health` → 200 `Healthy` con check de PostgreSQL |
| G5 | `terminal/g5-readme.png` | Secciones del README: arranque, credenciales, endpoints y pool |

> Los nombres de archivo son los reales; no hay que renombrarlos. Las capturas de Yaak muestran además la lista completa de peticiones con los códigos 200/201/400/404/409/422.

## Anexo B — Reproducción rápida

```bash
# 1. Base aislada (puerto 5433)
podman run -d --name comisariato-audit-db \
  -e POSTGRES_USER=postgres -e POSTGRES_PASSWORD=auditpass \
  -e POSTGRES_DB=comisariato -p 5433:5432 docker.io/library/postgres:18
podman cp database/Comisariato_demo.sql comisariato-audit-db:/tmp/demo.sql
podman exec comisariato-audit-db psql -U postgres -d comisariato -f /tmp/demo.sql

# 2. API
podman run --rm --network host \
  -e ASPNETCORE_URLS=http://127.0.0.1:5080 \
  -e ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=5433;Database=comisariato;Username=postgres;Password=auditpass" \
  -v "$PWD":/src:Z -w /src mcr.microsoft.com/dotnet/sdk:8.0 \
  bash -c 'cd /src && dotnet run --project dotnet-api --no-launch-profile'

# 3. Escenarios HTTP (en otra terminal)
BASE=http://127.0.0.1:5080 \
  scripts/auditoria/pruebas_http.sh /tmp/salida

# 4. Pruebas automatizadas
podman run --rm -v "$PWD":/src:Z -w /src mcr.microsoft.com/dotnet/sdk:8.0 \
  bash -c 'cd /src && dotnet test dotnet-api-tests/Comisariato.Api.Tests.csproj'
```

---

## Anexo C — Conclusión operativa

La API .NET queda con el bloque A corregido y con evidencia reproducible de los siete bloques. El cambio es acotado (pool + validación + documentación), no altera contratos ni endpoints y conserva las 5 pruebas xUnit en verde. Las **34 capturas** están en `docs/evidencias/auditoria-dotnet/capturas/` y la colección reproducible en `docs/auditoria/yaak-auditoria-dotnet.json`; no se versionan, se adjuntan con el informe.
