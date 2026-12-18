# Fase 8 · Habilidades activas, pasivas y transformaciones · 0.8.0-dev

Alcance recuperado del plan original: AbilityID, tipo, nivel/rango máximo,
cooldown, duración, coste, requisitos, límite de acumulaciones y trigger;
estado bloqueada → disponible → activa → enfriamiento y cancelación por muerte.
Se añade estado pendiente mientras SQLite confirma el gasto.

## Catálogo

| Raza | Activa de fases 4–7 | Pasiva innata | Transformación |
|---|---|---|---|
| Humano | superacion | resiliencia | forma_heroica |
| Vampiro | frenesi | sed_nocturna | forma_nocturna |
| Demonio | furia | sacrificio | forma_infernal |
| Ángel | bendicion | luz_vital | forma_celestial |
| Elfo | afinidad | savia | forma_silvestre |
| No muerto | necrosis | vigor_necrotico | forma_lich |
| Licántropo | instinto | olfato | forma_bestial |
| Dracónido | llama | calor_interno | forma_draconica |
| Enano | fortaleza | aguante | forma_titan |
| Slime | amorfo | adaptacion | forma_colosal |

Rangos base 1 de activas y pasivas mantienen el balance anterior. Las fichas
v4 antiguas tienen pasiva innata virtual; no se sobrescriben sus filas.
No se requiere nueva migración. Rango máximo 3 excepto Frenesí y Sed nocturna
(máximo 1, conserva exactamente la configuración de la fase 7). Activas y
pasivas mejorables a rango 2 y 3 requieren niveles 3 y 6; cada mejora cuesta
1 punto libre. Las activas duran +2 s por rango adicional, sin cambiar coste
ni enfriamiento. Pasivas mejoradas: +25 pb por rango al drenaje de humano,
demonio, licántropo, dracónido y Slime (Slime sigue limitado al 4%); +1 HP por
rango en las bajas de demonio, no muerto, dracónido y enano, y pulsos diurnos,
de jungla, nocturnos o durante Fortaleza según la raza. El presupuesto
compartido de HP no cambia. El vampiro conserva exactamente la fase 7.

Cada transformación comienza bloqueada y se aprende por 1 punto a nivel 6.
Mejoras a niveles 9 y 12 cuestan 1 punto más. Coste 40 de recurso racial,
18/20/22 segundos, enfriamiento 180 s desde el activado persistente. Dos
buffs nativos diferentes y temporales por raza; en modo active únicamente.
No se altera el sprite, la AI, el inventario ni estadísticas internas sin
soporte del cliente. Las formas no dan automáticamente la bonificación
personalizada de la habilidad activa de esa raza. Es una primera propuesta
de balance, no valores adicionales recuperados del usuario.

## Uso

- /habilidades o /habilidad lista: catálogo de la raza propia y estados.
- /habilidad info <id>: rango/máximo, requisitos, disparador, coste, duración,
  espera, enfriamiento y acumulación.
- /habilidad aprender <id>: desbloquea transformación.
- /habilidad mejorar <id>: sube un rango, conserva enfriamiento.
- /habilidad usar <id>: activa; /habilidad usar y /frenesi conservan su uso.
- /recurso: consulta recurso y activa inicial.

Puntos, gasto y cooldown se escriben como cambio atómico por revisión.
No se puede mejorar ni activar entre dos efectos temporales simultáneos.
Reserva exclusiva por vida antes de la escritura. Un resultado tardío de una
vida anterior no activa nada; muerte/logout invalidan reserva y efecto local.
El cooldown permanece. No se reembolsa coste confirmado cuyo efecto sea
cancelado por cambio de vida/estado (contrato anterior). Los buffs nativos
son solicitudes al cliente; su duración y eliminación siguen el motor
vanilla. No se borran buffs arbitrariamente para no eliminar pociones ajenas.
No se activa una pasiva con comando. No se acumulan activas/formas; las
pasivas se sujetan a sus condiciones, permiso y cupo HP ya existentes.
El modo observe sigue siendo predeterminado; las transformaciones nuevas y
el puente HP requieren active. Slime sigue protegido durante selección.

## Pruebas

Suite unitaria: catálogo, rangos, costes, rechazo de raza/estado, recursos,
puntos, duplicación, revisión, expiración/reconexión y pasivas. Sexto arranque
de TShock: se prepara nivel 12 y recursos con el servidor detenido para evitar
miles de bajas en CI; no se insertan habilidades. Se ejecuta aprendizaje,
mejoras, activación, exclusión mutua, espera y reconexión para las diez razas.
Se comprueba recepción de dos paquetes nativos por forma y persistencia.
Los clientes gráficos Android/PC, balance prolongado y apariencia siguen
pendientes de aceptación manual.
