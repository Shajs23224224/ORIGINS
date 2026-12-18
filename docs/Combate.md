# Frontera con Terraria

Registrar los eventos una vez al iniciar y retirarlos al descargar. Capturar inicio de sesión, salida, muerte, golpe, muerte de enemigo y actualización del mundo. Fijar las versiones de Terraria, TShock, API y .NET según el servidor de destino antes de compilar. Los contratos C# utilizan C# 10 o superior.

NPCStrike aporta una señal entrante. Revisar el orden de los manejadores y comprobar rechazo, atacante, enemigo y daño final. Se requiere una observación asociada al mismo impacto antes y después de aplicar daño. Nunca repartir la diferencia total del tick entre atacantes. Si la atribución es ambigua, registrar y omitir. Usar una identidad de aparición además del índice del NPC. Probar aparte proyectiles, invocaciones y jefes segmentados. Excluir inicialmente objetivos amistosos, muñecos, enemigos de estatua, PvP y fuentes sin atribución comprobable.

Solo el hilo de juego consulta o modifica Terraria. El adaptador verifica de nuevo sesión, vida y espacio de curación justo antes del envío. Rechazar si el estado cambió de forma incompatible. Separar solicitud, envío y confirmación. Una animación verde o una variación de HP por sí sola no identifica la causa. Ante resultado incierto no repetir el envío. Si no hay mecanismo fiable, mantener observe y publicar únicamente los cálculos al administrador.

Referencia de implementación para revisar al fijar versión
https://github.com/Pryaxis/TShock/blob/general-devel/TShockAPI/Bouncer.cs
