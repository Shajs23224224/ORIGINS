# ORIGINS 0.12.20-dev — Suerte y pesca nativas

Parte de build/0.12.19-package (3f843ad73c52f6fe7d78bc58d0657464e53c3832). Conserva RollLuck, +0,05 de suerte y +0,01 oportunidades de drop por punto efectivo, XP +0,5% y escalado sin saturación de tiradas del servidor. Sin cambios de perfiles, PvP o límites de progresión.

| Suerte efectiva | Efecto nativo desbloqueado |
|---:|---|
| 2 | Lucky (+0,1 de suerte de poción por renovación corta) |
| 5 | Fishing (+15 poder de pesca al seleccionar una caña) |
| 10 | Sonar (identifica lo que pica) |
| 20 | Crate (probabilidad de cajas nativa, 10% → 25% según Terraria) |

El buff Lucky es una bonificación nativa adicional contabilizada por Terraria, no un reemplazo del bono ORIGINS. Los tres buffs específicos de pesca se renuevan solo con caña seleccionada. Cuatro efectos como máximo; no ocupar slots llenos, respetar buffs largos, renovar concesiones de 180 ticks, detener renovación en observe, sin permisos, sin perfil, muerte o desconexión. Requiere SSC y origins.skill. Diagnóstico: /atributos pesca.

Android/vanilla ejecuta sus capturas localmente: las mejoras reales se transmiten mediante sus buffs existentes. El poder de pesca extra de la poción no se acumula consigo mismo; no se altera el cliente ni se inventa una escala ilimitada de poder de pesca. La suerte del cliente puede mejorar el poder efectivo oculto y la rareza de resultados; no garantiza objetos especiales ni cambia restricciones de bioma, cebo, progresión ni pesca de misión. El hook server RollLuck mantiene su escala propia hasta 100000 puntos. No se crean objetos ni se reescriben paquetes de captura. Los efectos de cliente completos deben comprobarse en Android real. Los tests verifican umbrales/afinidad y paquetes de buffs en TShock; no simulan la selección local de peces.

Fuentes: https://terraria.wiki.gg/wiki/Fishing_Potion ; https://terraria.wiki.gg/wiki/Crate_Potion ; https://terraria.wiki.gg/wiki/Sonar_Potion ; https://terraria.wiki.gg/wiki/Lucky_(buff) ; https://terraria.wiki.gg/wiki/Fishing .
