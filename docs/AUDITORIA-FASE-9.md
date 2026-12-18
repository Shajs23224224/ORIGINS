# Auditoría ORIGINS 0.9.0-dev — Fase 9

## Resultado: aprobado

- Código verificado: `4cadedbf2f9573854607d01b70e665c95654e8b1`.
- [GitHub Actions 50406190849](https://github.com/Shajs23224224/ORIGINS/actions/runs/50406190849), intento 1: success.
- 113/113 pruebas unitarias, 0 fallos.
- 205 comprobaciones OK de integración; siete arranques reales del servidor TShock 6.2.1; prueba mediante protocolo, no cliente gráfico.
- [Artefacto Origins-tested](https://github.com/Shajs23224224/ORIGINS/actions/runs/50406190849/artifacts/17275571882).
- [Extracto de evidencia CI](evidencia/FASE9-CI-50406190849.txt).

## Verificación de entregables

| Archivo | Bytes | SHA-256 |
|---|---:|---|
| ServerPlugins/Origins.dll | 200192 | `fd20c1006c791cb8fc38919a8c61f0c82e194b442318024cf21363c3f6971fb1` |
| Origins.zip | 96103 | `d53b610fb938c2d3bbae03681cd1008d3dc8cfac83e94b72fbb6e7a85616f2aa` |
| ZIP exterior del artefacto CI | 192654 | `714d901b2bc280ad1b4a7648059b06e240ae17b6416236c1106ec69ab22d4ab2` |

CRC de ambos ZIP correcto; los bytes de la DLL dentro y fuera del paquete son idénticos, y el manifiesto coincide con el hash de GitHub Actions. ZIP de instalación contiene exclusivamente la DLL y SHA256SUMS (más directorio). No incluye CombatLab, mundos ni bases de datos.

## Cobertura

- Validación de migración de base de datos y persistencia v5 sin inventar bajas históricas.
- Ganancia de experiencia en bajas reales de enemigos comunes, fuertes, élites y jefe pre-Hardmode; subida de nivel, punto de atributo, bono de rama, misión sin duplicación, selección única y reconexión para cada una de las diez razas.
- Rama secreta del Slime en integración. Reglas de rangos, ramas, misiones y límites en pruebas unitarias; lógica de Gemelos en pruebas de dominio.
- Se conservan las pruebas de etapas anteriores, incluido combate y habilidades.

## Decisiones y límites

- [Diseño y configuración de fase 9](FASE-9-EXPERIENCIA-EVOLUCIONES.md). La curva lineal de 1.000 XP por nivel y los valores concretos de ramas, requisitos y recompensas no determinados en el diseño recuperado son decisiones de balance propuestas, no reglas previamente aprobadas.
- No se han añadido transformaciones visuales ni efectos de rama ajenos a la experiencia. Las misiones implementadas se basan en bajas verificadas; no se simulan misiones de objetos o exploración.
- Los Gemelos tienen lógica unitaria de doble baja, pero no se ha probado su encuentro completo en un servidor real. Los enemigos segmentados siguen la política conservadora previa; no se garantiza experiencia de todos los jefes multipartes. El jefe desconocido retiene la recompensa previa sin hito de jefe.
- No se ejercitó una partida gráfica Android/PC ni el servidor particular del usuario.
- Antes de instalar, respaldar mundos y bases de datos; para retroceder a una versión previa, restaurar también la copia anterior a la migración v5.
