# Auditoría de ORIGINS 0.8.0-dev · Fase 8

Fecha: 18 de diciembre de 2026. Código probado: [5d6578ff3da3cc2ddae0e2cccab06ff040c5fe1f](https://github.com/Shajs23224224/ORIGINS/commit/5d6578ff3da3cc2ddae0e2cccab06ff040c5fe1f).
[GitHub Actions 50400368559](https://github.com/Shajs23224224/ORIGINS/actions/runs/50400368559) **success**.

| Verificación | Resultado |
|---|---:|
| Compilación Release .NET 9 / TShock 6.2.1 / Terraria 1.4.5.8 | Aprobada |
| Pruebas unitarias | 98/98 |
| Pruebas de integración (6 arranques de TShock Linux x64) | 147/147 |
| Total | 245/245 |

Catálogo de 30 habilidades, 3 por raza. Se ensayaron requisitos, puntos y
rangos, rechazo de habilidades de otro linaje, modo observe sin gasto de forma,
dos paquetes nativos por forma, exclusión mutua, cooldown y reconexiones en las
10 razas. SQLite v4 conserva perfiles; pruebas de fases anteriores aprobadas.
La prueba unitaria comprueba además cancelación de reserva por vida, vencimiento,
revisión, idempotencia y efecto real del cálculo de cada pasiva mejorada.
Los perfiles avanzados se preparan con servidor de laboratorio detenido; no se
inyectan las filas nuevas de habilidades: se aprenden por comandos.

Primer intento [50399516039](https://github.com/Shajs23224224/ORIGINS/actions/runs/50399516039):
97/97 unitarias, 98 verificaciones de integración antes de EOF en handshake de
reconexión humana. No llegó a publicar binario. Se esperó a la liberación
del transporte y se añadió reintento limitado solo antes de recibir ranura
(ningún comando ni gasto se repite). Nueva prueba unitaria de todas las pasivas,
y nueva ejecución completa aprobada.

## Artefacto auditado

[Origins-tested](https://github.com/Shajs23224224/ORIGINS/actions/runs/50400368559/artifacts/17270859723)
- ZIP de Actions: 167648 bytes, SHA-256 `34a3effebe5edf9f177f179ae8086494bbfef30880ad6d4f474b3dad227c3fd8` (coincide con registro remoto).
- DLL: 173056 bytes, SHA-256 `ddc2749c328f34436821c934ffcc475c68511dc00fca8fe396c7856b4144334c` (coincide con log de integración y ambos manifiestos).
- ZIP instalable: 83903 bytes, SHA-256 `9ce31feae4560481ae8f0935365ac08cc9370315027e39e81b39f80411a71d81`.
CRC de ambos ZIP correcto; DLL interna idéntica byte por byte; sin bases de
jugadores ni complemento de laboratorio.

## Decisiones y límites

Los términos nuevos de las formas/rangos son propuestas iniciales de balance;
las tasas y Frenesí de fase 7 se conservan. Las formas requieren active y usan
dos buffs vanilla, no cambios de sprite. La cancelación de efectos locales se
verifica por vida/sesión; la gestión de buffs nativos depende del cliente. La
aceptación manual gráfica Android/PC, balance a largo plazo y despliegue en el
servidor público del usuario siguen pendientes. No se afirma que se hayan
ensayado esos escenarios. La fase siguiente no se inicia automáticamente.

[Especificación](FASE-8-HABILIDADES.md) · [Evidencia filtrada de CI](evidencia/FASE8-CI-50400368559.txt).
