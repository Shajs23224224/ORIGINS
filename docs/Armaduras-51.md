# ORIGINS 0.12.51-dev
Esta guía sustituye a la 0.12.50 para solar y sagrada. La armadura activa funciona en Terraria. Los conjuntos secundarios usan protección automática de ORIGINS. /hacker defensa auto la habilita y /hacker fusion muestra las cargas. Equivalentes con /alien.

La reserva solar usa el proyectil de Terraria 608 con daño base 150 escalado por melee del servidor y reinicia la recarga de tres segundos al consumir una carga. El pulso anterior se eliminó. La embestida y el escudo visual persistente requieren la armadura activa. Los escarabajos de reserva siguen simulados. El juego descarta las cargas si falta la condición interna de conjunto y retira el buff 59 sin protección sagrada equipada.

La reserva sagrada activa ShadowDodge y envía el evento 62/2 tras detectar la pérdida. El daño inicial sigue compensado en los tres casos. No se cubren pérdidas letales ni se garantiza inmunidad local del teléfono. Prueba en TShock con cliente de protocolo y llamada directa a los dos métodos en laboratorio, sin Android físico. El laboratorio registró 80 ticks en el servidor y daño 199 en un NPC de prueba. El daño varía. No se instala CombatLab en producción.
