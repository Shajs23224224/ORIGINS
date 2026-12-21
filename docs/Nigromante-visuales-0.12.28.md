# Nigromante: representación visual de almas (0.12.28-dev)

Conserva el combate y la progresión de 0.12.27-dev. Las almas se representan con proyectiles cosméticos de Terraria, sin usar espacios de esbirros del cliente. El servidor registra las creaciones de esbirros y selecciona el último que sigue activo. Si desaparece, usa el último restante; si no hay esbirros, retira todos los efectos.

En reposo, los efectos orbitan alrededor del jugador. Durante el combate rodean el objetivo elegido por el ejército. La especie determina el efecto: burbujas para Slime, bolas de fuego para diablillo, aguijones para avispas, lanzas para pigmeos, dagas para Terraprisma, etc. Para especies sin una equivalencia específica se utiliza una calavera. El protocolo vanilla no ofrece un campo de textura ni permite cambiar el límite de esbirros del cliente; no se prometen copias exactas de los sprites originales.

Para proteger el límite global de proyectiles, se muestran hasta 20 efectos por ejército y 80 simultáneos del plugin en el servidor, reservando 100 espacios libres para Terraria. Estos límites son visuales y nunca reducen el daño ni la capacidad racial. Los proyectiles cosméticos tienen daño cero, no son hostiles ni amistosos en el servidor, no colisionan y no ejecutan IA ni crean proyectiles secundarios. Se eliminan al morir, salir, desactivar el modo active o perder la invocación, en la siguiente actualización del ejército.

## Validación

- Compilación Release sin advertencias ni errores.
- 161 pruebas unitarias aprobadas.
- TShock 6.2.1 / Terraria 1.4.5.8: prueba `tests/Integration/smoke.py --necro`, dos arranques y cierres correctos.
- Cliente de protocolo: recepción de los tipos de proyectil 410 y 376, cambio de tipo al crear el diablillo después del Slime y retiro de los efectos.
- Servidor: 19 y 20 efectos sin daño ni colisión, retirada a cero al perder los esbirros.
- Se conservaron daño efectivo, curación, beneficios nativos, persistencia racial y cupo de 375.

La prueba verifica los paquetes y el estado del servidor, no una captura gráfica de Android ni el rendimiento real de Gaming4free.
