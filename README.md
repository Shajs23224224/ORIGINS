# ORIGINS 0.12.3-dev · Candidata de cierre

**Cada cuenta registrada tiene su propia ficha.** El primer inicio de sesión crea un perfil de nivel 1, con raza «Sin elegir», sin XP, sangre, Determinación, puntos ni habilidades. Las siguientes conexiones recuperan el perfil por la cuenta de TShock. Se contabilizan visitas, tiempo conectado y tiempo con vida. La elección y progresión racial están disponibles; las instalaciones nuevas usan `active`.

## Modo de juego desde 0.12.2

La DLL crea la configuración en la ruta de datos de TShock, que registra en consola al iniciar. Respeta archivos existentes. Consulta `/origins`. Si aparece observe, una cuenta del grupo owner puede ejecutar `/originsowner modo active` desde el juego, sin editar archivos. Para volver usa `/originsowner modo observe`. El cambio es global, valida y aplica la configuración en disco y persiste al reiniciar. El JSON debe ser válido y la carpeta escribible.

Active habilita también el reloj de sangre, efectos raciales, transformaciones y el calendario lunar. No cambia SSC, permisos ni PvP. Para el drenaje verifica SSC activo, permiso `origins.skill`, PvP desactivado, vida parcial, sangre y golpes válidos. `/recurso` muestra el estado personal del drenaje. Las estadísticas del diagnóstico son globales.

## Instalación y actualización

1. Confirma la versión de TShock. La prueba se hizo en Linux x64 con TShock 6.2.1 para Terraria 1.4.5.8, TerrariaAPI 2.1, OTAPI 3.3.14 y .NET 9.
2. Detén el servidor. Si ya usas Origins, guarda una copia de la DLL anterior y de la carpeta de datos. Reemplaza únicamente la DLL de Origins en `ServerPlugins`. Usa la del ZIP o la descarga individual, nunca ambas. Conserva `TShockAPI.dll` y los demás complementos.
3. Inicia TShock. El registro debe mostrar `[Origins] Perfiles activos | SQLite v8`. En consola ejecuta `origins diagnostico`. Si quieres que cada personaje empiece de cero, comprueba que indique `SSC activo`. Origins respeta la configuración de TShock, incluidos los permisos de excepción de SSC.
4. Entra al mundo, inicia sesión en TShock y escribe `/perfil`. Si ya había un comando con ese nombre, usa `/origins perfil`. Si acabas de entrar y ves «Perfil en carga», repite la consulta tras unos instantes.
5. Sal y vuelve a entrar con la misma cuenta. Las visitas deben aumentar en una unidad y el tiempo total debe conservarse. Un reinicio ordenado también guarda las sesiones abiertas.

El plugin se instala exclusivamente en el servidor. No distribuyas el código, las bases ni las pruebas en la carpeta de complementos. La compatibilidad se comprobó en el laboratorio, sin acceso al servidor del jugador o a su teléfono.

## Comandos

| Chat del jugador | Acceso | Para qué sirve |
|---|---|---|
| `/origins` o `/origins estado` | Público | Versión, estado y modo de efectos |
| `/perfil` o `/origins perfil` | Cuenta autenticada | Consulta privada de la ficha propia |
| `/origins diagnostico` | origins.admin | Sesiones, perfiles cargados, guardados, cola, errores y SSC |
| `/origins guardar` | origins.admin | Solicita un guardado de las sesiones actuales |
| `/origins recargar` | origins.admin | Aplica el JSON si es válido |
| `/origins prueba` | origins.admin | Simula una absorción de vida sin modificar personajes |

La consola usa los mismos comandos sin la barra, excepto el perfil personal que solo tiene sentido en el juego. El plugin no otorga permisos. `guardar` confirma una solicitud, no la finalización. Comprueba que sube el contador de guardados y que los fallos de datos siguen en cero. El número de pulsos puede quedarse quieto si el mundo está vacío.

## Dónde se guarda el progreso

- `tshock/Origins/perfiles.sqlite` contiene las fichas persistentes del esquema v8. Si configuraste `-configpath`, busca la carpeta Origins dentro de esa ruta.
- `tshock/Origins/observacion.sqlite` se deja intacta para que las pruebas de la fase 2 permanezcan aisladas. Esa versión no guardaba progreso real.
- `tshock/Origins/vampiro.json` conserva los parámetros previos de la simulación. El modo `observe` se refiere a la curación personalizada; selección, progresión y habilidades nativas tienen su propia lógica y permisos.
- No se almacenan contraseñas, IP, UUID del dispositivo, inventarios ni nombres de personajes en la base de Origins. Se emplean el ID de cuenta y el dato de registro que proporciona TShock. Usa una base por instancia y conserva su correspondencia con la base de usuarios. Si el registro difiere, el perfil se aísla. Un registro ausente en cuentas antiguas reduce la capacidad de detectar IDs reutilizados.

## Guardado y recuperación

El inicio de sesión, el guardado periódico de 30 segundos y la salida pasan por un único escritor en segundo plano. Los pulsos dependen de la actualización del mundo. Las operaciones de progreso usan una revisión y una clave única. Un fallo revierte los datos de la operación completa. Un cambio solo de tiempo conectado no consume revisiones; el consumo de sangre sí registra una mutación.

Un cierre abrupto puede perder el tiempo desde el último guardado confirmado. Si una base permanece bloqueada o el disco está lleno, el último guardado puede fallar. Con la cuenta conectada, resuelve el bloqueo y solicita `origins guardar`. Verifica la consola y el diagnóstico antes de cerrar. El contador de errores es acumulativo desde el arranque. SQL de un servidor distinto, tablas incompletas y versiones incompatibles suspenden la apertura. Nunca borres la base como primer método de recuperación.

Para respaldar, detén el servidor de manera ordenada y conserva la carpeta de datos de Origins junto con la base de usuarios correspondiente y la versión de la DLL. Para restaurar, detén el servidor, conserva la copia actual y repón los archivos compatibles. No renombres la base de observación para usarla como perfil. El esquema se crea automáticamente, sin ejecutar SQL manualmente.

## Desarrollo y pruebas

Los componentes principales son `src/Core/PlayerProfiles.cs` para coordinar sesiones y escrituras, `src/Data/ProfileStore.cs` para transacciones, `src/Integration/OriginsPlugin.cs` para TShock y `db/001.sql` a `db/008.sql` para las migraciones. La siguiente fase puede enviar cambios inmutables mediante `ApplyAsync` usando la sesión y revisión actuales. El resultado se debe comprobar antes de anunciar éxito y solo debe responderse al dueño de esa generación de sesión.

Para compilar, extrae [TShock 6.2.1](https://github.com/Pryaxis/TShock/releases/tag/v6.2.1) fuera del proyecto. En Linux extrae también el TAR. Usa el SDK .NET 9 y define `TSHOCK_DIR` con el directorio que contiene `bin` y `ServerPlugins`. Ejecuta desde la raíz del código.

```bash
export TSHOCK_DIR="/ruta/a/TShock"
dotnet restore Origins.sln --locked-mode -m:1
dotnet build Origins.sln -c Release --no-restore -m:1 -p:UseSharedCompilation=false
dotnet tests/Unit/bin/Release/net9.0/Origins.Tests.dll
python3 tests/Integration/smoke.py
```

La salida queda en `src/bin/Release/net9.0/Origins.dll`. Las pruebas de integración requieren Linux x64 y Python 3.10 o superior. Preparan un TShock temporal en 127.0.0.1, crean cuentas efímeras y generan un mundo pequeño. Si pasas un .wld compatible como primer argumento se ensaya con una copia. El guion usa el protocolo 326 y los mensajes en inglés de la distribución de referencia. Los archivos `tests/check.py` y `tests/audit.py` son verificaciones históricas de los esquemas 1 y 2. Los registros de esta entrega se encuentran en `docs/evidencia`.

[Informe histórico de fase 3](docs/Informe-Origins-0.3.0.html)

## ORIGINS 0.6.0-dev
Desarrollo de fases 4–6: consulta [alcance, razas, comandos y límites](docs/FASES-4-5-6.md).
La rama de desarrollo requiere comprobación en GitHub Actions antes de instalar
un binario; no uses archivos históricos como sustitutos de una compilación nueva.

## Ampliación 0.6.1-dev (fase 6)
Consulta [contrato de curación y sincronización](docs/FASE-6-SINCRONIZACION.md).
El modo experimental `active` se habilita explícitamente con el JSON y
`origins recargar`. Desde 0.12.2, el modo inicial es `active`.

## ORIGINS 0.7.0-dev (fase 7)

[Vampirismo y reloj persistente de sangre](docs/FASE-7-VAMPIRISMO.md).
SQLite v4 migra automáticamente perfiles existentes. Respalda los datos
antes de actualizar. /recurso para las diez razas y /frenesi para el vampiro.

## ORIGINS 0.8.0-dev (fase 8)

[Catálogo de habilidades, rangos y formas](docs/FASE-8-HABILIDADES.md).
/habilidades o /habilidad lista, /habilidad info <id>,
/habilidad aprender <id>, /habilidad mejorar <id> y /habilidad usar <id>.
SQLite v4 se conserva; las transformaciones requieren modo active.

## ORIGINS 0.9.0-dev (fase 9)

[Experiencia, rangos, evoluciones y misiones](docs/FASE-9-EXPERIENCIA-EVOLUCIONES.md).
SQLite v5 conserva la ficha y añade contadores de progreso verificado.
Respalda la carpeta de datos antes de sustituir la DLL. /xp, /evolucion, /misiones.

## ORIGINS 0.12.0-dev (fase 12, candidata)

La fase final del plan inicial corresponde a optimización y ensayos multijugador. Consulta [alcance, auditoría y criterio de cierre](docs/FASE-12-MULTIJUGADOR.md). `origins diagnostico` incluye tiempo de actualización propio, pico, muestras por encima de 16,7 ms y colas. SQLite v8 permanece intacto. La Herencia Lunar utiliza los [límites y protección nativa documentados](docs/AUDITORIA-HERENCIA-LUNAR.md). No confundir una ejecución exitosa de CI con la validación gráfica PC/Android ni con una implementación exacta de todas las estadísticas personalizadas.

## ORIGINS 0.12.1-dev
Atributos y rutas vampíricas: consulta [cierre funcional, comandos y límites](docs/CIERRE-FASE-12.md). No es 1.0 estable. SQLite v8 conserva los perfiles; los nuevos cambios emplean claves reservadas de la tabla attribute. Respaldar antes de actualizar.

### Operaciones del grupo `owner` y la consola de TShock

Desde 0.12.3, la consola del servidor utiliza los mismos comandos sin barra. `originsowner modo active` y `originsowner modo observe` funcionan incluso sin jugadores. El registro distingue `console` del ID de una cuenta. Restringe el acceso al panel del alojamiento y a complementos que ejecuten órdenes como servidor.

- `/originsowner perfil <cuenta>`: consulta un perfil conectado.
- `/originsowner xp <cuenta> <1..1000000>`: XP exacta y progresión de nivel, sin acreditar bajas ni misiones.
- `/originsowner puntos <cuenta> <1..1000000>`: concede puntos libres.
- `/originsowner recurso <cuenta> <0..100>`: establece el recurso de su raza.
- `/originsowner noches <cuenta> <1..1000000>`: concede noches a un vampiro sin acreditar lunas de sangre ni HP absorbidos.
- `/origins owner ...` es una ruta equivalente.

Se acepta la consola de TShock o una cuenta real autenticada con grupo efectivo y persistente exactamente `owner`. No se crea el grupo, no se conceden permisos, se rechazan `admin`, `superadmin`, comodines, herencia o grupo temporal por sí solo. El servidor debe configurar `owner` y restringir los permisos nativos de gestión de grupos a personas de confianza: ORIGINS no puede impedir que quien controla TShock/SQLite modifique la configuración externa. Los comandos administrativos ordinarios previamente existentes conservan `origins.admin`. Las mutaciones requieren modo active, perfil en línea, revisión válida y confirmación SQLite; se registran actor/objetivo/acción. No hay comandos de elevación, eliminación ni cambios de raza.


### Antigüedad lunar (0.12.8-dev)
La herencia acredita una noche en cada transición real de día a noche si la cuenta del vampiro está conectada con perfil cargado y modo active. Morir o desconectarse después del anochecer no elimina la noche ya acreditada. No se acredita dos veces durante la misma noche ni al entrar con una noche ya iniciada. Las lunas de sangre para Primordial conservan el requisito de permanecer conectado y vivo hasta el amanecer. /recurso muestra los contadores. Las mutaciones del calendario se confirman en SQLite con identificadores idempotentes antes de retirarse de la cola.

### Resistencia porcentual (0.12.9-dev)
- Se reemplaza la defensa plana del atributo por 0,25 puntos porcentuales de reducción por punto efectivo (1,75% con 7; 25% base con 100). La afinidad genética de No muerto y la defensa de otras fuentes raciales siguen intactas.
- Al alcanzar 10% de reducción por atributo se refresca Endurance nativo de corta duración en sesiones PvE elegibles. El efecto nativo es compartido con la poción; no se equipan objetos, no se añade Ironskin ni se acorta una poción existente.
- El residual sobre un golpe confirmado es (reducción objetivo - 10%)/90% cuando Endurance está presente o acaba de ser enviado. Sin Endurance se compensa el porcentaje completo. Ejemplo sin otros modificadores: 100 daño, 90 tras Endurance, 15 HP compensados, 75 daño neto para 100 puntos base.
- El cliente vanilla calcula el golpe; el residual no evita daño letal, ni se garantiza exactitud combinada con otros efectos nativos o paquetes tardíos. Si el buff no se aplica después de enviarlo, la estimación conservadora puede dar menos protección; el efecto nativo puede durar brevemente tras cambiar PvP o modo. La compensación no aplica al PvP, no acredita absorción y respeta un único envío confirmado por vida.

### Pasiva infernal del demonio (0.12.10-dev)
El demonio recibe Piel de obsidiana nativa desde nivel 1, con inmunidad del cliente vanilla a lava, bloques calientes (meteorito, piedra infernal y ladrillos infernales) y En llamas normal. No necesita furia, puntos, equipo, pociones ni activar una habilidad. Se renueva en modo active para perfiles demonio autenticados, vivos y SSC habilitado, también fuera del combate o con recurso cero. No usa compensación de HP ni modifica inventario; se preserva una poción de mayor duración. El efecto temporal puede persistir hasta seis segundos al desactivar el plugin y se reactiva tras cargar el perfil al volver a entrar. No cubre fuego maldito ni otras fuentes distintas de daño. CI valida el paquete nativo y las renovaciones, no la física del cliente gráfico Android.

### 0.12.11-dev: daño real y Dominio infernal
Fuerza conserva sus valores y añade sincronización del HP del enemigo y texto de combate confirmado. El demonio recibe +25% de daño PvE exclusivamente en el Inframundo, multiplicativo con Fuerza. Consulta `/atributos dano`. Reemplaza la DLL con el servidor detenido y conserva SQLite v8. Ver [contrato y límites](docs/CIERRE-FASE-12.md).

### 0.12.12-dev: contacto con lava
El demonio detecta colisión real con lava en el servidor, refuerza la inmunidad nativa inmediatamente al entrar y verifica el contacto durante cada actualización. Mantiene la protección preventiva y Dominio infernal. Consulta /perfil. No requiere migraciones de datos.

### 0.12.13-dev: Protección necrótica
- No muerto: Protección sagrada nativa (BuffID.ShadowDodge, 59) al 10% de HP o menos, 30 segundos de ventana, renovación como máximo cada 15 segundos mientras cumpla el umbral. Si el esquive consume el buff, se restaura con el tiempo restante (pulso de 200 ms), sin reiniciar la duración ni quitar equipo. Si recupera HP, la ventana corre hasta su vencimiento sin renovarse. No consume esencia ni requiere habilidad activa, armadura o genética; conserva las pasivas, activas y evolución previas. Solo SSC, modo active y PvE; al morir, desconectar o pasar a observe deja de restaurar. El enfriamiento se mantiene por cuenta en memoria; los buffs nativos ya enviados expiran normalmente.
- Consulta /perfil, /habilidades o /habilidad info proteccion_necrotica. Diagnóstico administrativo: activaciones y restauraciones.

### 0.12.14-dev: umbral de Protección necrótica
- La pasiva del No muerto se activa y renueva con vida igual o inferior al 50% (antes 10%). Se mantienen la ventana de 30 segundos, recarga de 15 segundos, restauración del buff y todas las demás reglas.

### 0.12.15-dev: respaldo de esquive sin armadura
- La ventana de Protección necrótica del No muerto conserva el umbral <=50%, duración 30 s y recarga 15 s. El buff 59 se intenta una vez por activación; no se insiste continuamente si el cliente lo rechaza por equipamiento. El respaldo verifica golpe PvE (117), fuente hostil próxima, HP anterior aceptado e informe posterior no letal; devuelve el daño real con un único paquete 66 y notifica Shadow Dodge (62/2). Se confirma mediante HP posterior; texto privado ORIGINS: ESQUIVE y contador solo al confirmar. No duplica la compensación de resistencia ni el drenaje, ni exige esencia o permiso de habilidad. No manipula equipo, no evita muerte ya calculada por cliente ni promete icono nativo. No cubre PvP, ambiente, pérdidas ambiguas ni golpes solapados sin evidencia fiable. Si un envío es incierto no se reintenta.

### 0.12.16-dev: protección preventiva y tres alternativas nativas
- Se retira la restitución especial de HP de 0.12.15. La ventana del No muerto sigue siendo 50%/30s/15s. Intenta Protección sagrada (buff 59); si falta en la lista sincronizada, invoca Shadow Dodge y envía 62/2 preventivamente. Si se recibe otro daño PvE válido o el método nativo no genera cuadros inmunes del servidor, pasa a Ninja Dodge (62/1) y posteriormente a Cerebro de la Confusión (62/3). Una sola alternativa activa, pulsos de 800 ms, nunca modifica inventario ni HP; modo observe detiene refuerzos. La resistencia y regeneración previas siguen intactas. /perfil muestra método, no afirma inmunidad en cliente. Los eventos y cuadros del servidor se prueban con TShock 6.2.1; el cliente Android decide su daño local y necesita prueba gráfica independiente. No se promete prevención de daño letal.
