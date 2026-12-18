# Auditoría fase 6 · ORIGINS 0.6.1-dev — 18 de diciembre de 2026

Código y pruebas: `df63fee09fe5044cd23126c05d0a333089f0adf7`. [Ejecución final de GitHub Actions](https://github.com/Shajs23224224/ORIGINS/actions/runs/50393059464).
TShock 6.2.1 / Terraria 1.4.5.8 / .NET 9 / Linux x64.
**75/75 pruebas unitarias; 79/79 comprobaciones de integración; 154/154 en total**.
Compilación Release: cero errores y cero advertencias del compilador.

## Evidencia
Cuatro arranques y cierres del servidor real. Se comprobaron las habilidades
anteriores, la curación por impacto del motor, recepción del paquete 66,
respuesta de HP por el cliente de protocolo y estado concordante en TShock,
ausencia de reenvío tras timeout, vida máxima, pasivas individuales de las
diez razas y copia nativa de adaptación (tres bajas de zombi de Slime).
Se corrigió un error exclusivamente en el arnés Python que reutilizaba el
nombre de variable de la ruta SQLite para un paquete de red. La siguiente
ejecución completa pasó. El cliente de protocolo **no es Terraria Android**;
la sincronización operacional no prueba causalidad ni animación gráfica.

## Artefacto auditado
[Origins-tested](https://github.com/Shajs23224224/ORIGINS/actions/runs/50393059464/artifacts/17268854817).
Fecha de expiración: 18-03-2027.

| Archivo | Bytes | SHA-256 |
|---|---:|---|
| ZIP exterior de GitHub | 149638 | `bcd737ab5001f2dceba900c253a79054da1fbacf8350bbde57f89ae4781449d5` |
| ServerPlugins/Origins.dll | 150528 | `834d7a9ef885c73bb41984220e0bc52d164d20b01b3cf17a24bc154809fd3f66` |
| Origins.zip | 74744 | `1496956ec13fe8e55de4c0f6547bab3bd2eab5f43946b26d0bf857323bbd3a2a` |

Descargado el artefacto; CRC de ambos ZIP, cabecera PE de DLL, comparación
byte a byte de DLL y SHA256SUMS entre ambos paquetes y coincidencia con hash
de la prueba de integración. El plugin de laboratorio no se distribuye.

## Decisión de fase
Fase 6 implementada y comprobada en laboratorio para diez razas, con
aceptación gráfica pendiente. No se inicia fase 7 porque el usuario pidió
cerrar fase 6 antes. Se conserva observe por defecto y active es opt-in.
[Especificación](../FASE-6-SINCRONIZACION.md) y [prueba Android](../PRUEBA-ANDROID-FASE-6.md).
Balance propuesto, adaptaciones limitadas; el decaimiento persistente de
sangre y transformaciones no se implementan en esta iteración.
La acción GitHub subyacente advierte sobre deprecación de Node para v4,
sin afectar la compilación ni resultados de pruebas.

## Resultados de CI

```text
    0 Warning(s)
    0 Error(s)
Resultado | 75/75 correctas | 0 fallos
SHA-256 834d7a9ef885c73bb41984220e0bc52d164d20b01b3cf17a24bc154809fd3f66
OK | arranque 1 con TShock 6.2.1 y Terraria 1.4.5.8
OK | firma OTAPI enlazada y configuración y SQLite creadas con la DLL sola
OK | SSC activo y esquema 3
OK | el invitado no puede leer un perfil
OK | inicio sin raza, sin sangre y con perfil privado
OK | consulta pública y denegación de cuatro operaciones administrativas
OK | dos cuentas simultáneas, apariciones y pulsos
OK | dos perfiles distintos en SQLite
OK | guardado solicitado en consola
OK | rechazo de JSON truncado sin perder reglas y recarga válida de 200 a 300 pb
OK | una cuenta permanece al salir la otra
OK | nuevo ingreso sin duplicar eventos
OK | guardado automático tras 30 s antes de la salida
OK | cero sesiones residuales
OK | tiempo de la primera conexión guardado
OK | la reconexión reutiliza la cuenta sin duplicar la ficha
OK | cierre 1 con descarga de Origins
OK | sin excepciones sin controlar en arranque 1
OK | arranque 2 con TShock 6.2.1 y Terraria 1.4.5.8
OK | el reinicio conserva la configuración editada y reconoce la DLL con nombre de versión
OK | tras reiniciar, cada cuenta recupera su propia ficha y sus visitas
OK | el tiempo acumulado sobrevive al reinicio
OK | cierre 2 con descarga de Origins
OK | sin excepciones sin controlar en arranque 2
OK | arranque 3 con TShock 6.2.1 y Terraria 1.4.5.8
OK | el inicio con error no sobrescribe el fichero
OK | recuperación en caliente con cuenta ya conectada
OK | cierre 3 con descarga de Origins
OK | sin excepciones sin controlar en arranque 3
OK | integridad final de SQLite v3
OK | cuatro cuentas y siete visitas exactas
OK | guardado de tiempo conserva progreso y enfriamiento
OK | sin filas huérfanas
OK | archivo de observación de la fase 2 intacto
    0 Warning(s)
    0 Error(s)
OK | arranque 4 con TShock 6.2.1 y Terraria 1.4.5.8
OK | exclusión de Slime sin permiso y cancelación de elección
OK | paquete nativo de buff recibido: humano
OK | raza humano: selección irreversible, habilidad y cooldown en SQLite
OK | paquete nativo de buff recibido: vampiro
OK | raza vampiro: selección irreversible, habilidad y cooldown en SQLite
OK | paquete nativo de buff recibido: demonio
OK | raza demonio: selección irreversible, habilidad y cooldown en SQLite
OK | paquete nativo de buff recibido: angel
OK | raza angel: selección irreversible, habilidad y cooldown en SQLite
OK | paquete nativo de buff recibido: elfo
OK | raza elfo: selección irreversible, habilidad y cooldown en SQLite
OK | paquete nativo de buff recibido: no_muerto
OK | raza no_muerto: selección irreversible, habilidad y cooldown en SQLite
OK | paquete nativo de buff recibido: licantropo
OK | raza licantropo: selección irreversible, habilidad y cooldown en SQLite
OK | paquete nativo de buff recibido: draconido
OK | raza draconido: selección irreversible, habilidad y cooldown en SQLite
OK | paquete nativo de buff recibido: enano
OK | raza enano: selección irreversible, habilidad y cooldown en SQLite
OK | paquete nativo de buff recibido: slime
OK | raza slime: selección irreversible, habilidad y cooldown en SQLite
OK | Slime conserva identidad y enfriamiento al reconectar
OK | combate en el motor real: dos atacantes, XP y absorción solo para quien da el golpe final
OK | enemigo de estatua excluido de la recompensa
OK | curación nativa de vampiro limitada, recibida por cliente de protocolo
OK | TShock acepta HP posterior y el puente confirma una sola solicitud
OK | segundo envío independiente
OK | falta de confirmación bloquea la vida y no reenvía curación
OK | vida completa: sin curación adicional tras reconexión
OK | pasiva nativa real: humano
OK | pasiva nativa real: demonio
OK | pasiva nativa real: angel
OK | pasiva nativa real: elfo
OK | pasiva nativa real: no_muerto
OK | pasiva nativa real: licantropo
OK | pasiva nativa real: draconido
OK | pasiva nativa real: enano
OK | pasiva nativa real: slime
OK | Slime registra tres bajas de zombi
OK | Slime recibe regeneración y adaptación de zombi
OK | cierre 4 con descarga de Origins
OK | sin excepciones sin controlar en arranque 4
OK | diez nuevas razas, cuentas auxiliares y perfil histórico
OK | integridad tras las fases 4 y 6
RESULTADO | Integración aprobada
```
