# Fase 7 · Vampirismo, sangre y regeneración (0.7.0-dev)

Continúa el contrato de fase 6. El diseño original se encuentra en
[Diseno-0.1.md](Diseno-0.1.md). La fase 7 desarrolla el vampiro; no altera
el balance de las otras nueve razas. Todas disponen de /recurso.

- Sangre inicial 50, capacidad 100; un punto consumido cada 60 segundos
  acumulados **con sesión validada, viva y modo active**. No se cobra tiempo
  anterior a elegir vampiro, muerto, sin conexión ni en observe.
- SQLite v4 migra transaccionalmente v1–v3. El reloj histórico no se
  transforma en deuda. Se conservan sangre, XP, habilidades, revisiones y
  perfiles; el contador nuevo inicia en cero. El resto subminuto se guarda y
  continúa al reconectar. El checkpoint y su débito son atómicos e idempotentes.
- Si una escritura está pendiente al cruzar un minuto se suspende la curación
  racial y el gasto por habilidad hasta confirmar el recurso. Una pérdida
  efectiva crea una revisión y una mutación blood_decay; a cero no hay deuda.
- Bajas normales: +1 sangre/+5 XP; jefes: +10/+100 XP por defecto.
  Joven a partir de 1000 XP. Drenaje inicial 2%, joven 2,5%; crítico a 25%
  de HP o menos 5%. Frenesí añade 5 puntos porcentuales. Presupuesto común:
  10 HP por ventana móvil de 1000 ms, limitado por HP faltante.
- Recuperación nocturna: 1 HP cada 5 s de elegibilidad continua; no acumula
  pulsos atrasados. Sin sangre no hay drenaje ni recuperación nocturna.
  Una baja sin sangre puede recuperar recurso, pero no drena por ese impacto.
- /frenesi, /habilidad usar: coste 30, duración 15 s, espera 180 s.
  No puede activarse a sangre cero; gasto y cooldown son atómicos.
  Efecto personalizado temporal por vida/sesión. No se repite un envío HP
  incierto ni se suplanta el HP del cliente.
- /recurso, /perfil: recurso, etapa y reloj (vampiro), coste y espera.
  Los permisos de habilidades, selección y Slime siguen intactos.

## Despliegue y reversión

Detener el servidor; respaldar la carpeta completa tshock/Origins, incluida
perfiles.sqlite (y archivos auxiliares de SQLite si existieran), antes de
actualizar DLL. El esquema v4 no es legible por la versión anterior; para
revertir, restaurar la copia anterior junto a la DLL anterior. No editar
manualmente el esquema. Modo observe permanece por defecto; admin puede editar
vampiro.json y ejecutar origins recargar para optar a active. El reloj solo
consume en active. Una terminación abrupta puede perder hasta el último
checkpoint no confirmado (guardado periódico de 30 s o al cruzar un minuto).

## Verificación

CI compila contra TShock 6.2.1, ejecuta pruebas unitarias de migración, límites,
reconexión, vida, observación, revisiones y las diez razas; añade una quinta
instancia de prueba real con cliente de protocolo y saldo inicial de laboratorio
cercano al minuto. La prueba gráfica Android/PC y el balance prolongado en
servidor público siguen siendo actividades de aceptación manual.
