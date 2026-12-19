# Fase 12 · Optimización y pruebas multijugador (candidata 0.12.0-dev)

Última fase del plan original. La compilación de referencia #82 (5afa55733722429fece02e101b55a0c90f063312) terminó con 123/123 pruebas, integración TShock 6.2.1 y artefacto. Esta entrega amplía la validación, no declara completados los pendientes de fases anteriores.

## Cambios de rendimiento y fiabilidad

- La cohorte lunar ya no crea un HashSet ni consulta todos los perfiles por tick. Solo registra candidatos al anochecer y revalida la cohorte superviviente; conserva token y época de vida para invalidar muerte/respawn, desconexión y reemplazo de ranura.
- Evita recorridos de créditos de drenaje y noches si no hay pendientes; frena desbordamientos del contador temporal.
- Procesa hasta 128 respuestas de escritura por actualización, conservando el orden FIFO. Mantiene el límite anterior de 128 impactos de curación y la confirmación antes de nuevas solicitudes. Evita crear sesiones HP en el recorrido de confirmaciones cuando no hay envío pendiente; conserva pausa y cuarentena.
- Captura día/evento una vez por pasada de salud; elimina cálculo lunar duplicado en recuperación.
- Diagnóstico administrativo: muestras, media, pico, actualizaciones propias >16,7 ms, cola HP y respuestas. Esto mide tiempo de Origins, no TPS total, memoria global ni latencia de red. No se promete mejora porcentual sin benchmark comparativo.

## Ensayos

- Escenario unitario de 64 cuentas concurrentes, asignación a las diez razas, 256 recompensas y rechazo de sesión antigua. SQLite usa un escritor; no se cambia el esquema v8.
- Cohorte nocturna: entrada tardía, muerte y reconexión invalidan crédito aunque el jugador retorne entre actualizaciones.
- Métricas con reloj simulado; la integración conserva pruebas anteriores (recompensas de motor, habilidades, genética, migraciones, fracciones, límites, protección nativa, SQLite).
- Escenario TShock real, cuatro clientes de protocolo simultáneos, seis bajas alternando atacante final y comprobando exclusivamente su XP/contador, tres cuentas sin crédito cruzado. Verificación de telemetría y SQLite al final. No son 64 clientes reales: ese número corresponde exclusivamente a la prueba de dominio/persistencia.

## Criterios de cierre

1. CI de la candidata: compilación Release, pruebas unitarias, integración, ZIP con SHA256, sin fallos. Consultar el commit asociado en Actions.
2. Pruebas gráficas PC/Android de curación/daño y reconexión con latencia real; aún pendientes de un servidor y clientes de prueba.
3. Prueba de carga con la cantidad objetivo de jugadores, medición de latencias y memoria, umbrales de aceptación acordados. El laboratorio CI de cuatro conexiones no demuestra capacidad de producción.
4. Las limitaciones documentadas de defensa/resistencia arbitrarias y atributos genéticos deben resolverse o aceptarse explícitamente; especialización/Primordial vampírico sigue pendiente. No se convierte la candidata en versión estable sin cerrar o aceptar esas limitaciones.

No se alteran los buffs, tasas, calendario o genética de las diez razas ni se aplica migración; conserva base y mundo antes de instalar la DLL. Modo observe continúa por defecto.
