> Archivo histórico de diseño. Para instalar la entrega actual consulta README.md. La DLL crea el esquema 3 automáticamente.

# ORIGINS · Arquitectura 0.1
Terraria con TShock · Especificación de desarrollo · Vampiro

## 1. Alcance
Un complemento modular y una base SQLite por instancia. Objetivo inicial — demostrar curación atribuible a golpes en Android sin modificar el cliente. Paquete de diseño con componentes de referencia, sin DLL. La versión de TShock, Terraria y .NET queda por fijar según el servidor.

| Área | Incluido | Próximo componente |
|---|---|---|
| Domain | Drain.cs, cálculo entero puro | Reglas de etapa y atributos |
| Application | Ports.cs, contratos de sesión, almacenamiento y salud | Coordinador de comandos y eventos |
| TShock | Integracion.md, condiciones de validez | Adaptador de la API y registro de eventos |
| Datos | db/001.sql y prueba | Repositorio transaccional |
| Balance | config/vampiro.json | Cargador con validación |

La aplicación invoca al dominio. Los adaptadores implementan los contratos de aplicación. El dominio desconoce Terraria y SQLite. Las nuevas razas reutilizarán sesiones, almacenamiento y límites de efectos. Una habilidad inédita requerirá código propio. Desplegar la futura DLL en ServerPlugins y mantener datos y configuración separados en tshock/Origins.

## 2. Sesiones
Antes de autenticarse permitir únicamente /razas. Al entrar cargar por ID de cuenta, generar una identidad única de sesión y evitar dos conexiones simultáneas de la misma cuenta. El perfil persiste al cambiar de mundo en la misma base. SSC administra el inventario por separado.

Sin perfil, /raza elegir vampiro presenta la elección y /raza confirmar inserta una sola fila. Repetir devuelve el perfil existente. /perfil muestra etapa, XP, sangre, absorción y espera. /frenesi requiere origins.skill y estado vivo. Reservar /origins diagnostico a origins.admin.

Al morir cancelar efectos, fracciones y solicitudes. Conservar sangre, XP y vencimientos. Al salir invalidar la sesión antes de liberar la ranura. Descartar respuestas tardías. En observe usar base de pruebas aislada y simular gastos y efectos sin enviar curación.

## 3. Reglas propuestas
Empezar con 50/100 de sangre. Restar una unidad por minuto conectado y vivo. Guardar el tiempo parcial. A cero suspender absorción. Una baja válida otorga al último atacante confirmado 1 de sangre y 5 XP, o 10 y 100 por jefe completo. Contar una vez por aparición. Evolucionar a joven a 1000 XP en la misma transacción.

1. Validar el impacto según Integracion.md. Limitar el daño efectivo a la vida previa del enemigo. Consumir una vez la secuencia de impacto.
2. Usar 200 puntos básicos en etapa inicial y 250 en joven. Con vida menor o igual al 25 % sustituir por 500. Frenesí suma 500. Cada punto básico equivale al 0,01 %.
3. Multiplicar daño por tasa, sumar resto y dividir entre 10 000. Conservar fracciones por sesión. Descartar excedentes al alcanzar el límite o completar la vida.
4. Compartir 10 HP por ventana móvil de 1000 ms entre todas las fuentes raciales. Mantener una cola por sesión de reservas con hora e importe. Eliminar reservas de al menos 1000 ms. Reservar antes de enviar y liberar solo ante rechazo inequívoco o vencimiento. Nunca reintentar una curación incierta.
5. Por la noche solicitar 1 HP cada cinco segundos continuos con vida. Al amanecer reiniciar el intervalo. Procesar golpes antes que regeneración. Omitir pulsos atrasados.

Con 80/400 HP y Frenesí, 160 de daño generan 16 HP teóricos. Si se gastaron 4 en el último segundo, solicitar 6 y descartar 10. Vida esperada en condiciones controladas — 86/400.

Frenesí consume 30 de sangre y bloquea el siguiente uso por 180 segundos. Confirmar gasto y vencimiento juntos antes de activar 15 segundos de efecto. Salir después de confirmar extingue el efecto y conserva el coste. Informar esta condición en la ayuda.

## 4. Persistencia y fallos
Aplicar 001.sql una sola vez sobre una base nueva. Activar claves externas en cada conexión. Escritor único fuera del hilo de juego, cola ordenada y una operación pendiente por cuenta. En transacción comprobar ID de operación, verificar revisión previa, incrementar revisión, guardar perfil, vencimiento y mutación. Revertir ante error. Recargar ante conflicto. Nunca escribir por golpe.

Usar segundos UTC para vencimientos y reloj monotónico para intervalos. Guardar tiempo conectado cada 30 s y al salir. Un cierre abrupto puede perder el intervalo sin confirmar. Si falla la base suspender gastos y cambios de progreso. Respaldar base y configuración antes de migrar y restaurarlas juntas con el plugin detenido.

Validar versión JSON, rangos, códigos únicos y orden de etapas. Conservar última configuración válida. Registrar descartes por causa, HP solicitado, confirmado e incierto, latencia de escritura y profundidad de cola. Evitar mensajes por golpe.

## 5. Pruebas de aceptación pendientes
| Caso | Resultado |
|---|---|
| Cinco golpes de 10 al 2 % | 0, 0, 0, 0, 1 HP |
| 101/400 y 100/400 con daño 100 | 2 y 5 HP sin Frenesí |
| Enemigo con 8 HP y golpe de 500 | Solo 8 elegibles |
| 399/400 con daño 500 | 1 HP sin saldo |
| Límite agotado en t=0 | Bloqueado a 999 ms y disponible a 1000 ms |
| Dos atacantes | Sin atribución cruzada ni doble recompensa |
| Reutilización de ranura | Sin efectos heredados |
| Doble activación y reinicio | Un gasto y mismo vencimiento |
| Muerte durante efecto | Sin resurrección |
| Fallo SQLite | Sin gasto parcial |

Ejecutar python3 tests/check.py para comprobar esquema y parámetros iniciales. En el servidor comparar observe contra una sesión sin plugin. Probar curación aislada con Android y segundo cliente sin accesorios ni pociones, controlando regeneración natural. Verificar HP antes, inmediatamente después, cinco segundos después y tras el siguiente daño. Repetir con latencia. Ante reversión o duplicación bloquear la fuente.

Orden de desarrollo — sesiones y perfil → observación → prueba de salud → absorción → sangre y Frenesí → evolución → segunda raza. Dejar exposición solar, genética y transformaciones para después de comprobar la base.
