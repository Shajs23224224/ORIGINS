# Nigromante: compatibilidad de invocaciones (0.12.30-dev)

El ejército admite esbirros y centinelas de los báculos y demás armas que crean invocaciones persistentes. Se utiliza el último tipo de invocación activa que creó el jugador, normalizando las variantes de una misma familia. Todas las 61 definiciones de proyectil nativo de invocación (46 objetos de invocación con daño, excluidos látigos y el guardián de armadura) tienen una apariencia cosmética explícita. El efecto de calavera permanece como respaldo para futuras especies sin equivalencia.

Los contadores de Abigail, tigre del desierto y los segmentos del dragón de polvo estelar se coordinan con sus cuerpos. Las variantes no sustituyen indebidamente un báculo más reciente. El ejército reconoce un cuerpo ligado incluso durante la ausencia temporal de su contador, y no cuenta ese cuerpo dos veces si el contador existe. Si un proyectil no informa daño original se utiliza su daño actual positivo; si ambos son cero, las almas siguen visibles pero no se inventa daño.

Los centinelas ahora pueden iniciar el ejército junto con los esbirros. Sus espacios nativos siguen siendo los de Terraria; cada centinela activo ocupa una unidad en el cálculo total racial. Las mascotas cosméticas, látigos, disparos de esbirros y guardián de armadura no invocan almas por sí mismos.

Se preservan 20 espacios iniciales y 375 con Legión al nivel 1000, el presupuesto visual, las habilidades raciales y el modo de combate anterior. No se modifica el APK. Las apariencias son efectos originales del cliente asociados a cada especie; la forma exacta de cada esbirro no se puede imponer por el protocolo vanilla.

## Validación

Compilación Release sin errores/advertencias; 162 pruebas unitarias. Laboratorio TShock 6.2.1, Terraria 1.4.5.8: inspección de los 46 objetos y 61 tipos de proyectil, verificación de apariencias no hostiles y recepción de sus paquetes mediante cliente de protocolo. Incluye casos de cuerpos vinculados, centinelas, daño cero y variantes de araña, además de regresión de 374 almas cosméticas junto a un esbirro. Los proyectiles de la matriz son instancias de laboratorio creadas con sus valores nativos; esto no constituye una prueba gráfica con el cliente Android ni una partida real con cada arma.
