# Fase 6 · Curación y sincronización · 0.6.1-dev

El plan recuperado distingue fase 6 (curación real y sincronización) de fase
7 (vampirismo, sangre y regeneración). La versión 0.6.0-dev solo enviaba
buffs nativos. Esta ampliación añade un puente HP experimental, manteniendo
la elección de las diez razas, la persistencia v3 y sus habilidades existentes.

## Contrato de salud
* `mode: observe` sigue siendo el valor inicial; cambiar a `active` en
  `tshock/Origins/vampiro.json` y ejecutar `origins recargar` habilita
  curación y pasivas. Es una opt-in del administrador para una mecánica nueva.
* Solo SSC, jugador autenticado vivo, sin PvP, con `origins.skill`, sin
  bloqueo TShock. Impacto verificado por OTAPI; no se recompensa el paquete.
* Se emite una única solicitud PlayerHealOther, limitada por HP faltante
  y presupuesto móvil de 1000 ms, común a las fuentes. No se fija
  statLife ni se emite un paquete adicional que duplique la curación.
* Confirmación operacional: PlayerHP posterior al envío, identidad y vida
  iguales, máximo igual, HP esperado exacto y estado TShock concordante.
  No es prueba causal ni confirmación del cliente gráfico. Informes
  ambiguos o ausencia durante 2500 ms bloquean nuevos envíos de esa vida;
  nunca se reintenta. La reconexión o muerte elimina la sesión temporal.
* Las fracciones no se transfieren entre vidas. Pulsos atrasados omitidos.
* El comando diagnóstico distingue envíos, sincronizaciones, HP observados,
  inciertos y rechazos; no declara como curado un HP solo solicitado.

## Propuesta de pasivas, no balance definitivo

| Raza | Pasiva adicional en modo activo |
|---|---|
| Humano | 2% de daño efectivo recuperado bajo 25% HP |
| Vampiro | Tasas configuradas según etapa, crítico y Frenesí; recuperación nocturna |
| Demonio | 3% durante Furia; 2 HP por baja, 5 por jefe |
| Ángel | 1 HP/5 s de día, 2 durante Bendición |
| Elfo | 1 HP/6 s en jungla, 2 durante Afinidad |
| No muerto | 1 HP/6 s nocturnos, 2 durante Necrosis; baja nocturna |
| Licántropo | 2% de daño efectivo nocturno |
| Dracónido | 2% durante Llama; 2 HP por baja, 5 por jefe |
| Enano | 2 HP por baja bajo mitad de vida, 4 por jefe; 1/8 s durante Fortaleza |
| Slime | 1% de absorción, +0,2% por especie registrada hasta 4%; adaptación nativa tras 3 bajas de una especie permitida |

Las demás razas tienen umbrales de etapa 1000, 5000 y 15000 XP. El vampiro
conserva los umbrales de su JSON. Las adaptaciones de Slime se restringen a
slime azul, zombi, murciélago y demonio; no se copian AI, estadísticas completas,
o inmunidades arbitrarias. La habilidad aplica el buff racial existente y, si
corresponde, una adaptación de máximo diez segundos. Las pasivas no se envían
con recurso cero.

## Criterio de cierre
Pruebas de dominio de fracciones, cupo, timeout, informes ambiguos, pasivas
y evolución; pruebas de servidor real y cliente de protocolo con envío
nativo, respuesta HP y ausencia de respuesta. Un cliente de protocolo
reproduce solo el intercambio de paquetes: **la prueba Android/PC gráfica
sigue pendiente**. No iniciar fase 7 ni anunciar curación gráfica demostrada
hasta verificarla. Decaimiento de sangre persistente, transformaciones y
ampliación de adaptaciones siguen fuera de la prueba de sincronización y
requieren la fase de diseño racial posterior.
