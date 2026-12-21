# Nigromante: fidelidad de las estadísticas (0.12.31-dev)

Se conserva el máximo de 20 invocaciones al inicio y de 375 con Legión en nivel 1000. La apariencia y el ataque de las almas usan la misma familia de la invocación activa más reciente. Si hay varias unidades ordinarias de esa familia, se selecciona el lanzamiento más reciente. Los contadores de Abigail y del tigre conservan el mayor daño original, según la mecánica nativa de sus cuerpos vinculados.

## Perfil de combate

- Daño actual del proyectil nativo, incluido el prefijo y los aumentos de daño que conoce el servidor. No se promedian especies distintas.
- Retroceso del proyectil de referencia (con los modificadores y el equipo que lo originaron), no un valor fijo de cero. Se aplica como ataque desde el ejército hacia el objetivo.
- Multiplicadores específicos del proyectil y acumulación de Abigail, tigre y dragón. Solo cuentan los espacios nativos reales; las almas no se convierten artificialmente en contadores del esbirro original.
- Variación de daño, suerte, penetración de armadura y cálculo de daño de marcas de látigo a través de las funciones disponibles en Terraria. Se mantienen las bonificaciones raciales.
- Golpes individuales a NPC: la defensa y el retroceso se procesan en cada impacto. Se distribuyen entre cuatro pulsos por segundo y se sincroniza el resultado de la oleada. Cada alma conserva un golpe por segundo, no toda la IA ni la cadencia específica del esbirro.
- Límites preventivos de 5000 de daño antes del bonus racial y 30 de retroceso. La bonificación racial sigue limitada por la lógica anterior.
- /recurso muestra daño y retroceso de referencia antes de la bonificación racial, azar y defensa.

## Simulación de Abigail

Flor de Abigail (objeto 5114), obtenida con Item.SetDefaults; el prefijo Ruthless se aplica mediante Item.Prefix del mismo servidor TShock. Sin otros modificadores de equipo. Se crean sus contadores y cuerpo vinculados con el daño y retroceso resultantes de las funciones nativas de arma. Los valores por ataque, antes de bonus racial, son:

| Espacios nativos | Modo | Sin prefijo | Ruthless | Retroceso normal | Retroceso Ruthless |
| --- | --- | ---: | ---: | ---: | ---: |
| 1 | Pre-Hardmode | 6 | 7 | 2 | 1,8 |
| 3 | Pre-Hardmode | 12 | 14 | 2 | 1,8 |
| 3 | Hardmode | 21 | 25 | 2 | 1,8 |

Prueba de defensa: se usa un NPC de laboratorio con 100 de defensa y 20 000 HP, y se observa que cada ataque registrado reduce su vida y transmite el retroceso correcto. Las seis variantes se verificaron mediante el protocolo y el hook de StrikeNPC de TShock 6.2.1/Terraria 1.4.5.8.

## Límites

La copia es estadística y no una reproducción completa de la IA original. Abigail nativa tiene fases de contacto sin retroceso y ataques activos con retroceso; las almas representan ataques activos. No se reproducen exactamente el área, ciclo de movimiento, inmunidad, cadencia, proyectiles secundarios ni activaciones especiales al impactar de cada especie. Las marcas y la penetración se conectan con los datos que posee el servidor; no se probaron todas las combinaciones de accesorios, látigos y prefijos. La prueba de integración usa un cliente de protocolo, no un Android físico ni el hosting Gaming4free.
