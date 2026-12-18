# ORIGINS 0.2.0 · Auditoría de la fase 1 y aceptación de la fase 2

18 de diciembre de 2026 · Servidor local Linux x64 · Entrega para evaluación

**Resultado.** El núcleo compilado pasó la validación de inicio, configuración, permisos, sesiones y cierre en TShock 6.2.1. La DLL se puede instalar en un entorno de prueba con esa versión. Sigue en observación. Los valores de absorción que muestra el comando de prueba son cálculos sin efecto en el personaje.

## 1. Evidencia y alcance

| Control | Resultado |
|---|---|
| Archivo original | CRC del ZIP correcto. Extracción idéntica al árbol de la fase 1 |
| Compilación | .NET SDK 9.0.321, Release, sin errores ni advertencias |
| Pruebas C# | 37 de 37, con una comparación de 10 000 entradas deterministas contra aritmética decimal |
| Auditoría SQL diferencial | 6 datos inválidos admitidos por el esquema original y rechazados por el nuevo |
| Integración local | 22 comprobaciones aprobadas en una secuencia de tres arranques y tres cierres |
| Concurrencia ensayada | Hasta dos clientes de protocolo conectados a la vez. Cuatro cuentas temporales en total |
| Destino | TShock 6.2.1.0, Terraria 1.4.5.8, protocolo 326, TerrariaAPI 2.1.0.0 y OTAPI 3.3.14 |

La aprobación se limita a esta combinación de versiones y plataforma. No se instaló ningún archivo en el servidor del usuario. El ensayo empleó una copia de un mundo de laboratorio y clientes locales sin interfaz gráfica. No incluye una partida desde Android, una prueba de carga masiva ni una validación de combate.

## 2. Qué se encontró y cómo se corrigió

| Prioridad | Hallazgo reproducido en la fase 1 | Acción en 0.2 |
|---|---|---|
| Bloqueante para instalación | No existían proyecto compilable, punto de entrada ni DLL | Solución .NET 9, referencias al servidor real, inicialización y descarga mediante TerrariaAPI |
| Alta | La prueba original no ejecutaba el algoritmo C# | Se ejecuta el código de la DLL y se cubren fracciones, límites, sobreimpacto, salud crítica y entradas inválidas |
| Alta | Los tipos y límites SQL permitían datos incoherentes | Tablas STRICT con comprobaciones adicionales. Migración transaccional con verificación de esquema, referencias e integridad |
| Alta | Existía un JSON de ejemplo sin validación en ejecución | Validación antes de activar cambios, rechazo de claves desconocidas o repetidas y recuperación en caliente |
| Media | No había gestión del registro de eventos ni identidad de sesión | Registro único, retirada en orden inverso, generación por sesión y limpieza por salida |
| Media | Los intervalos figuraban en el diseño sin un reloj ejecutable | Pulso basado en reloj monotónico. Omite intervalos vencidos al reanudarse el juego |

La prueba histórica de Python sí pasó. Solo comprobaba una parte de las restricciones de SQLite y dos parámetros del JSON. Por sí sola no demostraba que TShock pudiera cargar el complemento.

### Datos que admitía SQLite

La prueba diferencial intenta guardar un identificador de cuenta negativo, una revisión negativa, XP de texto, una etapa en blanco, un vencimiento negativo y una clave de operación vacía. El esquema 2 rechazó cada intento. La migración de una base válida conservó el perfil, la habilidad y la mutación. Al migrar una base con XP de texto, se revirtió la operación y se comprobaron el valor previo y la versión 1.

La base propia se encuentra en `Origins/observacion.sqlite` bajo la carpeta de datos de TShock. La fase 2 no guarda fichas de jugadores. Las tablas están preparadas para la siguiente fase. Se rechazan bases ajenas, versiones futuras y esquemas modificados.

## 3. Prueba sobre el servidor

1. Una instancia temporal cargó la DLL con las bibliotecas incluidas por TShock. El plugin creó su JSON y su base sin archivos auxiliares manuales.
2. Un jugador pudo consultar el estado. Se le denegaron diagnóstico, recarga y simulación. La consola ejecutó esas operaciones.
3. Entraron dos cuentas simultáneas. Al salir una quedó una sesión. Entró una tercera y, tras las dos desconexiones, el contador volvió a cero. Se verificaron tres entradas, tres salidas y tres cierres de sesión.
4. La prueba de 100 de daño dio +2 HP teóricos. Se introdujo un JSON roto y se mantuvo +2. Al cargar una tasa válida de 300 puntos básicos se obtuvo +3. El segundo arranque conservó +3.
5. El tercer arranque con un archivo inválido dejó el plugin suspendido y el servidor disponible. Tras restaurar el JSON original y recargarlo, el núcleo reconoció a la cuenta ya presente y volvió a calcular +2. En ese caso el diagnóstico puede mostrar una sesión y cero entradas porque el ingreso ocurrió durante la suspensión.
6. La verificación final de SQLite resultó satisfactoria. Las tres tablas de Origins estaban vacías y el servidor cerró limpiamente en cada ejecución.

**Cómo interpretar los errores de la evidencia.** El contador de errores aumenta una vez al provocar un fallo de configuración. Es el resultado esperado de las pruebas de recuperación. El contador de pulsos puede quedar en cero con un mundo vacío. Avanzó con jugadores presentes.

Durante la preparación se detectaron dos problemas en las pruebas. Un JSON de un byte fallaba en la comprobación de tamaño antes de llegar al analizador. Se separaron ambas condiciones. Además, el servidor de prueba regeneró una configuración SSC incompleta y arrancó con SSC inactivo. Se repitió la prueba con el bloque completo y se exigió que el diagnóstico mostrara SSC activo.

## 4. Límites para la siguiente fase

- La fase 3 debe implementar el repositorio de perfiles por cuenta, el control de concurrencia y el guardado de progreso. La elección de raza corresponde a la fase 4.
- Los eventos de aparición, muerte y ataque son señales. Una señal de ataque por sí sola no determina el daño efectivo, su autor final ni que deba curarse al jugador. No se forzaron muertes de jugadores ni se validó atribución de impactos en esta entrega.
- El simulador recibe un presupuesto ya gastado como parámetro. La ventana móvil, los envíos de vida y su confirmación en el cliente se probarán al desarrollar combate y curación.
- Antes de habilitar el robo de vida, comprobar con dos clientes un objetivo compartido, el daño restante del enemigo, el límite de vida, la desconexión y el estado de los corazones al cabo de cinco segundos y tras otro impacto.

## 5. Reproducción y procedencia

Los comandos exactos están en README.md. Los archivos en docs/evidencia incluyen compilación, prueba histórica, diferencias SQL, resultados C# y transcripción de la aceptación local. El manifiesto SHA256SUMS identifica cada archivo del paquete.

- ZIP original Origins 0.1 · SHA-256 `9c75b128989ccbc2671751a86c71a28f4fe63ff56626f5ae8476f459e55c56c3`
- [Distribución oficial TShock 6.2.1](https://github.com/Pryaxis/TShock/releases/tag/v6.2.1) · ZIP Linux x64 verificado con SHA-256 `deb9189acbdbd2ee0f0a06fffe15358033859a4ba842b22f79a84bda68600105`
- [Código de la versión utilizada](https://github.com/Pryaxis/TShock/tree/v6.2.1/TShockAPI) · contratos de eventos, configuración de SSC y número de versión
- DLL de esta entrega · SHA-256 `6276a61d0e2577ee47b292733bf0efadb881951efcd94ee5aa09bfe2590aef68`
