# Herencia Lunar vampírica — revisión de implementación

## Contrato
Por noche completa acreditada al perfil: +0,5% de daño, +0,05 puntos porcentuales de absorción (5 pb), +1% de regeneración relativa al valor base, +0,25 defensa plana y +0,04 pp de resistencia. La resistencia teórica combinada con eventos se limita al 95%. Los incrementos futuros pierden 1 punto porcentual cada 100000 noches (no multiplicativo), sin retirar lo ganado. La edad efectiva alcanza 5050000 a los 10000000 de noches y deja de crecer. Se conserva el calendario, los eventos y sus multiplicadores.

## Aplicación
- Daño: método original OTAPI StrikeNPC, una sola ejecución, sujeto a los filtros existentes y al techo de entrada de 10000 de daño. No PvP.
- Absorción: tasa exacta sub-pb, acumulación por vida; máximo 100% de daño efectivo. Los demás nueve perfiles conservan su presupuesto y tasa.
- Regeneración: mantiene el pulso y fracciones anteriores. Todas las fuentes comparten presupuesto móvil: para vampiro, piso(cupo configurado × (1 + 0,01 × edad efectiva)), máximo 1000 HP/s. El cupo no supera la vida faltante en cada solicitud. Se conserva confirmación, cuarentena, SSC, permiso y exclusión PvP.
- Protección: Terraria vanilla calcula daño recibido en el cliente y no dispone de paquete estándar para transmitir defensa/arbitraria resistencia exacta. Se envían buffs nativos Ironskin (+8 defensa) y Endurance (10% reducción) a partir de los respectivos umbrales calculados, renovados cada segundo por 120 ticks, sin reemplazar una duración mayor observada. No se garantiza protección adicional exacta por encima de esos valores, ni acumulación con pociones equivalentes. No se alteran informes de HP ni se reembolsa daño no verificado. Para aplicar los valores exactos en todos los impactos se requiere cliente modificado compatible o un modelo de combate de autoridad del servidor validado aparte.
- Perfil: /perfil informa edad, bonificaciones teóricas y presupuesto; números reales de daño y curación sujetos a límites y requisitos.
- Persistencia: reutiliza progress.lunar_nights (SQLite v8); sin migración, sin reseteo. Otras nueve razas no reciben protección lunar.

## Validación
Pruebas unitarias: incrementos, fracciones, frontera de 100000 y saturación, eventos, protección discreta, presupuesto y aislamiento racial. Smoke de TShock 6.2.1: edad sintética con servidor detenido y comprobación de paquetes nativos; no equivale a prueba gráfica ni demuestra resistencia exacta. CI compila y ejecuta suites antes de empaquetar. Consultar resultado del commit en Actions. La validación gráfica Android/PC continúa pendiente.