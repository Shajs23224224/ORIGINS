# Estados de las almas
En TShock 6.2.1 con SSC, cada golpe de alma que baja la vida de un NPC superviviente llama a Projectile.StatusNPC con el tipo de impacto de la familia activa más reciente y el dueño real. El proyectil temporal se reutiliza dentro de la oleada para ese NPC y nunca entra al mundo. El servidor decide la probabilidad, la duración y las inmunidades. Los golpes por daño periódico no generan un nuevo golpe de alma.

Se traducen los disparos especiales de diablillo, avispa, pigmeos, reina araña, hidra, célula, percebe, Foxparks, torres de fuego y trampas explosivas. Las demás familias pasan por su propio tipo, incluidas las arañas de contacto. Las armas sin estado propio no reciben uno inventado. Foxparks usa el perfil de bola de fuego. No se crean células adheridas, proyectiles secundarios ni IA adicional. Los efectos cuyo daño depende de una entidad persistente pueden diferir del original.

Para repetir la prueba, define TSHOCK_DIR, compila en Release con .NET 9 y ejecuta python3 tests/Integration/smoke.py --necro-combat desde la raíz.
