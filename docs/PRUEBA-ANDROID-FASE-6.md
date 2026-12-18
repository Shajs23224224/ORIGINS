# Aceptación gráfica pendiente · Fase 6
En un servidor de pruebas propio con TShock 6.2.1 y Terraria 1.4.5.8:
1. Guarda copias de la DLL anterior, `tshock/Origins` y base de cuentas.
   Instala una sola DLL de Origins, reinicia, verifica el diagnóstico.
2. Conserva SSC. Concede `origins.skill` solo al grupo de prueba; no uses
   permisos de excepción a SSC ni desactives protecciones de TShock.
3. Cambia `"mode":"observe"` por `"mode":"active"` en
   `tshock/Origins/vampiro.json`, recarga con `origins recargar`.
4. Usa una cuenta Vampiro con sangre positiva, sin accesorios ni buffs de
   regeneración. Durante el día, deja que un NPC normal te dañe. Anota la
   vida antes de golpear y tras el golpe, y observa el HP nuevamente cinco
   segundos después y tras el siguiente daño. Usa una segunda cuenta para
   observar el mismo evento. Repite con latencia superior.
5. Repite cerca de la vida máxima, en vida crítica, con PvP activado (no
   debe curar), al morir y tras reconectar. Los enemigos de estatua no deben
   generar recompensa ni curación.
6. Comprueba `origins diagnostico` antes y después: los contadores de
   envío y sincronización solo deben crecer una vez por curación observada.
   Si aparece un incierto, no debe reenviar durante esa vida.
7. Documenta versión y plataforma cliente, vida inicial/final, daño
   efectivo observado, resultados y diagnóstico. Repite con las demás razas
   bajo sus condiciones en FASE-6-SINCRONIZACION.md.
8. Ante reversión, duplicación o curación inesperada, cambia de nuevo a
   `observe` y recarga. Conserva logs. No declarar fase 6 cerrada en
   cliente gráfico hasta completar las comprobaciones.
