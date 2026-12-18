# Fase 9 · Experiencia y evoluciones · ORIGINS 0.9.0-dev

El plan original proponía 100 niveles, diez rangos globales, motor de
evoluciones lineales, ramificadas y secretas, y requisitos de XP, nivel,
enemigos, jefes, eventos, recursos, objetos, mundo y misiones. No fijó una
curva ni todos los nombres o requisitos. Esta entrega conserva la curva
existente y establece la primera implementación verificable del motor.

## Niveles y XP

XP acumulada; nivel = min(100, 1 + floor(XP / 1000)), con un punto libre por
nivel nuevo. Nunca se reduce el nivel existente ni se conceden puntos
retroactivos a un perfil inconsistente. La XP permanece registrada incluso
a nivel 100, saturada en Int64.MaxValue. Rango derivado automáticamente:

| Nivel | Rango |
|---:|---|
| 1 | Despertar |
| 5 | Novato |
| 10 | Desarrollado |
| 20 | Superior |
| 35 | Noble |
| 50 | Ancestral |
| 65 | Supremo |
| 80 | Legendario |
| 90 | Semidiós |
| 100 | Divino |

El rango global no reemplaza la etapa fisiológica histórica del vampiro
(inicial/joven configurables) ni los estados de habilidades de la fase 8.

| Categoría verificada | XP base |
|---|---:|
| Común: vida máxima 5–249 | 5 |
| Fuerte: 250–999 | 15 |
| Élite: ≥1000 | 50 |
| Minijefe de evento de lista explícita | 150 |
| Jefe pre-Hardmode de lista explícita | 300 |
| Jefe Hardmode de lista explícita | 750 |
| Moon Lord (núcleo) | 2500 |
| Otro NPC marcado boss sin clasificación completa | 100 (compatibilidad; no cuenta para hitos de jefe) |

Se captura tipo y HP máximo del motor antes del impacto. No se confía en
paquetes del cliente ni se premia por daño declarado. La clasificación de
jefes depende del tipo, no del flag Hardmode del mundo. Una aparición validada
solo premia al último atacante, con el ledger existente. No se premian
PvP, estatuas, amistosos, segmentos ni impactos no válidos. Los Gemelos se
premian como victoria conjunta solo con pareja observada y dos bajas
verificadas, no si uno desaparece. El Devorador de Mundos y otros casos
segmentados excluidos por la política previa no se declaran victorias
completas. No se afirma cobertura de todos los jefes multipartes.

El humano tiene +20% XP (propuesta original). Los nuevos bonos de rama
se suman porcentualmente y se redondean hacia abajo. Las recompensas de
sangre y drenaje personalizadas de fase 7 no se modifican por el nuevo XP:
+1 enemigo normal y +10 jefe completo por defecto. Rango y XP no cambian
coste/duración/cooldown de habilidades.

## Motor de evolución: 32 rutas

Los diez personajes avanzan inicialmente por la ruta lineal. A nivel 20
(≥19000 XP), 25 bajas registradas y 5 élites (rama caza) o 1 victoria de jefe
(rama conquista) desbloquean la elección; no se cambia de raza. La elección
es permanente, en dos pasos con caducidad de 60s y transacción por revisión.
No se puede seleccionar una raza ajena, y la rama secreta no se muestra antes
de satisfacer sus condiciones. Todos tienen una alternativa secreta a nivel
65, ≥64000 XP, 300 bajas, 25 élites, 5 jefes y las tres misiones reclamadas.
La ruta secreta requiere mantener la rama lineal hasta ese momento.

| Raza | Caza | Conquista | Secreta |
|---|---|---|---|
| Humano | humano_cazador | humano_campeon | humano_trascendente |
| Vampiro | vampiro_nocturno | vampiro_arcaico | vampiro_dios_sangre |
| Demonio | demonio_verdugo | demonio_infernal | demonio_abismo |
| Ángel | angel_custodio | angel_serafin | angel_celestial |
| Elfo | elfo_explorador | elfo_guardian | elfo_primordial |
| No muerto | nomuerto_espectro | nomuerto_lich | nomuerto_inmortal |
| Licántropo | lic_antiguo | lic_alfa | lic_luna_eterna |
| Dracónido | dragon_escama | dragon_ancestro | dragon_primordial |
| Enano | enano_forjador | enano_bastion | enano_titan |
| Slime | slime_adaptativo | slime_colosal | slime_primigenio |

Humano tiene dos ramas adicionales: humano_sabio (nivel 20, 25 bajas)
y humano_cronista (mismos requisitos y misión cacería reclamada). Nombres y
requisitos concretos son propuestas para validar balance, no términos
previamente cerrados. Las rutas secretas son alternativas a las convencionales.

- Caza: +20% XP de comunes, fuertes y élites.
- Conquista: +20% XP de minijefes, jefes clasificados y Moon Lord.
- Sabio: +10% XP de bajas.
- Cronista: +25% XP de misiones.
- Secreta: +15% XP de todas las bajas y +25% en misiones.

Los beneficios son de progresión; no se inventan cambios de sprite,
genética, daño/defensa permanente ni transformaciones adicionales. Los
requisitos de objetos y progreso de mundo quedan para sistemas que tengan
evidencia validada de inventario/estado de mundo.

## Misiones raciales verificables

- Cacería: 25 bajas, 100 XP base.
- Élite: 10 élites, 500 XP base.
- Conquista: 3 jefes clasificados completos, 1000 XP base.

Se reclaman una sola vez por perfil/raza. Contador y bandera de reclamación,
XP, nivel, puntos y mutación son una única transacción; no se confía en
autodeclaraciones ni se repiten solicitudes inciertas. Los nuevos contadores
empiezan en cero porque v4 no registraba historial fiable de bajas. No se
reinicia XP, habilidades, sangre ni enfriamientos.

## Comandos y actualización

- /xp: nivel, XP, rango, rama, bajas y objetivos.
- /evolucion o /evoluciones: requisitos y ramas de la raza.
- /evolucion elegir <id>, /evolucion confirmar, /evolucion cancelar.
- /misiones, /misiones reclamar <id>.

Cambios requieren cuenta autenticada, viva, SSC y PvP desactivado. El modo
observe conserva el comportamiento previo de progresión; active solo cambia
curación, reloj sanguíneo y formas. El SQLite v5 migra dentro de transacción;
respaldar toda la carpeta Origins con servidor detenido antes de actualizar.
Para volver a la DLL v0.8 restaurar la copia v4; no renombrar ni editar tablas.

CI comprueba migración, límites, XP, rangos, rutas y misiones de las 10 razas,
deduplicación, Gemelos en dominio, y siete arranques TShock. En el séptimo se
siembra un perfil cerca del nivel/requisito con servidor detenido y las
siguientes bajas, reclamos y evoluciones se ejecutan mediante el motor y
comandos. Cliente gráfico Android/PC y balance prolongado siguen pendientes.
