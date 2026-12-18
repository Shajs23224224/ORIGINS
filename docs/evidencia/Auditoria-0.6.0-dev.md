# Auditoría ORIGINS 0.6.0-dev — 18 de diciembre de 2026

## Evidencia verificable

- Código y pruebas: commit `9826ef87248abb60fa205fb6c6be97ce078e66c0`.
- [GitHub Actions, ejecución final 50389939127](https://github.com/Shajs23224224/ORIGINS/actions/runs/50389939127).
- TShock 6.2.1, Terraria 1.4.5.8, OTAPI 3.3.14, .NET 9, Linux x64.
- Compilación Release: 0 errores, 0 advertencias.
- 69/69 pruebas unitarias; 63/63 comprobaciones de integración, total 132.
- Cuatro arranques y cierres de TShock real de laboratorio. La prueba de combate usa el método real StrikeNPC en una instancia efímera con dos cuentas; no simula un combate desde una sesión Android.
- La fase 4 queda validada en las diez razas. La fase 5 está validada para golpes directos y la atribución de una baja al último atacante; enemigos de estatua excluidos. La fase 6 entrega una habilidad racial inicial nativa y un recurso persistente por raza. Se verificó recepción del paquete de buff, no el efecto en el cliente gráfico.

## Binarios comprobados

[Artefacto de la ejecución final](https://github.com/Shajs23224224/ORIGINS/actions/runs/50389939127/artifacts/17268141899) (expira el 18 de marzo de 2027).

| Archivo | Bytes | SHA-256 |
|---|---:|---|
| Archivo exterior de GitHub | 133008 | `ffe376df0d47c93f77b5e70725a628673c2bb62fa0dd31eee8b8857a42263057` |
| ServerPlugins/Origins.dll | 133120 | `3a00eac37d43d41e1c1bcf741a1643e5c141b97552ec0a44820d3de2099a505f` |
| Origins.zip | 66198 | `6cde0c60167d52421ed0819ee9c832207c7228ce16b015066af7460aae414153` |

Descargado el artefacto final; integridad CRC de los dos ZIP verificada; la DLL interior coincide byte a byte con la DLL exterior, con SHA256SUMS y con el hash impreso por la prueba de integración. Complemento de laboratorio excluido del paquete.

## Hallazgos y límites
- El desarrollo corrigió referencias al runtime OTAPI y el séptimo argumento de su delegado de golpe. Se comprueba la vinculación de la firma al arrancar y el caso real de dos atacantes en el laboratorio.
- La selección es definitiva, con permiso especial para Slime, y SQLite conserva el esquema v3. Las habilidades consumen recursos antes de enviar el efecto; un cambio de estado puede cancelar el efecto sin reembolso.
- Curación personalizada vampírica, regeneración nocturna y decaimiento de sangre continúan sin activarse. Slime registra bajas por especie pero no copia poderes o inmunidades. No se implementaron todas las pasivas, transformaciones ni evoluciones de raza. Los valores iniciales de balance de las otras razas son propuestos. 
- Pendientes: ensayos gráficos Android/PC, combate mediante paquetes de un cliente real, proyectiles, invocaciones, jefes segmentados (excluidos), concurrencia intensiva y compatibilidad con otros plugins que interceptan StrikeNPC.
- Una cola saturada o un fallo de almacenamiento puede descartar una recompensa; los rechazos de cola y fallos de datos son visibles en diagnóstico. El servidor se debe respaldar antes de instalar una revisión dev.

## Resultados extraídos de la ejecución indicada

```text
    0 Warning(s)
    0 Error(s)
Resultado | 69/69 correctas | 0 fallos
SHA-256 3a00eac37d43d41e1c1bcf741a1643e5c141b97552ec0a44820d3de2099a505f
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
OK | cierre 4 con descarga de Origins
OK | sin excepciones sin controlar en arranque 4
OK | diez nuevas razas, cuenta auxiliar y perfil histórico
OK | integridad tras las fases 4 y 6
RESULTADO | Integración aprobada
```
