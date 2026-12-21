# Nigromante: ejército visible ampliado (0.12.29-dev)

Límite de 375 proyectiles cosméticos por ejército. La capacidad racial total no cambia: con Legión al nivel 1000 y un esbirro nativo se crean 374 almas adicionales, para 375 unidades. La representación conserva los efectos asociados a la última invocación activa, las habilidades y el combate de las versiones anteriores.

- Hasta 750 efectos simultáneos del plugin por servidor. El presupuesto se ajusta al número de proyectiles libres y reserva 100 espacios para el juego; libera efectos si se reduce la disponibilidad.
- Formación en anillos concéntricos para repartir las unidades.
- En ejércitos de más de 80 efectos se alternan los paquetes de posición entre pulsos. Las identidades se renuevan por grupos, evitando renovar todo el ejército a la vez durante el funcionamiento normal.
- Los efectos no ejecutan IA ni hacen daño por sí mismos. El cálculo del daño de las almas es independiente del presupuesto visual.
- El cliente vanilla decide el dibujo y la duración de cada efecto. Los límites del servidor permiten desplegar el ejército completo en condiciones favorables, pero no garantizan que todos los sprites se dibujen simultáneamente en todos los dispositivos.

Uso: `/recurso` muestra cupo, esbirros nativos, almas y número de efectos asignados. `/habilidad usar legion` incrementa temporalmente la capacidad. No hay migración de datos.

Validación: compilación Release sin advertencias ni errores, 161 pruebas unitarias correctas. Prueba de protocolo y servidor sobre Terraria 1.4.5.8/TShock 6.2.1. No se evalúa la tasa de FPS de Android ni la capacidad del hosting del usuario.
