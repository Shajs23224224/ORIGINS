# ORIGINS 0.12.1-dev — cierre funcional de fase 12

## Diseño recuperado y balance propuesto
Diez atributos originales: Fuerza, Vitalidad, Resistencia, Agilidad, Inteligencia, Espíritu, Destreza, Dominio, Suerte, Adaptabilidad. Un punto libre por nivel; Humano recibe uno adicional por cada múltiplo de diez niveles alcanzado desde esta actualización (sin retroactividad). Los puntos se comparten con entrenamiento de habilidades. Se permite asignar 1–100 por transacción, máximo 100 por atributo. No hay reasignación en esta candidata. Los números de balance detallados no se recuperaron del diseño; los siguientes son propuestas explícitas, no valores originales:

| Atributo | Por punto efectivo |
| --- | --- |
| Fuerza | +0,5% daño PvE confirmado por motor |
| Vitalidad | +0,05 HP por pulso base de 5 s, +0,5% curación racial y +4% frecuencia de regeneración por punto efectivo; respeta recursos y condición solar |
| Resistencia | +0,25 pp de reducción por punto efectivo (25% base a 100); Endurance al 10% y compensación residual. Sin defensa plana por atributo. |
| Agilidad | +0,5% movilidad teórica; Swiftness al alcanzar 25%, no velocidad arbitraria |
| Inteligencia | +1% duración de habilidades |
| Espíritu | +0,05 pp absorción sobre golpe PvE confirmado, con recurso positivo, máximo total 100% |
| Destreza | +0,5% daño adicional en crítico confirmado por motor |
| Dominio | -0,25% enfriamiento base, nunca menor a duración |
| Suerte | +0,5% XP base de baja; fracciones persistentes |
| Adaptabilidad | +0,5% recurso base por baja; fracciones persistentes, sin sobrecargar el máximo |

Afinidades propuestas: Humano Adaptabilidad, Vampiro Espíritu, Demonio Fuerza, Ángel Vitalidad, Elfo Agilidad, No muerto Resistencia, Licántropo Destreza, Dracónido Inteligencia, Enano Dominio, Slime Suerte. La afinidad añade 20% de los puntos invertidos escalado por calidad genética existente (0,9–1,25×). En cero inversión no se altera el balance anterior. Las bonificaciones de daño racial nuevas no se aplican al PvP. La regeneración, drenaje y recuperación comparten los límites anteriores. En modo observe no se aplican nuevas pasivas de combate o protección; la progresión persistente continúa.

## Vampiro
La especialización es elección única permanente, independiente de genética, jerarquía y Primordial. No se añade requisito de nivel no recuperado.
- Berserker: multiplicador de daño 1 + 0,25 × fracción de vida perdida.
- Noble: +10% daño y curación, +8 defensa y +10 pp resistencia teórica.
- Sanguíneo: +2 pp absorción antes del multiplicador de evento, +20% regeneración.
- Primordial: desbloqueo manual permanente al alcanzar los requisitos recuperados, 100000 HP de drenaje confirmado y 30 lunas de sangre completas. Añade un multiplicador ×1,10 al daño y curación, +1 pp absorción, +8 defensa y +10 pp resistencia teórica. No reemplaza la jerarquía ni la especialización. No se conceden hitos por paquetes sin confirmación ni por cambiar el valor de vida directamente.

## Compatibilidad y límites
La defensa y resistencia lunar, de atributo y de ruta se combinan en el modelo de protección (tope 95% resistencia teórica). Desde 0.12.7 se compensa parte de la pérdida de HP no letal verificada tras un golpe PvE de un NPC o proyectil hostil cercano, usando el factor de defensa por dificultad y conservando fracciones entre golpes. Desde 0.12.9, Resistencia desbloquea Endurance nativo (10%) a partir de 40 puntos efectivos; su parte nativa se descuenta de la compensación para no duplicarla. No se concede Ironskin ni se altera equipo. El buff Endurance usa la misma ranura y efecto que la poción (no acumulan entre sí); si ya existe se conserva su duración. El buff corto puede persistir brevemente al cambiar de modo o PvP y el resto requiere pérdida no letal confirmada. La movilidad sigue usando Swiftness. Una sola solicitud de HP pendiente, sin reintentos, sin crédito de absorción o regeneración y sin exceder el daño sufrido menos 1 HP. No protege de golpes letales, daño sin evidencia suficiente, PvP ni peligros ambientales. El escudo vanilla no puede reflejar defensa arbitraria del servidor; /atributos muestra defensa racial y HP compensados. No se anuncia 1.0 hasta validar clientes gráficos y carga real.

## Comandos
- /atributos lista; /atributos asignar <atributo> <cantidad>
- /especializacion lista; /especializacion confirmar berserker|noble|sanguineo
- /especializacion primordial confirmar (también /evolucion primordial confirmar)
- Si alias ocupado: /origins atributos ... y /origins especializacion ...
- Los cambios exigen cuenta autenticada, vida, SSC, permiso origins.skill, PvP desactivado y perfil operativo. La confirmación al jugador llega del escritor transaccional; una revisión obsoleta no puede duplicar gasto.
- Se reutiliza SQLite v8 con claves or_stat_*, or_vamp_spec, or_vamp_prim, or_xp_frac y or_res_frac; no se modifica el esquema ni se reinician perfiles. Los valores fraccionarios son millonésimas persistentes. Una copia de seguridad de datos y DLL anterior sigue siendo obligatoria antes de instalar.

## Verificación
La base #83 pasó 126/126 pruebas y cuatro clientes TShock. La candidata agrega matriz de diez atributos × diez razas × siete genéticas, gasto y duplicado SQLite, precisión de recompensas, especializaciones, Primordial, efectos y comandos reales con semilla sintética de hitos en el servidor detenido. La CI correspondiente debe aprobar antes de instalar el binario. Validación real PC/Android, prueba de carga a escala objetivo y valores arbitrarios de daño entrante siguen sujetos a aceptación; no se declara estable.

## Demonio: pasiva de inmunidad infernal
Desde 0.12.10, Piel de obsidiana nativa (360 ticks, comprobación cada 500 ms) para demonios auténticos, vivos y con SSC activo. No depende de furia, nivel, genética, PvP ni permisos de habilidades. No se renueva en observe o si TShock deshabilita el personaje; un buff previo puede persistir hasta su expiración. No se altera el equipamiento ni los anticheat. La física nativa cubre lava, bloques calientes y En llamas normal; no otras fuentes de daño.

## 0.12.11-dev — Fuerza y Dominio infernal
El cálculo de Fuerza preserva +0,5% por punto efectivo y afinidad genética. Dominio infernal es una pasiva innata del demonio: ×1,25 daño PvE solo si el centro del personaje está dentro del Inframundo según la altura del mundo en el servidor. Se evalúa por golpe y se multiplica por Fuerza; no depende de recurso o Furia. No actúa en observe, PvP o personajes deshabilitados y requiere SSC y origins.skill. La protección térmica de 0.12.10 no cambia. El motor aplica una sola vez el golpe escalado; se registra el HP realmente perdido y se sincroniza el NPC al siguiente tick, con la identidad de aparición verificada. El atacante recibe texto nativo privado «ORIGINS: N» del daño efectivo; Terraria conserva sus números locales y el tooltip del arma. /atributos dano muestra el estado y último golpe de esta vida. No se alteran inventario, esquema SQLite, permisos, anticheat o recompensas.

## 0.12.12-dev — Contacto infernal
Se conserva la Piel de obsidiana preventiva y la inmunidad a bloques calientes de 0.12.10. Para demonios elegibles, se verifica cada actualización la colisión nativa LavaCollision del hitbox en el mundo real del servidor. Al entrar a una piscina de lava, se refuerza inmediatamente el buff nativo y se mantiene lavaImmune mientras exista contacto; al salir se rearma la detección (sin anular inmunidad de pociones/equipo). Se conservan las duraciones mayores de pociones. No depende de la Ira, Furia ni ubicación del bioma, y no reembolsa HP ni cancela daño de enemigos. /perfil muestra contacto y entradas de esta vida; /origins diagnostico muestra contactos y refuerzos globales. Verificación de servidor y protocolo, pendiente prueba gráfica Android.

## 0.12.13-dev — Protección necrótica
Se auditan Vigor necrótico (pulso de 6 s y bajas nocturnas), Cuerpo necrótico (Endurance), Forma lich (Ironskin y Regeneration), afinidad de resistencia, requisitos, progresión y enfriamientos. La protección nueva es una pasiva innata independiente: ventana de 30 s a HP <= 10%, renovación cada 15 s únicamente al mismo umbral; restauración del buff 59 consumido con el plazo restante, sin renovar el reloj. No exige esencia, permiso de habilidad ni noche. Respeta SSC, modo active, perfil verificado y PvE. Enfriamiento por cuenta durante la vida del proceso; no se migra SQLite. Pruebas de frontera, recuperación, expiración, recarga y entrega nativa por protocolo.

## 0.12.14-dev — Umbral de No muerto al 50%
Solo se modifica el umbral inclusivo de Protección necrótica; mantiene 30 s de ventana y 15 s de recarga. Validación de 50/100 vs 51/100, máximos pares e impares y protocolo nativo. No se cambia la resistencia porcentual de los atributos.

## 0.12.15-dev — Esquive necrótico sin armadura
El buff 59 no se conserva en el cliente sin su conjunto según prueba manual del usuario. Se mantiene como intento único por activación. Respaldo independiente: evidencia 117 PvE, HP real del servidor antes del daño, informe 16 compatible no letal, restauración exacta vía 66 con reserva exclusiva HealthSync.Dodge, notificación 62/2, confirmación posterior y texto. No acumula restauración de resistencia para el mismo golpe ni consume presupuesto de curación. No resucita ni garantiza anular daño letal local; el paquete 62 no es prueba de inmunidad en Android. Se preserva SSC, control de modo, sesión/vida y 50%/30s/15s. Pruebas de pérdida real, duplicación, bloqueo compartido, expiración y daño letal.

## 0.12.16-dev — Protección necrótica preventiva (sin restitución)
Se reemplaza 0.12.15 por intento buff 59/Shadow/Ninja/Cerebro, sin invocar HealthSync.Dodge ni alterar HP. Prueba de métodos nativos y flags de paquete mediante inspección IL del servidor exacto y ejecución real; la recepción de eventos por cliente de protocolo no demuestra aplicación de i-frames en Android. Cambio de método por evidencia de evento de daño o falta de cuadros de servidor, con una sola alternativa por pulso. Mantiene ventana de 30 s, umbral 50%, recarga 15 s y reglas SSC/PvE/vida/sesión. Flags verificados: 62/2 Shadow, 62/1 Ninja y 62/4 Cerebro. No confundir 321 (enfriamiento del Cerebro) con efecto de esquive. No se cambia inventario.
