# ORIGINS 0.6.0-dev — auditoría de alcance

## Fase 4
Nueve razas públicas y Slime protegido por `origins.race.slime`. Elección
en dos pasos, válida 60 segundos, cancelable y aislada por sesión. Una vez
confirmada no se cambia desde los comandos públicos. SQLite v3 se conserva.

## Fase 5
El adaptador OTAPI mide la reducción de HP en el método de impacto del
servidor y requiere atribución y el evento de baja para otorgar recompensa.
Se descartan PvP, NPC amistosos, estatuas, segmentos y daño fuera de límites.
El registro deduplica secuencias y bajas por aparición. Los paquetes son
telemetría, no una orden para conceder XP. Las bajas se serializan en
SQLite para no sobrescribir revisiones; si la cola está saturada se
rechaza y contabiliza la solicitud.

## Fase 6
Cada raza comienza con recurso 50/100 (vampiro configurable). La habilidad
consume recurso y registra un vencimiento UTC en la misma transacción.
Se solicita un buff nativo de Terraria únicamente con permiso, SSC, vida
y PvP desactivado. El efecto está sujeto a TShock y al cliente; no es
confirmación de salud ni de duración efectiva. Si la sesión cambia después
de confirmar el gasto, se pierde el efecto, no se reembolsa el recurso.

| Raza | Recurso | Habilidad inicial |
|---|---|---|
| Humano | Determinación | Superación (Ironskin) |
| Vampiro | Sangre | Frenesí (Regeneration) |
| Demonio | Ira infernal | Furia infernal (Wrath) |
| Ángel | Gracia divina | Bendición celestial (Lifeforce) |
| Elfo | Esencia natural | Afinidad natural (Swiftness) |
| No muerto | Esencia necrótica | Cuerpo necrótico (Endurance) |
| Licántropo | Instinto bestial | Instinto depredador (Rage) |
| Dracónido | Núcleo dracónico | Llama dracónica (Inferno) |
| Enano | Tenacidad | Fortaleza ancestral (Mining) |
| Slime | Biomasa | Cuerpo amorfo (Regeneration) y registro acotado de especies |

La recompensa de una baja válida incluye XP y recurso. Ascenso de nivel
cada 1000 XP, hasta nivel 100, y punto libre. En vampiro se mantienen
umbrales de etapas configurados. Slime registra bajas por tipo, **no copia
estadísticas ni inmunidades todavía**. Los valores de balance no vampíricos
son una propuesta inicial, no una especificación aprobada.

## Uso
/razas, /raza info vampiro, /raza elegir vampiro, /raza confirmar,
 /raza cancelar, /perfil, /habilidad, /habilidad usar.
El administrador concede `origins.skill` y, selectivamente,
`origins.race.slime` mediante grupos de TShock.

## Límites y criterios de aceptación
No se activa la curación de golpe, regeneración nocturna personalizada,
decaimiento de sangre, transformación ni copia de poderes. Las mecánicas
de curación permanecen en observación hasta verificar sincronización real
de HP. La suite incluye un complemento separado de laboratorio que invoca el método real de combate del servidor con dos cuentas y comprueba la exclusión de estatuas. Quedan pendientes pruebas con ataques de clientes reales, concurrencia intensiva, proyectiles y jefes. No se garantiza compatibilidad con otros plugins que
intercepten el mismo método. Las pruebas de dominio y la integración de
comandos no sustituyen pruebas manuales Android. Los registros de GitHub
Actions son la evidencia de la compilación y pruebas ejecutadas.
