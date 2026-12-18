# Auditoría de ORIGINS 0.7.0-dev (fase 7)

Fecha: 18 de diciembre de 2026. Código probado: [f32ebbb3948e95ab670f712b6e3dbd497c689e48](https://github.com/Shajs23224224/ORIGINS/commit/f32ebbb3948e95ab670f712b6e3dbd497c689e48).
[GitHub Actions 50395864361](https://github.com/Shajs23224224/ORIGINS/actions/runs/50395864361): **success**.
- Compilación Release .NET 9 contra TShock 6.2.1 / Terraria 1.4.5.8.
- Unitarias 83/83; integración 92/92 (cinco arranques de TShock Linux x64); total 175/175.
- Diez razas: elección, recursos, cooldown y curación/pasivas de fase 6 conservados.
- Fase 7: migración 3→4 sin deuda histórica, minutos elegibles, persistencia, revisiones atómicas, sangre cero, retorno por baja, regeneración exacta de 1 HP confirmada, sin nuevas pérdidas para otras razas.
- Primer intento [50395031619](https://github.com/Shajs23224224/ORIGINS/actions/runs/50395031619): 83/83 unitarias; falló la confirmación nocturna al responder con un HP previo supuesto. No se publicó artefacto. Se verificó HP real antes de responder, se endureció la espera de guardado y la pausa de pulsos, y se repitió toda la CI, aprobada.
- Cliente de protocolo local, no cliente gráfico: **pendientes** aceptación Android/PC, balance prolongado y despliegue en servidor real del usuario. El modo observe inicial se mantiene; active requiere decisión del administrador.

## Binarios comprobados

[Artefacto Origins-tested](https://github.com/Shajs23224224/ORIGINS/actions/runs/50395864361/artifacts/17271246606).
SHA-256 del ZIP de Actions: `5b5d7238d54e3b32f2be8ed0c3229b1139d7219cc02ed7ce699cfa4cde8bfefd` (154076 bytes, coincide con el registro remoto).
DLL: `ed70c512c571e9036a5b7f59935c05fd3e3b4bca78d2ce9681e25113871430bd` (157184 bytes, coincide con SHA256SUMS y la DLL ensayada).
ZIP de instalación: `55e9c382a2b726161691bd5c6f07fed3f589a7732554a14eae7427a758349509` (76835 bytes).
CRC de ambos ZIP comprobados; DLL interna idéntica byte por byte. El complemento de laboratorio y bases temporales no se distribuyen.

[Evidencia filtrada de pruebas](evidencia/FASE7-CI-50395864361.txt). Consultar el registro completo en Actions.
